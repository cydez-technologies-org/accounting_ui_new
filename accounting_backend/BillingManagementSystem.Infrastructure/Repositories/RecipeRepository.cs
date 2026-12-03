using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class RecipeRepository : IRecipeRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public RecipeRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<Recipe?> GetByItemIdAsync(int itemId, int? variantId = null)
        {
            return await _context.Recipes
                .FilterByTenant(_tenantService)
                .Include(r => r.Item)
                .Include(r => r.Variant)
                .Include(r => r.RecipeItems)
                    .ThenInclude(ri => ri.RawItem)
                .Include(r => r.AdditionalCharges)
                .FirstOrDefaultAsync(r => r.ItemId == itemId && r.VariantId == variantId);
        }

        public async Task<Recipe?> GetByIdAsync(int id)
        {
            return await _context.Recipes
                .FilterByTenant(_tenantService)
                .Include(r => r.Item)
                .Include(r => r.Variant)
                .Include(r => r.RecipeItems)
                    .ThenInclude(ri => ri.RawItem)
                .Include(r => r.AdditionalCharges)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        public async Task<IEnumerable<Recipe>> GetAllAsync(int? branchId = null)
        {
            var query = _context.Recipes
                .FilterByTenant(_tenantService)
                .Include(r => r.Item)
                .Include(r => r.Variant)
                .Include(r => r.RecipeItems)
                    .ThenInclude(ri => ri.RawItem)
                .Include(r => r.AdditionalCharges)
                .AsQueryable();

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            return await query.OrderByDescending(r => r.Id).ToListAsync();
        }

        public async Task<IEnumerable<Recipe>> GetByItemIdAllVariantsAsync(int itemId)
        {
            return await _context.Recipes
                .FilterByTenant(_tenantService)
                .Include(r => r.Item)
                .Include(r => r.Variant)
                .Include(r => r.RecipeItems)
                    .ThenInclude(ri => ri.RawItem)
                .Include(r => r.AdditionalCharges)
                .Where(r => r.ItemId == itemId)
                .OrderBy(r => r.VariantId)
                .ToListAsync();
        }

        public async Task AddAsync(Recipe recipe)
        {
            _context.Recipes.Add(recipe);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Recipe recipe)
        {
            _context.Recipes.Update(recipe);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(Recipe recipe)
        {
            _context.Recipes.Remove(recipe);
            await _context.SaveChangesAsync();
        }
    }
}
