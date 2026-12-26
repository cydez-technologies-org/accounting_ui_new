using BillingManagementSystem.Api.Services;
using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "SuperAdmin,Administrator,Manager")]
    public class OnlineCatalogController(ApplicationDbContext context, IWebHostEnvironment env, ITenantService tenantService) : ControllerBase
    {
        private int? GetStoreId() =>
            int.TryParse(User.FindFirst("StoreId")?.Value, out var id) ? id : null;

        private int? GetBranchId() =>
            int.TryParse(User.FindFirst("BranchId")?.Value, out var id) ? id : null;

        // ════════════════════════════════════════════
        //  ADMIN ENDPOINTS
        // ════════════════════════════════════════════

        /// <summary>
        /// Get all catalog items for a branch (admin view)
        /// </summary>
        [HttpGet("{branchId}")]
        public async Task<IActionResult> GetCatalogItems(int branchId, [FromQuery] int? categoryId = null)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var query = context.OnlineCatalogItems
                .Where(c => c.StoreId == storeId && c.BranchId == branchId)
                .Include(c => c.Item)
                .Include(c => c.Item!.Category)
                .Include(c => c.Images)
                .Include(c => c.Highlights)
                .Include(c => c.Variants!)
                    .ThenInclude(v => v.ItemVariant)
                .AsQueryable();

            if (categoryId.HasValue)
                query = query.Where(c => c.Item!.CategoryId == categoryId.Value);

            var items = await query.OrderBy(c => c.DisplayOrder).ToListAsync();

            var result = items.Select(c => new OnlineCatalogItemDto
            {
                Id = c.Id,
                ItemId = c.ItemId,
                CategoryId = CategoryIdOf(c),
                CategoryName = CategoryNameOf(c),
                ItemName = c.Item?.ItemName ?? "",
                OnlineName = c.OnlineName,
                ShortDescription = c.ShortDescription,
                Description = c.Description,
                OnlinePrice = c.OnlinePrice,
                OnlineMrp = c.OnlineMrp,
                UnitLabel = c.UnitLabel,
                DisplayOrder = c.DisplayOrder,
                IsAvailable = c.IsAvailable,
                Images = c.Images?.OrderBy(i => i.DisplayOrder).Select(i => new OnlineCatalogItemImageDto
                {
                    Id = i.Id,
                    ImageUrl = i.ImageUrl,
                    DisplayOrder = i.DisplayOrder
                }).ToList() ?? new(),
                Highlights = c.Highlights?.OrderBy(h => h.DisplayOrder).Select(h => new OnlineCatalogItemHighlightDto
                {
                    Id = h.Id,
                    Key = h.Key,
                    Value = h.Value,
                    DisplayOrder = h.DisplayOrder
                }).ToList() ?? new(),
                Variants = c.Variants?.OrderBy(v => v.DisplayOrder).Select(v => new OnlineCatalogItemVariantDto
                {
                    Id = v.Id,
                    ItemVariantId = v.ItemVariantId,
                    VariantName = v.ItemVariant?.Name ?? "",
                    OnlinePrice = v.OnlinePrice,
                    OnlineMrp = v.OnlineMrp,
                    UnitLabel = v.UnitLabel,
                    IsAvailable = v.IsAvailable,
                    DisplayOrder = v.DisplayOrder,
                    CurrentStock = v.ItemVariant?.Stock ?? 0
                }).ToList() ?? new(),
                CurrentStock = c.Item?.HasVariants == true && c.Item.VariantType == BillingManagementSystem.Domain.Enums.VariantType.Feature
                    ? c.Variants?.Sum(v => v.ItemVariant?.Stock ?? 0) ?? 0
                    : c.Item?.Stock ?? 0,
                OnlineAvailableQty = c.OnlineAvailableQty
            });

            return Ok(result);
        }

        /// <summary>
        /// Get a single catalog item detail (admin)
        /// </summary>
        [HttpGet("item/{id}")]
        public async Task<IActionResult> GetCatalogItem(int id)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var c = await context.OnlineCatalogItems
                .Where(x => x.Id == id && x.StoreId == storeId)
                .Include(x => x.Item)
                .Include(x => x.Item!.Category)
                .Include(x => x.Images)
                .Include(x => x.Highlights)
                .Include(x => x.Variants!)
                    .ThenInclude(v => v.ItemVariant)
                .FirstOrDefaultAsync();

            if (c == null)
                return NotFound(new { Message = "Catalog item not found." });

            return Ok(new OnlineCatalogItemDto
            {
                Id = c.Id,
                ItemId = c.ItemId,
                CategoryId = CategoryIdOf(c),
                CategoryName = CategoryNameOf(c),
                ItemName = c.Item?.ItemName ?? "",
                OnlineName = c.OnlineName,
                ShortDescription = c.ShortDescription,
                Description = c.Description,
                OnlinePrice = c.OnlinePrice,
                OnlineMrp = c.OnlineMrp,
                UnitLabel = c.UnitLabel,
                DisplayOrder = c.DisplayOrder,
                IsAvailable = c.IsAvailable,
                Images = c.Images?.OrderBy(i => i.DisplayOrder).Select(i => new OnlineCatalogItemImageDto
                {
                    Id = i.Id,
                    ImageUrl = i.ImageUrl,
                    DisplayOrder = i.DisplayOrder
                }).ToList() ?? new(),
                Highlights = c.Highlights?.OrderBy(h => h.DisplayOrder).Select(h => new OnlineCatalogItemHighlightDto
                {
                    Id = h.Id,
                    Key = h.Key,
                    Value = h.Value,
                    DisplayOrder = h.DisplayOrder
                }).ToList() ?? new(),
                Variants = c.Variants?.OrderBy(v => v.DisplayOrder).Select(v => new OnlineCatalogItemVariantDto
                {
                    Id = v.Id,
                    ItemVariantId = v.ItemVariantId,
                    VariantName = v.ItemVariant?.Name ?? "",
                    OnlinePrice = v.OnlinePrice,
                    OnlineMrp = v.OnlineMrp,
                    UnitLabel = v.UnitLabel,
                    IsAvailable = v.IsAvailable,
                    DisplayOrder = v.DisplayOrder,
                    CurrentStock = v.ItemVariant?.Stock ?? 0
                }).ToList() ?? new(),
                CurrentStock = c.Item?.HasVariants == true && c.Item.VariantType == BillingManagementSystem.Domain.Enums.VariantType.Feature
                    ? c.Variants?.Sum(v => v.ItemVariant?.Stock ?? 0) ?? 0
                    : c.Item?.Stock ?? 0,
                OnlineAvailableQty = c.OnlineAvailableQty
            });
        }

        /// <summary>
        /// Add an item to the online catalog
        /// </summary>
        [HttpPost("{branchId}")]
        public async Task<IActionResult> CreateCatalogItem(int branchId, [FromBody] CreateOnlineCatalogItemDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            // Check if item already exists in catalog for this branch
            var exists = await context.OnlineCatalogItems
                .AnyAsync(c => c.StoreId == storeId && c.BranchId == branchId && c.ItemId == dto.ItemId);

            if (exists)
                return Conflict(new { Message = "This item is already in the online catalog for this branch." });

            var catalogItem = new OnlineCatalogItem
            {
                StoreId = storeId.Value,
                BranchId = branchId,
                ItemId = dto.ItemId,
                CategoryId = dto.CategoryId,
                OnlineName = dto.OnlineName,
                ShortDescription = dto.ShortDescription,
                Description = dto.Description,
                OnlinePrice = dto.OnlinePrice,
                OnlineMrp = dto.OnlineMrp,
                UnitLabel = dto.UnitLabel,
                DisplayOrder = dto.DisplayOrder,
                IsAvailable = dto.IsAvailable,
                OnlineAvailableQty = dto.OnlineAvailableQty,
                CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
            };

            context.OnlineCatalogItems.Add(catalogItem);
            await context.SaveChangesAsync();

            // Add images
            if (dto.Images?.Any() == true)
            {
                var images = dto.Images.Select(i => new OnlineCatalogItemImage
                {
                    OnlineCatalogItemId = catalogItem.Id,
                    ImageUrl = i.ImageUrl,
                    DisplayOrder = i.DisplayOrder
                }).ToList();
                context.OnlineCatalogItemImages.AddRange(images);
            }

            // Add highlights
            if (dto.Highlights?.Any() == true)
            {
                var highlights = dto.Highlights.Select(h => new OnlineCatalogItemHighlight
                {
                    OnlineCatalogItemId = catalogItem.Id,
                    Key = h.Key,
                    Value = h.Value,
                    DisplayOrder = h.DisplayOrder
                }).ToList();
                context.OnlineCatalogItemHighlights.AddRange(highlights);
            }

            // Add variants
            if (dto.Variants?.Any() == true)
            {
                var variants = dto.Variants.Select(v => new OnlineCatalogItemVariant
                {
                    OnlineCatalogItemId = catalogItem.Id,
                    ItemVariantId = v.ItemVariantId,
                    OnlinePrice = v.OnlinePrice,
                    OnlineMrp = v.OnlineMrp,
                    UnitLabel = v.UnitLabel,
                    IsAvailable = v.IsAvailable,
                    DisplayOrder = v.DisplayOrder
                }).ToList();
                context.OnlineCatalogItemVariants.AddRange(variants);
            }

            await context.SaveChangesAsync();

            return Ok(new { Message = "Item added to online catalog.", catalogItem.Id });
        }

        /// <summary>
        /// Update catalog item details
        /// </summary>
        [HttpPut("item/{id}")]
        public async Task<IActionResult> UpdateCatalogItem(int id, [FromBody] UpdateOnlineCatalogItemDto dto)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var item = await context.OnlineCatalogItems
                .FirstOrDefaultAsync(c => c.Id == id && c.StoreId == storeId);

            if (item == null)
                return NotFound(new { Message = "Catalog item not found." });

            if (dto.OnlineName != null) item.OnlineName = dto.OnlineName;
            if (dto.ShortDescription != null) item.ShortDescription = dto.ShortDescription;
            if (dto.Description != null) item.Description = dto.Description;
            if (dto.OnlinePrice.HasValue) item.OnlinePrice = dto.OnlinePrice;
            if (dto.OnlineMrp.HasValue) item.OnlineMrp = dto.OnlineMrp;
            if (dto.UnitLabel != null) item.UnitLabel = dto.UnitLabel;
            if (dto.CategoryId.HasValue) item.CategoryId = dto.CategoryId.Value;
            if (dto.DisplayOrder.HasValue) item.DisplayOrder = dto.DisplayOrder.Value;
            if (dto.IsAvailable.HasValue) item.IsAvailable = dto.IsAvailable.Value;
            if (dto.OnlineAvailableQty.HasValue) item.OnlineAvailableQty = dto.OnlineAvailableQty.Value;
            item.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await context.SaveChangesAsync();
            return Ok(new { Message = "Catalog item updated." });
        }

        /// <summary>
        /// Delete a catalog item (and all related images, highlights, variants)
        /// </summary>
        [HttpDelete("item/{id}")]
        public async Task<IActionResult> DeleteCatalogItem(int id)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var item = await context.OnlineCatalogItems
                .Include(c => c.Images)
                .Include(c => c.Highlights)
                .Include(c => c.Variants)
                .FirstOrDefaultAsync(c => c.Id == id && c.StoreId == storeId);

            if (item == null)
                return NotFound(new { Message = "Catalog item not found." });

            context.OnlineCatalogItems.Remove(item);
            await context.SaveChangesAsync();
            return Ok(new { Message = "Catalog item removed from online store." });
        }

        // ════════════════════════════════════════════
        //  IMAGES MANAGEMENT
        // ════════════════════════════════════════════

        /// <summary>
        /// Upload images to a catalog item (multipart/form-data)
        /// </summary>
        [HttpPost("item/{catalogItemId}/images")]
        public async Task<IActionResult> UploadImages(int catalogItemId, [FromForm] List<IFormFile> images)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            if (images == null || images.Count == 0)
                return BadRequest(new { Message = "No images provided." });

            var exists = await context.OnlineCatalogItems.AnyAsync(c => c.Id == catalogItemId && c.StoreId == storeId);
            if (!exists)
                return NotFound(new { Message = "Catalog item not found." });

            var savedImages = await SaveCatalogImagesAsync(images);

            var lastOrder = await context.OnlineCatalogItemImages
                .Where(i => i.OnlineCatalogItemId == catalogItemId)
                .MaxAsync(i => (int?)i.DisplayOrder) ?? -1;

            var entities = savedImages.Select((url, index) => new OnlineCatalogItemImage
            {
                OnlineCatalogItemId = catalogItemId,
                ImageUrl = url,
                DisplayOrder = lastOrder + 1 + index
            }).ToList();

            context.OnlineCatalogItemImages.AddRange(entities);
            await context.SaveChangesAsync();

            return Ok(new
            {
                Message = $"{entities.Count} image(s) uploaded.",
                Images = entities.Select(e => new { e.Id, e.ImageUrl, e.DisplayOrder })
            });
        }

        /// <summary>
        /// Delete an image
        /// </summary>
        [HttpDelete("images/{imageId}")]
        public async Task<IActionResult> DeleteImage(int imageId)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var image = await context.OnlineCatalogItemImages
                .Include(i => i.OnlineCatalogItem)
                .FirstOrDefaultAsync(i => i.Id == imageId && i.OnlineCatalogItem!.StoreId == storeId);

            if (image == null)
                return NotFound(new { Message = "Image not found." });

            context.OnlineCatalogItemImages.Remove(image);
            await context.SaveChangesAsync();
            return Ok(new { Message = "Image deleted." });
        }

        // ════════════════════════════════════════════
        //  HIGHLIGHTS MANAGEMENT
        // ════════════════════════════════════════════

        /// <summary>
        /// Set highlights for a catalog item (replaces all existing)
        /// </summary>
        [HttpPut("item/{catalogItemId}/highlights")]
        public async Task<IActionResult> SetHighlights(int catalogItemId, [FromBody] List<CreateOnlineCatalogItemHighlightDto> highlights)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var exists = await context.OnlineCatalogItems.AnyAsync(c => c.Id == catalogItemId && c.StoreId == storeId);
            if (!exists)
                return NotFound(new { Message = "Catalog item not found." });

            // Remove existing highlights
            var existing = await context.OnlineCatalogItemHighlights
                .Where(h => h.OnlineCatalogItemId == catalogItemId)
                .ToListAsync();
            context.OnlineCatalogItemHighlights.RemoveRange(existing);

            // Add new
            var entities = highlights.Select(h => new OnlineCatalogItemHighlight
            {
                OnlineCatalogItemId = catalogItemId,
                Key = h.Key,
                Value = h.Value,
                DisplayOrder = h.DisplayOrder
            }).ToList();

            context.OnlineCatalogItemHighlights.AddRange(entities);
            await context.SaveChangesAsync();
            return Ok(new { Message = $"{entities.Count} highlight(s) saved." });
        }

        // ════════════════════════════════════════════
        //  VARIANTS MANAGEMENT
        // ════════════════════════════════════════════

        /// <summary>
        /// Set online variants for a catalog item (replaces all existing)
        /// </summary>
        [HttpPut("item/{catalogItemId}/variants")]
        public async Task<IActionResult> SetVariants(int catalogItemId, [FromBody] List<CreateOnlineCatalogItemVariantDto> variants)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var exists = await context.OnlineCatalogItems.AnyAsync(c => c.Id == catalogItemId && c.StoreId == storeId);
            if (!exists)
                return NotFound(new { Message = "Catalog item not found." });

            // Remove existing
            var existing = await context.OnlineCatalogItemVariants
                .Where(v => v.OnlineCatalogItemId == catalogItemId)
                .ToListAsync();
            context.OnlineCatalogItemVariants.RemoveRange(existing);

            // Add new
            var entities = variants.Select(v => new OnlineCatalogItemVariant
            {
                OnlineCatalogItemId = catalogItemId,
                ItemVariantId = v.ItemVariantId,
                OnlinePrice = v.OnlinePrice,
                OnlineMrp = v.OnlineMrp,
                UnitLabel = v.UnitLabel,
                IsAvailable = v.IsAvailable,
                DisplayOrder = v.DisplayOrder
            }).ToList();

            context.OnlineCatalogItemVariants.AddRange(entities);
            await context.SaveChangesAsync();
            return Ok(new { Message = $"{entities.Count} variant(s) saved." });
        }

        // ════════════════════════════════════════════
        //  PUBLIC BUYER ENDPOINTS
        // ════════════════════════════════════════════

        /// <summary>
        /// Get categories that have online catalog items for a branch
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/categories/{branchId}")]
        public async Task<IActionResult> GetPublicCategories(int branchId)
        {
            var categories = await context.OnlineCatalogItems
                .Where(c => c.BranchId == branchId && c.IsAvailable && c.Item != null && c.Item.IsActive)
                .GroupBy(c => new { c.Item!.CategoryId, c.Item.Category!.CategoryName })
                .Select(g => new PublicCategoryDto
                {
                    CategoryId = g.Key.CategoryId,
                    CategoryName = g.Key.CategoryName,
                    ItemCount = g.Count()
                })
                .ToListAsync();

            // Sort after decoding, so "TEA &amp; COFFEE" sorts as "TEA & COFFEE".
            foreach (var category in categories)
                category.CategoryName = CategoryText(category.CategoryName);

            return Ok(categories.OrderBy(c => c.CategoryName, StringComparer.OrdinalIgnoreCase).ToList());
        }

        /// <summary>
        /// Get catalog items for buyers (grouped by category with pagination)
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/items/{branchId}")]
        public async Task<IActionResult> GetPublicItems(
            int branchId,
            [FromQuery] int? categoryId = null,
            [FromQuery] string? search = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var query = context.OnlineCatalogItems
                .Where(c => c.BranchId == branchId && c.IsAvailable && c.Item != null && c.Item.IsActive)
                .Include(c => c.Item)
                .Include(c => c.Item!.Category)
                .Include(c => c.Images)
                .Include(c => c.Variants!)
                    .ThenInclude(v => v.ItemVariant)
                .AsQueryable();

            if (categoryId.HasValue)
                query = query.Where(c => c.Item!.CategoryId == categoryId.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(c =>
                    (c.OnlineName ?? c.Item!.ItemName).ToLower().Contains(searchLower) ||
                    (c.ShortDescription ?? "").ToLower().Contains(searchLower));
            }

            var totalItems = await query.CountAsync();

            var items = await query
                .OrderBy(c => c.Item!.Category!.CategoryName)
                .ThenBy(c => c.DisplayOrder)
                .ThenBy(c => c.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var grouped = items.GroupBy(c => new { CategoryId = CategoryIdOf(c), CategoryName = CategoryNameOf(c) })
                .Select(g => new
                {
                    categoryId = g.Key.CategoryId,
                    categoryName = g.Key.CategoryName,
                    items = g.Select(c =>
                    {
                        var (price, mrp) = ListPrice(c);
                        int? discount = null;
                        if (mrp.HasValue && mrp > 0 && price < mrp)
                            discount = (int)Math.Round((1 - price / mrp.Value) * 100);

                        return new PublicCatalogItemListDto
                        {
                            Id = c.Id,
                            Name = c.OnlineName ?? c.Item?.ItemName ?? "",
                            ShortDescription = c.ShortDescription,
                            Price = price,
                            Mrp = mrp,
                            UnitLabel = !string.IsNullOrWhiteSpace(c.UnitLabel)
                                ? c.UnitLabel
                                : (!string.IsNullOrWhiteSpace(c.Item!.Unit) ? c.Item.Unit : c.Item.BaseUnit),
                            ImageUrl = c.Images?.OrderBy(i => i.DisplayOrder).FirstOrDefault()?.ImageUrl ?? c.Item?.ImageUrl,
                            HasVariants = (c.Item?.HasVariants ?? false) || LiveVariants(c).Any(),
                            DiscountPercent = discount,
                            TaxPercent = c.Item?.Tax ?? 0,
                            TaxInclusive = c.Item?.SalesInclusive ?? false,
                            Stock = c.Item?.HasVariants == true && c.Item.VariantType == VariantType.Feature
                                ? Math.Max(0, LiveVariants(c).Sum(v => v.ItemVariant!.Stock))
                                : Math.Max(0, c.Item?.Stock ?? 0)
                        };
                    }).ToList()
                }).ToList();

            var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

            return Ok(new
            {
                page,
                pageSize,
                totalItems,
                totalPages,
                data = grouped
            });
        }

        /// <summary>
        /// Search items for buyers (flat list with pagination)
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/items/{branchId}/search")]
        public async Task<IActionResult> SearchPublicItems(
            int branchId,
            [FromQuery] string q,
            [FromQuery] int? categoryId = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (string.IsNullOrWhiteSpace(q))
                return BadRequest(new { Message = "Query parameter 'q' is required." });

            if (page <= 0) page = 1;
            if (pageSize <= 0) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var queryLower = q.Trim().ToLower();

            var query = context.OnlineCatalogItems
                .Where(c => c.BranchId == branchId && c.IsAvailable && c.Item != null && c.Item.IsActive)
                .Include(c => c.Item)
                .Include(c => c.Item!.Category)
                .Include(c => c.Images)
                .Include(c => c.Variants!)
                    .ThenInclude(v => v.ItemVariant)
                .Where(c =>
                    (c.OnlineName ?? c.Item!.ItemName).ToLower().Contains(queryLower) ||
                    (c.ShortDescription ?? "").ToLower().Contains(queryLower) ||
                    (c.Description ?? "").ToLower().Contains(queryLower));

            if (categoryId.HasValue)
                query = query.Where(c => c.Item!.CategoryId == categoryId.Value);

            var totalItems = await query.CountAsync();

            var items = await query
                .OrderBy(c => c.Item!.Category!.CategoryName)
                .ThenBy(c => c.DisplayOrder)
                .ThenBy(c => c.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var result = items.Select(c =>
            {
                var (price, mrp) = ListPrice(c);
                int? discount = null;
                if (mrp.HasValue && mrp > 0 && price < mrp)
                    discount = (int)Math.Round((1 - price / mrp.Value) * 100);

                return new
                {
                    id = c.Id,
                    categoryId = CategoryIdOf(c),
                    categoryName = CategoryNameOf(c),
                    name = c.OnlineName ?? c.Item?.ItemName ?? "",
                    shortDescription = c.ShortDescription,
                    price,
                    mrp,
                    unitLabel = !string.IsNullOrWhiteSpace(c.UnitLabel)
                        ? c.UnitLabel
                        : (!string.IsNullOrWhiteSpace(c.Item!.Unit) ? c.Item.Unit : c.Item.BaseUnit),
                    imageUrl = c.Images?.OrderBy(i => i.DisplayOrder).FirstOrDefault()?.ImageUrl ?? c.Item?.ImageUrl,
                    hasVariants = (c.Item?.HasVariants ?? false) || LiveVariants(c).Any(),
                    discountPercent = discount,
                    taxPercent = c.Item?.Tax ?? 0,
                    taxInclusive = c.Item?.SalesInclusive ?? false,
                    stock = c.Item?.HasVariants == true && c.Item.VariantType == VariantType.Feature
                        ? Math.Max(0, LiveVariants(c).Sum(v => v.ItemVariant!.Stock))
                        : Math.Max(0, c.Item?.Stock ?? 0)
                };
            }).ToList();

            var totalPages = totalItems == 0 ? 0 : (int)Math.Ceiling(totalItems / (double)pageSize);

            return Ok(new
            {
                query = q,
                page,
                pageSize,
                totalItems,
                totalPages,
                data = result
            });
        }

        /// <summary>
        /// Catalog variants the website may sell: switched on in the catalog, and still an active
        /// variant of the item. Renaming a variant in the item screen replaces it with a new one
        /// (variants are matched by name), so the catalog can point at a switched-off variant.
        /// </summary>
        private static IEnumerable<OnlineCatalogItemVariant> LiveVariants(OnlineCatalogItem c) =>
            StorefrontPricing.LiveVariants(c);

        /// <summary>
        /// A catalog entry's category is the item's current category in the item master. The
        /// entry's own CategoryId is only a copy taken when it was added, and goes stale when
        /// the item is moved to another category.
        /// </summary>
        private static int CategoryIdOf(OnlineCatalogItem c) => c.Item?.CategoryId ?? c.CategoryId;

        private static string CategoryNameOf(OnlineCatalogItem c) => CategoryText(c.Item?.Category?.CategoryName);

        /// <summary>Some category names are saved HTML-escaped ("TEA &amp;amp; COFFEE"); show them as typed.</summary>
        private static string CategoryText(string? name) => System.Net.WebUtility.HtmlDecode(name ?? "").Trim();

        /// <summary>
        /// Price shown in the public lists. An item sold in variants shows its cheapest available
        /// variant ("From ₹X" on the website), since the item's own rate is often 0 for those.
        /// </summary>
        private static (decimal Price, decimal? Mrp) ListPrice(OnlineCatalogItem c)
        {
            var cheapest = LiveVariants(c)
                .Select(v => new
                {
                    Price = v.OnlinePrice ?? v.ItemVariant?.SaleRate ?? v.ItemVariant?.Price ?? 0,
                    Mrp = v.OnlineMrp ?? v.ItemVariant?.MRP
                })
                .Where(v => v.Price > 0)
                .OrderBy(v => v.Price)
                .FirstOrDefault();
            if (cheapest != null)
                return (cheapest.Price, cheapest.Mrp);
            return (c.OnlinePrice ?? c.Item?.SalesRate ?? 0, c.OnlineMrp ?? c.Item?.MRP);
        }

        /// <summary>
        /// Get full item detail for buyers (product page)
        /// </summary>
        [AllowAnonymous]
        [HttpGet("public/item/{id}")]
        public async Task<IActionResult> GetPublicItemDetail(int id)
        {
            var c = await context.OnlineCatalogItems
                .Where(x => x.Id == id && x.IsAvailable && x.Item != null && x.Item.IsActive)
                .Include(x => x.Item)
                .Include(x => x.Images)
                .Include(x => x.Highlights)
                .Include(x => x.Variants!.Where(v => v.IsAvailable))
                    .ThenInclude(v => v.ItemVariant)
                .FirstOrDefaultAsync();

            if (c == null)
                return NotFound(new { Message = "Item not found." });

            var price = StorefrontPricing.Price(c);
            var mrp = StorefrontPricing.Mrp(c);
            int? discount = null;
            if (mrp.HasValue && mrp > 0 && price < mrp)
                discount = (int)Math.Round((1 - price / mrp.Value) * 100);

            var images = c.Images?.OrderBy(i => i.DisplayOrder).Select(i => new OnlineCatalogItemImageDto
            {
                Id = i.Id,
                ImageUrl = i.ImageUrl,
                DisplayOrder = i.DisplayOrder
            }).ToList() ?? new List<OnlineCatalogItemImageDto>();

            if (images.Count == 0 && !string.IsNullOrWhiteSpace(c.Item?.ImageUrl))
            {
                images.Add(new OnlineCatalogItemImageDto
                {
                    Id = 0,
                    ImageUrl = c.Item.ImageUrl,
                    DisplayOrder = 0
                });
            }

            return Ok(new PublicCatalogItemDetailDto
            {
                Id = c.Id,
                Name = c.OnlineName ?? c.Item?.ItemName ?? "",
                ShortDescription = c.ShortDescription,
                Description = c.Description,
                Price = price,
                Mrp = mrp,
                UnitLabel = !string.IsNullOrWhiteSpace(c.UnitLabel)
                    ? c.UnitLabel
                    : (!string.IsNullOrWhiteSpace(c.Item!.Unit) ? c.Item.Unit : c.Item.BaseUnit),
                DiscountPercent = discount,
                TaxPercent = StorefrontPricing.TaxPercent(c),
                TaxInclusive = StorefrontPricing.TaxInclusive(c),
                Stock = StorefrontPricing.Stock(c),
                Images = images,
                Highlights = c.Highlights?.OrderBy(h => h.DisplayOrder).Select(h => new OnlineCatalogItemHighlightDto
                {
                    Id = h.Id,
                    Key = h.Key,
                    Value = h.Value,
                    DisplayOrder = h.DisplayOrder
                }).ToList() ?? new(),
                Variants = LiveVariants(c).OrderBy(v => v.DisplayOrder).Select(v =>
                {
                    var vPrice = StorefrontPricing.Price(v);
                    var vMrp = StorefrontPricing.Mrp(v);
                    int? vDiscount = null;
                    if (vMrp.HasValue && vMrp > 0 && vPrice < vMrp)
                        vDiscount = (int)Math.Round((1 - vPrice / vMrp.Value) * 100);

                    var variantStock = StorefrontPricing.Stock(c, v);

                    return new PublicCatalogVariantDto
                    {
                        Id = v.Id,
                        Name = v.ItemVariant?.Name ?? "",
                        Price = vPrice,
                        Mrp = vMrp,
                        UnitLabel = v.UnitLabel,
                        DiscountPercent = vDiscount,
                        IsAvailable = v.IsAvailable,
                        Stock = variantStock,
                        TaxPercent = StorefrontPricing.TaxPercent(c, v),
                        TaxInclusive = StorefrontPricing.TaxInclusive(c)
                    };
                }).ToList()
            });
        }

        // ════════════════════════════════════════════
        //  HELPER: Save uploaded images
        // ════════════════════════════════════════════

        private async Task<List<string>> SaveCatalogImagesAsync(List<IFormFile> files)
        {
            var urls = new List<string>();
            var uploadsFolder = Path.Combine(env.WebRootPath, "uploads", "catalog");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            foreach (var file in files)
            {
                if (file.Length > 0)
                {
                    var ext = Path.GetExtension(file.FileName);
                    var uniqueName = $"{Guid.NewGuid()}{ext}";
                    var filePath = Path.Combine(uploadsFolder, uniqueName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await file.CopyToAsync(stream);
                    }

                    urls.Add($"/uploads/catalog/{uniqueName}");
                }
            }

            return urls;
        }
    }
}
