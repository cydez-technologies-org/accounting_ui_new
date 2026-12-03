using BillingManagementSystem.Application.Dtos.Recipe;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class RecipeService : IRecipeService
    {
        private readonly IRecipeRepository _recipeRepository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _context;

        public RecipeService(IRecipeRepository recipeRepository, ITenantService tenantService, ApplicationDbContext context)
        {
            _recipeRepository = recipeRepository;
            _tenantService = tenantService;
            _context = context;
        }

        public async Task<RecipeDto?> GetByItemIdAsync(int itemId, int? variantId = null)
        {
            var recipe = await _recipeRepository.GetByItemIdAsync(itemId, variantId);
            return recipe == null ? null : MapToDto(recipe);
        }

        public async Task<IEnumerable<RecipeDto>> GetByItemIdAllVariantsAsync(int itemId)
        {
            var recipes = await _recipeRepository.GetByItemIdAllVariantsAsync(itemId);
            return recipes.Select(MapToDto);
        }

        public async Task<RecipeDto?> GetByIdAsync(int id)
        {
            var recipe = await _recipeRepository.GetByIdAsync(id);
            return recipe == null ? null : MapToDto(recipe);
        }

        public async Task<IEnumerable<RecipeDto>> GetAllAsync(int? branchId = null)
        {
            var recipes = await _recipeRepository.GetAllAsync(branchId);
            return recipes.Select(MapToDto);
        }

        public async Task<RecipeDto> CreateAsync(CreateRecipeDto dto)
        {
            var existing = await _recipeRepository.GetByItemIdAsync(dto.ItemId, dto.VariantId);
            if (existing != null)
            {
                var label = dto.VariantId.HasValue ? $"item ID {dto.ItemId} variant ID {dto.VariantId}" : $"item ID {dto.ItemId}";
                throw new InvalidOperationException($"A recipe already exists for {label}. Use update instead.");
            }

            var batchSize = dto.BatchSize > 0 ? dto.BatchSize : 1m;
            var isBatchMode = dto.QuantityMode?.Equals("batch", StringComparison.OrdinalIgnoreCase) == true;

            // Validate no duplicate raw materials
            var duplicateRawItems = dto.RecipeItems.GroupBy(r => r.RawItemId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (duplicateRawItems.Count > 0)
                throw new InvalidOperationException($"Duplicate raw materials not allowed. Raw item IDs: {string.Join(", ", duplicateRawItems)}");

            // Get raw material purchase rates
            var rawItemIds = dto.RecipeItems.Select(r => r.RawItemId).ToList();
            var rawItems = await _context.Items
                .FilterByTenant(_tenantService)
                .Where(i => rawItemIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.PurchaseRate);

            var recipeItems = dto.RecipeItems.Select(ri =>
            {
                var originalQty = ri.Quantity;
                var perItemQty = isBatchMode ? ri.Quantity / batchSize : ri.Quantity;
                var purchaseRate = rawItems.GetValueOrDefault(ri.RawItemId, 0m);
                return new RecipeItem
                {
                    RawItemId = ri.RawItemId,
                    Quantity = perItemQty,
                    OriginalQuantity = originalQty,
                    PurchaseRate = purchaseRate,
                    Cost = perItemQty * purchaseRate,
                    Unit = ri.Unit
                };
            }).ToList();

            var rawMaterialCost = recipeItems.Sum(ri => ri.Cost);
            var additionalChargesTotal = dto.AdditionalCharges?.Sum(c => c.Amount) ?? 0m;
            // Additional charges are also per batch if batch mode
            var additionalChargesPerItem = isBatchMode ? additionalChargesTotal / batchSize : additionalChargesTotal;

            var recipe = new Recipe
            {
                ItemId = dto.ItemId,
                VariantId = dto.VariantId,
                BatchSize = batchSize,
                RawMaterialCost = rawMaterialCost,
                CostPerItem = rawMaterialCost + additionalChargesPerItem,
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId ?? _tenantService.GetCurrentBranchId(),
                RecipeItems = recipeItems,
                AdditionalCharges = dto.AdditionalCharges?.Select(c => new RecipeAdditionalCharge
                {
                    Name = c.Name,
                    Amount = c.Amount
                }).ToList() ?? new List<RecipeAdditionalCharge>()
            };

            await _recipeRepository.AddAsync(recipe);

            var created = await _recipeRepository.GetByIdAsync(recipe.Id);
            return MapToDto(created!);
        }

        public async Task<RecipeDto> UpdateAsync(int id, UpdateRecipeDto dto)
        {
            var recipe = await _recipeRepository.GetByIdAsync(id);
            if (recipe == null)
                throw new KeyNotFoundException($"Recipe with ID {id} not found.");

            var batchSize = dto.BatchSize > 0 ? dto.BatchSize : 1m;
            var isBatchMode = dto.QuantityMode?.Equals("batch", StringComparison.OrdinalIgnoreCase) == true;

            // Validate no duplicate raw materials
            var duplicateRawItems = dto.RecipeItems.GroupBy(r => r.RawItemId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (duplicateRawItems.Count > 0)
                throw new InvalidOperationException($"Duplicate raw materials not allowed. Raw item IDs: {string.Join(", ", duplicateRawItems)}");

            // Get raw material purchase rates
            var rawItemIds = dto.RecipeItems.Select(r => r.RawItemId).ToList();
            var rawItems = await _context.Items
                .FilterByTenant(_tenantService)
                .Where(i => rawItemIds.Contains(i.Id))
                .ToDictionaryAsync(i => i.Id, i => i.PurchaseRate);

            // Clear existing items and charges
            _context.RecipeItems.RemoveRange(recipe.RecipeItems);
            _context.RecipeAdditionalCharges.RemoveRange(recipe.AdditionalCharges);

            var recipeItems = dto.RecipeItems.Select(ri =>
            {
                var originalQty = ri.Quantity;
                var perItemQty = isBatchMode ? ri.Quantity / batchSize : ri.Quantity;
                var purchaseRate = rawItems.GetValueOrDefault(ri.RawItemId, 0m);
                return new RecipeItem
                {
                    RecipeId = recipe.Id,
                    RawItemId = ri.RawItemId,
                    Quantity = perItemQty,
                    OriginalQuantity = originalQty,
                    PurchaseRate = purchaseRate,
                    Cost = perItemQty * purchaseRate,
                    Unit = ri.Unit
                };
            }).ToList();

            var rawMaterialCost = recipeItems.Sum(ri => ri.Cost);
            var additionalChargesTotal = dto.AdditionalCharges?.Sum(c => c.Amount) ?? 0m;
            var additionalChargesPerItem = isBatchMode ? additionalChargesTotal / batchSize : additionalChargesTotal;

            recipe.BatchSize = batchSize;
            recipe.RawMaterialCost = rawMaterialCost;
            recipe.CostPerItem = rawMaterialCost + additionalChargesPerItem;
            recipe.RecipeItems = recipeItems;
            recipe.AdditionalCharges = dto.AdditionalCharges?.Select(c => new RecipeAdditionalCharge
            {
                RecipeId = recipe.Id,
                Name = c.Name,
                Amount = c.Amount
            }).ToList() ?? new List<RecipeAdditionalCharge>();

            await _recipeRepository.UpdateAsync(recipe);

            var updated = await _recipeRepository.GetByIdAsync(id);
            return MapToDto(updated!);
        }

        public async Task DeleteAsync(int id)
        {
            var recipe = await _recipeRepository.GetByIdAsync(id);
            if (recipe == null)
                throw new KeyNotFoundException($"Recipe with ID {id} not found.");

            await _recipeRepository.DeleteAsync(recipe);
        }

        /// <summary>
        /// Recalculates cost for all recipes that use the given raw material item
        /// </summary>
        public async Task RecalculateCostsForRawItemAsync(int rawItemId)
        {
            var rawItem = await _context.Items.FirstOrDefaultAsync(i => i.Id == rawItemId);
            if (rawItem == null) return;

            var affectedRecipes = await _context.Recipes
                .Include(r => r.RecipeItems)
                .Include(r => r.AdditionalCharges)
                .Where(r => r.RecipeItems.Any(ri => ri.RawItemId == rawItemId))
                .ToListAsync();

            foreach (var recipe in affectedRecipes)
            {
                // Update purchase rate for the affected recipe item
                foreach (var ri in recipe.RecipeItems.Where(ri => ri.RawItemId == rawItemId))
                {
                    ri.PurchaseRate = rawItem.PurchaseRate;
                    ri.Cost = ri.Quantity * rawItem.PurchaseRate;
                }

                // Recalculate totals
                recipe.RawMaterialCost = recipe.RecipeItems.Sum(ri => ri.Cost);
                var additionalChargesTotal = recipe.AdditionalCharges.Sum(c => c.Amount);
                var additionalChargesPerItem = recipe.BatchSize > 0 ? additionalChargesTotal / recipe.BatchSize : additionalChargesTotal;
                recipe.CostPerItem = recipe.RawMaterialCost + additionalChargesPerItem;
            }

            await _context.SaveChangesAsync();
        }

        private static RecipeDto MapToDto(Recipe recipe)
        {
            var additionalChargesTotal = recipe.AdditionalCharges?.Sum(c => c.Amount) ?? 0m;
            var additionalChargesPerItem = recipe.BatchSize > 0 ? additionalChargesTotal / recipe.BatchSize : additionalChargesTotal;

            return new RecipeDto
            {
                Id = recipe.Id,
                ItemId = recipe.ItemId,
                ItemName = recipe.Item?.ItemName ?? "",
                ItemCode = recipe.Item?.ItemCode,
                VariantId = recipe.VariantId,
                VariantName = recipe.Variant?.Name,
                BranchId = recipe.BranchId,
                BatchSize = recipe.BatchSize,
                CostPerItem = recipe.CostPerItem,
                RawMaterialCost = recipe.RawMaterialCost,
                AdditionalChargesTotal = additionalChargesPerItem,
                AdditionalCharges = recipe.AdditionalCharges?.Select(c => new RecipeAdditionalChargeDto
                {
                    Id = c.Id,
                    Name = c.Name,
                    Amount = c.Amount
                }).ToList() ?? new(),
                RecipeItems = recipe.RecipeItems.Select(ri => new RecipeItemDto
                {
                    Id = ri.Id,
                    RawItemId = ri.RawItemId,
                    RawItemName = ri.RawItem?.ItemName ?? "",
                    RawItemCode = ri.RawItem?.ItemCode,
                    Quantity = ri.Quantity,
                    OriginalQuantity = ri.OriginalQuantity,
                    Unit = ri.Unit,
                    PurchaseRate = ri.PurchaseRate,
                    Cost = ri.Cost,
                    AvailableStock = ri.RawItem?.Stock ?? 0
                }).ToList()
            };
        }
    }
}
