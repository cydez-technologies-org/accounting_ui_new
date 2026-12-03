using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Buyer")]
    public class BuyerCartController(ApplicationDbContext context, ITenantService tenantService) : ControllerBase
    {
        private string? GetBuyerUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirst("sub")?.Value;

        [HttpGet("{branchId}")]
        public async Task<IActionResult> GetCart(int branchId)
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var response = await BuildCartResponseAsync(buyerUserId, branchId);
            return Ok(response);
        }

        [HttpPost("{branchId}/items")]
        public async Task<IActionResult> AddItem(int branchId, [FromBody] List<AddBuyerCartItemDto> dtos)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (dtos == null || dtos.Count == 0)
                return BadRequest(new { Message = "At least one cart item is required." });

            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var now = DateTimeHelper.Now(tenantService.GetCountryCode());

            var cart = await context.OnlineCarts
                .Include(c => c.Items)
                .FirstOrDefaultAsync(c => c.BuyerUserId == buyerUserId && c.BranchId == branchId);

            if (cart == null)
            {
                var firstCatalogItem = await context.OnlineCatalogItems
                    .Where(c => c.Id == dtos[0].OnlineCatalogItemId && c.BranchId == branchId && c.IsAvailable)
                    .FirstOrDefaultAsync();

                if (firstCatalogItem == null)
                    return NotFound(new { Message = $"Catalog item not found for id {dtos[0].OnlineCatalogItemId}." });

                cart = new OnlineCart
                {
                    BuyerUserId = buyerUserId,
                    StoreId = firstCatalogItem.StoreId,
                    BranchId = branchId,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                context.OnlineCarts.Add(cart);
                await context.SaveChangesAsync();
            }

            foreach (var dto in dtos)
            {
                var catalogItem = await context.OnlineCatalogItems
                    .Where(c => c.Id == dto.OnlineCatalogItemId && c.BranchId == branchId && c.IsAvailable)
                    .Include(c => c.Item)
                    .Include(c => c.Variants!)
                        .ThenInclude(v => v.ItemVariant)
                    .FirstOrDefaultAsync();

                if (catalogItem == null)
                    return NotFound(new { Message = $"Catalog item not found for id {dto.OnlineCatalogItemId}." });

                OnlineCatalogItemVariant? selectedVariant = null;
                if (dto.OnlineCatalogItemVariantId.HasValue)
                {
                    selectedVariant = catalogItem.Variants?
                        .FirstOrDefault(v => v.Id == dto.OnlineCatalogItemVariantId.Value && v.IsAvailable);

                    if (selectedVariant == null)
                        return BadRequest(new { Message = $"Selected variant is not available for item {dto.OnlineCatalogItemId}." });
                }
                else if ((catalogItem.Item?.HasVariants ?? false) && (catalogItem.Variants?.Any(v => v.IsAvailable) ?? false))
                {
                    return BadRequest(new { Message = $"Please select a variant for item {dto.OnlineCatalogItemId}." });
                }

                var existingItem = cart.Items.FirstOrDefault(i =>
                    i.OnlineCatalogItemId == dto.OnlineCatalogItemId &&
                    i.OnlineCatalogItemVariantId == dto.OnlineCatalogItemVariantId);

                if (existingItem == null)
                {
                    existingItem = new OnlineCartItem
                    {
                        OnlineCartId = cart.Id,
                        OnlineCatalogItemId = dto.OnlineCatalogItemId,
                        OnlineCatalogItemVariantId = dto.OnlineCatalogItemVariantId,
                        Quantity = dto.Quantity,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    context.OnlineCartItems.Add(existingItem);
                    cart.Items.Add(existingItem);
                }
                else
                {
                    existingItem.Quantity += dto.Quantity;
                    existingItem.UpdatedAt = now;
                }
            }

            cart.UpdatedAt = now;
            await context.SaveChangesAsync();

            var response = await BuildCartResponseAsync(buyerUserId, branchId);
            return Ok(response);
        }

        [HttpPut("items/{cartItemId}")]
        public async Task<IActionResult> UpdateItemQuantity(int cartItemId, [FromBody] UpdateBuyerCartItemQuantityDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var cartItem = await context.OnlineCartItems
                .Include(i => i.OnlineCart)
                .FirstOrDefaultAsync(i => i.Id == cartItemId && i.OnlineCart!.BuyerUserId == buyerUserId);

            if (cartItem == null)
                return NotFound(new { Message = "Cart item not found." });

            cartItem.Quantity = dto.Quantity;
            cartItem.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());
            cartItem.OnlineCart!.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await context.SaveChangesAsync();

            var response = await BuildCartResponseAsync(buyerUserId, cartItem.OnlineCart.BranchId);
            return Ok(response);
        }

        [HttpPut("{branchId}/items")]
        public async Task<IActionResult> BulkUpdateItemQuantities(int branchId, [FromBody] List<BulkUpdateBuyerCartItemQuantityDto> dtos)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            if (dtos == null || dtos.Count == 0)
                return BadRequest(new { Message = "At least one cart item update is required." });

            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var now = DateTimeHelper.Now(tenantService.GetCountryCode());

            foreach (var dto in dtos)
            {
                var cartItem = await context.OnlineCartItems
                    .Include(i => i.OnlineCart)
                    .FirstOrDefaultAsync(i => i.Id == dto.CartItemId && i.OnlineCart!.BuyerUserId == buyerUserId);

                if (cartItem == null)
                    return NotFound(new { Message = $"Cart item not found for id {dto.CartItemId}." });

                if (cartItem.OnlineCart!.BranchId != branchId)
                    return BadRequest(new { Message = $"Cart item {dto.CartItemId} does not belong to branch {branchId}." });

                cartItem.Quantity = dto.Quantity;
                cartItem.UpdatedAt = now;
                cartItem.OnlineCart!.UpdatedAt = now;
            }

            await context.SaveChangesAsync();

            var response = await BuildCartResponseAsync(buyerUserId, branchId);
            return Ok(response);
        }

        [HttpDelete("items/{cartItemId}")]
        public async Task<IActionResult> RemoveItem(int cartItemId)
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var cartItem = await context.OnlineCartItems
                .Include(i => i.OnlineCart)
                .FirstOrDefaultAsync(i => i.Id == cartItemId && i.OnlineCart!.BuyerUserId == buyerUserId);

            if (cartItem == null)
                return NotFound(new { Message = "Cart item not found." });

            var branchId = cartItem.OnlineCart!.BranchId;
            var cartId = cartItem.OnlineCartId;

            context.OnlineCartItems.Remove(cartItem);
            await context.SaveChangesAsync();

            var remaining = await context.OnlineCartItems.AnyAsync(i => i.OnlineCartId == cartId);
            if (!remaining)
            {
                var cart = await context.OnlineCarts.FirstOrDefaultAsync(c => c.Id == cartId);
                if (cart != null)
                {
                    context.OnlineCarts.Remove(cart);
                    await context.SaveChangesAsync();
                }
            }

            var response = await BuildCartResponseAsync(buyerUserId, branchId);
            return Ok(response);
        }

        [HttpPost("{branchId}/revalidate")]
        public async Task<IActionResult> RevalidateCart(int branchId)
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var cart = await context.OnlineCarts
                .Where(c => c.BuyerUserId == buyerUserId && c.BranchId == branchId)
                .Include(c => c.Items)
                    .ThenInclude(i => i.OnlineCatalogItem)
                        .ThenInclude(ci => ci!.Item)
                .Include(c => c.Items)
                    .ThenInclude(i => i.OnlineCatalogItemVariant)
                        .ThenInclude(v => v!.ItemVariant)
                .FirstOrDefaultAsync();

            if (cart == null)
            {
                var emptyCart = await BuildCartResponseAsync(buyerUserId, branchId);
                return Ok(new
                {
                    Message = "Cart revalidated.",
                    Changed = false,
                    UpdatedItems = Array.Empty<object>(),
                    RemovedItems = Array.Empty<object>(),
                    Cart = emptyCart
                });
            }

            var updatedItems = new List<object>();
            var removedItems = new List<object>();
            var now = DateTimeHelper.Now(tenantService.GetCountryCode());

            foreach (var ci in cart.Items.ToList())
            {
                var catalog = ci.OnlineCatalogItem;
                var variant = ci.OnlineCatalogItemVariant;

                if (catalog == null || !catalog.IsAvailable)
                {
                    removedItems.Add(new
                    {
                        cartItemId = ci.Id,
                        previousQuantity = ci.Quantity,
                        reason = "Item is unavailable"
                    });
                    context.OnlineCartItems.Remove(ci);
                    continue;
                }

                if (ci.OnlineCatalogItemVariantId.HasValue && (variant == null || !variant.IsAvailable))
                {
                    removedItems.Add(new
                    {
                        cartItemId = ci.Id,
                        previousQuantity = ci.Quantity,
                        reason = "Selected variant is unavailable"
                    });
                    context.OnlineCartItems.Remove(ci);
                    continue;
                }

                var isFeatureVariant = ci.OnlineCatalogItemVariantId.HasValue
                    && catalog.Item?.HasVariants == true
                    && catalog.Item?.VariantType == VariantType.Feature;
                var stock = isFeatureVariant
                    ? variant?.ItemVariant?.Stock ?? 0
                    : ci.OnlineCatalogItemVariantId.HasValue && variant?.ItemVariant?.Multiplier > 0
                        ? (decimal)Math.Floor((double)(catalog.Item?.Stock ?? 0) / (double)(variant!.ItemVariant!.Multiplier))
                        : catalog.Item?.Stock ?? 0;

                var allowedQuantity = (int)Math.Floor(stock);

                if (allowedQuantity <= 0)
                {
                    removedItems.Add(new
                    {
                        cartItemId = ci.Id,
                        previousQuantity = ci.Quantity,
                        reason = "Out of stock"
                    });
                    context.OnlineCartItems.Remove(ci);
                    continue;
                }

                if (ci.Quantity > allowedQuantity)
                {
                    updatedItems.Add(new
                    {
                        cartItemId = ci.Id,
                        previousQuantity = ci.Quantity,
                        newQuantity = allowedQuantity,
                        availableStock = stock,
                        reason = "Quantity reduced to available stock"
                    });

                    ci.Quantity = allowedQuantity;
                    ci.UpdatedAt = now;
                }
            }

            cart.UpdatedAt = now;
            await context.SaveChangesAsync();

            var hasAnyItems = await context.OnlineCartItems.AnyAsync(i => i.OnlineCartId == cart.Id);
            if (!hasAnyItems)
            {
                context.OnlineCarts.Remove(cart);
                await context.SaveChangesAsync();
            }

            var response = await BuildCartResponseAsync(buyerUserId, branchId);

            return Ok(new
            {
                Message = "Cart revalidated.",
                Changed = updatedItems.Count > 0 || removedItems.Count > 0,
                UpdatedItems = updatedItems,
                RemovedItems = removedItems,
                Cart = response
            });
        }

        /// <summary>
        /// Get item suggestions for the cart screen:
        /// - "Did you forget?" → items from same categories not in cart
        /// - Other category tabs → random other categories
        /// </summary>
        [HttpGet("{branchId}/suggestions")]
        public async Task<IActionResult> GetCartSuggestions(int branchId, [FromQuery] int maxPerGroup = 10)
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            // Get catalog item ids already in cart
            var cartItemIds = await context.OnlineCarts
                .Where(c => c.BuyerUserId == buyerUserId && c.BranchId == branchId)
                .SelectMany(c => c.Items.Select(i => i.OnlineCatalogItemId))
                .ToListAsync();

            // Get category ids of items in cart
            var cartCategoryIds = await context.OnlineCatalogItems
                .Where(c => cartItemIds.Contains(c.Id))
                .Select(c => c.CategoryId)
                .Distinct()
                .ToListAsync();

            // Items available in branch, not already in cart
            var availableItems = await context.OnlineCatalogItems
                .Where(c => c.BranchId == branchId && c.IsAvailable && !cartItemIds.Contains(c.Id))
                .Include(c => c.Item)
                .Include(c => c.Category)
                .Include(c => c.Images)
                .Include(c => c.Variants!)
                    .ThenInclude(v => v.ItemVariant)
                .ToListAsync();

            // Helper to project item to response shape
            static object ProjectItem(OnlineCatalogItem c)
            {
                var price = c.OnlinePrice ?? c.Item?.SalesRate ?? 0;
                var mrp = c.OnlineMrp ?? c.Item?.MRP;
                int? discount = null;
                if (mrp.HasValue && mrp > 0 && price < mrp)
                    discount = (int)Math.Round((1 - price / mrp.Value) * 100);

                var unitLabel = !string.IsNullOrWhiteSpace(c.UnitLabel)
                    ? c.UnitLabel
                    : (!string.IsNullOrWhiteSpace(c.Item?.Unit) ? c.Item.Unit : c.Item?.BaseUnit);

                var hasVariants = c.Item?.HasVariants ?? false;
                var variants = hasVariants && c.Variants != null
                    ? c.Variants
                        .Where(v => v.IsAvailable)
                        .OrderBy(v => v.DisplayOrder)
                        .Select(v => new {
                            id = v.Id,
                            name = v.ItemVariant?.Name ?? "",
                            price = v.OnlinePrice ?? v.ItemVariant?.SaleRate ?? v.ItemVariant?.Price ?? 0,
                            mrp = v.OnlineMrp ?? v.ItemVariant?.MRP,
                            unitLabel = !string.IsNullOrWhiteSpace(v.UnitLabel) ? v.UnitLabel : null,
                            stock = hasVariants && c.Item?.VariantType == VariantType.Feature
                                ? v.ItemVariant?.Stock ?? 0
                                : v.ItemVariant?.Multiplier > 0
                                    ? (decimal)Math.Floor((double)(c.Item?.Stock ?? 0) / (double)(v.ItemVariant.Multiplier))
                                    : c.Item?.Stock ?? 0
                        })
                        .ToList()
                    : null;

                return new
                {
                    id = c.Id,
                    name = c.OnlineName ?? c.Item?.ItemName ?? "",
                    shortDescription = c.ShortDescription,
                    price,
                    mrp,
                    unitLabel,
                    imageUrl = c.Images?.OrderBy(i => i.DisplayOrder).FirstOrDefault()?.ImageUrl ?? c.Item?.ImageUrl,
                    hasVariants,
                    discountPercent = discount,
                    stock = c.Item?.Stock ?? 0,
                    variants
                };
            }

            var groups = new List<object>();

            // Group 1: "Did you forget?" — same categories first, filled from others if < 6
            const int didYouForgetMin = 6;

            var sameCategItemsList = availableItems
                .Where(c => cartCategoryIds.Contains(c.CategoryId))
                .Take(didYouForgetMin)
                .ToList();

            var usedIdsInGroup1 = sameCategItemsList.Select(c => c.Id).ToHashSet();

            if (sameCategItemsList.Count < didYouForgetMin)
            {
                var needed = didYouForgetMin - sameCategItemsList.Count;
                var fillerItems = availableItems
                    .Where(c => !usedIdsInGroup1.Contains(c.Id) && !cartCategoryIds.Contains(c.CategoryId))
                    .Take(needed)
                    .ToList();

                sameCategItemsList.AddRange(fillerItems);
                foreach (var f in fillerItems) usedIdsInGroup1.Add(f.Id);
            }

            if (sameCategItemsList.Any())
            {
                groups.Add(new { title = "Did you forget?", items = sameCategItemsList.Select(c => ProjectItem(c)).ToList() });
            }

            // Additional groups: other categories not already shown in group 1
            var otherCategoryGroups = availableItems
                .Where(c => !usedIdsInGroup1.Contains(c.Id))
                .GroupBy(c => new { c.CategoryId, CategoryName = c.Category?.CategoryName ?? "" })
                .OrderBy(_ => Guid.NewGuid()) // random order
                .Take(2)
                .Select(g => new
                {
                    title = g.Key.CategoryName,
                    items = g.Take(maxPerGroup).Select(c => ProjectItem(c)).ToList<object>()
                })
                .ToList();

            groups.AddRange(otherCategoryGroups);

            return Ok(new { branchId, groups });
        }

        private async Task<BuyerCartResponseDto> BuildCartResponseAsync(string buyerUserId, int branchId)
        {
            var feeInfo = await context.DeliveryAreas
                .Where(a => a.BranchId == branchId && a.IsActive)
                .OrderBy(a => a.DeliveryCharge)
                .ThenBy(a => a.Id)
                .Select(a => new
                {
                    a.DeliveryCharge,
                    a.HandlingFee
                })
                .FirstOrDefaultAsync();

            var cart = await context.OnlineCarts
                .Where(c => c.BuyerUserId == buyerUserId && c.BranchId == branchId)
                .Include(c => c.Items)
                    .ThenInclude(i => i.OnlineCatalogItem)
                        .ThenInclude(ci => ci!.Item)
                .Include(c => c.Items)
                    .ThenInclude(i => i.OnlineCatalogItem)
                        .ThenInclude(ci => ci!.Images)
                .Include(c => c.Items)
                    .ThenInclude(i => i.OnlineCatalogItemVariant)
                        .ThenInclude(v => v!.ItemVariant)
                .FirstOrDefaultAsync();

            if (cart == null)
            {
                return new BuyerCartResponseDto
                {
                    BranchId = branchId,
                    DeliveryFee = feeInfo?.DeliveryCharge,
                    HandlingFee = feeInfo?.HandlingFee
                };
            }

            var result = new BuyerCartResponseDto
            {
                CartId = cart.Id,
                BranchId = cart.BranchId,
                StoreId = cart.StoreId,
                DeliveryFee = feeInfo?.DeliveryCharge,
                HandlingFee = feeInfo?.HandlingFee
            };

            foreach (var ci in cart.Items.OrderBy(i => i.CreatedAt))
            {
                var catalog = ci.OnlineCatalogItem;
                if (catalog == null || !catalog.IsAvailable)
                    continue;

                var item = catalog.Item;
                var variant = ci.OnlineCatalogItemVariant;

                var hasVariant = variant != null;
                var price = hasVariant
                    ? variant!.OnlinePrice ?? variant.ItemVariant?.SaleRate ?? variant.ItemVariant?.Price ?? catalog.OnlinePrice ?? item?.SalesRate ?? 0
                    : catalog.OnlinePrice ?? item?.SalesRate ?? 0;

                var mrp = hasVariant
                    ? variant!.OnlineMrp ?? variant.ItemVariant?.MRP ?? catalog.OnlineMrp ?? item?.MRP
                    : catalog.OnlineMrp ?? item?.MRP;

                var stock = hasVariant && item?.HasVariants == true && item?.VariantType == VariantType.Feature
                    ? Math.Max(0, variant!.ItemVariant?.Stock ?? 0)
                    : hasVariant && variant?.ItemVariant?.Multiplier > 0
                        ? (decimal)Math.Max(0, Math.Floor((double)(item?.Stock ?? 0) / (double)variant!.ItemVariant!.Multiplier))
                        : Math.Max(0, item?.Stock ?? 0);

                var isOutOfStock = stock <= 0;
                var isQuantityExceeded = ci.Quantity > stock;

                var lineTotal = price * ci.Quantity;
                var lineMrpTotal = mrp.HasValue ? mrp.Value * ci.Quantity : (decimal?)null;

                var cartItemDto = new BuyerCartItemDto
                {
                    CartItemId = ci.Id,
                    CatalogItemId = catalog.Id,
                    CatalogVariantId = ci.OnlineCatalogItemVariantId,
                    Name = catalog.OnlineName ?? item?.ItemName ?? string.Empty,
                    VariantName = variant?.ItemVariant?.Name,
                    UnitLabel = hasVariant ? variant?.UnitLabel : catalog.UnitLabel,
                    ImageUrl = catalog.Images?.OrderBy(x => x.DisplayOrder).Select(x => x.ImageUrl).FirstOrDefault() ?? item?.ImageUrl,
                    Quantity = ci.Quantity,
                    UnitPrice = price,
                    UnitMrp = mrp,
                    LineTotal = lineTotal,
                    LineMrpTotal = lineMrpTotal,
                    AvailableStock = stock,
                    IsOutOfStock = isOutOfStock,
                    IsQuantityExceeded = isQuantityExceeded,
                    HasVariants = item?.HasVariants ?? false
                };

                result.Items.Add(cartItemDto);
            }

            result.ItemCount = result.Items.Sum(i => i.Quantity);
            result.TotalAmount = result.Items.Sum(i => i.LineTotal);
            result.TotalMrp = result.Items.Sum(i => i.LineMrpTotal ?? i.LineTotal);
            result.TotalSavings = result.Items.Sum(i =>
                i.UnitMrp.HasValue && i.UnitMrp.Value > i.UnitPrice
                    ? (i.UnitMrp.Value - i.UnitPrice) * i.Quantity
                    : 0);
            result.HasStockIssues = result.Items.Any(i => i.IsOutOfStock || i.IsQuantityExceeded);

            return result;
        }
    }
}
