using System.Collections.Concurrent;
using BillingManagementSystem.Application.Dtos.Category;
using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BillingManagementSystem.Application.Services
{
    public class CategoryService : ICategoryService
    {
        private readonly ICategoryRepository _repository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _context;
        private readonly IMemoryCache _cache;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromSeconds(60);
        private static readonly ConcurrentDictionary<string, byte> _summaryCacheKeys = new();

        public CategoryService(ICategoryRepository repository, ITenantService tenantService, ApplicationDbContext context, IMemoryCache cache)
        {
            _repository = repository;
            _tenantService = tenantService;
            _context = context;
            _cache = cache;
        }

        private string GetCacheKey() =>
            $"ItemsWithCategory_{_tenantService.GetCurrentStoreId()}_{_tenantService.GetCurrentBranchId()}";

        private string GetCategorySummaryCacheKey() =>
            $"CategorySummaries_{_tenantService.GetCurrentStoreId()}_{_tenantService.GetCurrentBranchId()}";

        public void InvalidateCache()
        {
            _cache.Remove(GetCacheKey());
            _cache.Remove(GetCategorySummaryCacheKey());

            // Clear all branch-specific summary cache keys
            foreach (var key in _summaryCacheKeys.Keys)
            {
                _cache.Remove(key);
            }
            _summaryCacheKeys.Clear();
        }

        // Helper method to calculate GST-inclusive rates and base values (cost/sale)
        // This should match ItemService.CalculateGstRatesAndCost logic
        private static (decimal gstInPurchaseRate, decimal gstInSalesRate, decimal costValue, decimal saleValue) CalculateGstInRates(
            decimal purchaseRate, decimal salesRate, decimal tax, bool salesInclusive, bool purchaseInclusive)
        {
            decimal taxMultiplier = 1 + (tax / 100);
            
            // Calculate GstInPurchaseRate and CostValue based on PurchaseInclusive
            decimal gstInPurchaseRate;
            decimal costValue;
            if (purchaseInclusive)
            {
                // Purchase rate already includes GST
                gstInPurchaseRate = purchaseRate;
                costValue = tax > 0 ? Math.Round(purchaseRate / taxMultiplier, 2) : purchaseRate;
            }
            else
            {
                // Purchase rate is exclusive, calculate GST-inclusive rate
                gstInPurchaseRate = Math.Round(purchaseRate * taxMultiplier, 2);
                costValue = purchaseRate;
            }
            
            // Calculate GstInSalesRate and SaleValue based on SalesInclusive
            decimal gstInSalesRate;
            decimal saleValue;
            if (salesInclusive)
            {
                // Sales rate already includes GST
                gstInSalesRate = salesRate;
                saleValue = tax > 0 ? Math.Round(salesRate / taxMultiplier, 2) : salesRate;
            }
            else
            {
                // Sales rate is exclusive, calculate GST-inclusive rate
                gstInSalesRate = Math.Round(salesRate * taxMultiplier, 2);
                saleValue = salesRate;
            }
            
            return (gstInPurchaseRate, gstInSalesRate, costValue, saleValue);
        }

        private static decimal? CalculateGstInRentalRate(decimal? rentalRate, decimal tax, bool salesInclusive)
        {
            if (!rentalRate.HasValue) return null;
            decimal taxMultiplier = 1 + (tax / 100);
            return salesInclusive
                ? rentalRate.Value
                : Math.Round(rentalRate.Value * taxMultiplier, 2);
        }

        private static decimal? CalculateGstInLaundryRate(decimal? laundryRate, decimal tax, bool salesInclusive)
        {
            if (!laundryRate.HasValue) return null;
            decimal taxMultiplier = 1 + (tax / 100);
            return salesInclusive
                ? laundryRate.Value
                : Math.Round(laundryRate.Value * taxMultiplier, 2);
        }

        private static List<string>? DeserializeSerialNumbers(string? serialNumbersJson)
        {
            if (string.IsNullOrWhiteSpace(serialNumbersJson)) return null;
            try { return System.Text.Json.JsonSerializer.Deserialize<List<string>>(serialNumbersJson); }
            catch { return null; }
        }

        private static void ApplyPriceListAdjustment(CategoryItemDto item, PriceList priceList)
        {
            // Determine the base rate based on BaseValue + BaseValueType (Inclusive/Exclusive)
            decimal baseRate;
            if (priceList.BaseValue == PriceListBaseValue.SaleRate)
            {
                baseRate = priceList.BaseValueType == PriceListBaseValueType.Inclusive
                    ? item.GstInSalesRate
                    : item.SalesRate;
            }
            else if (priceList.BaseValue == PriceListBaseValue.MRP)
            {
                baseRate = item.MRP;
            }
            else
            {
                baseRate = priceList.BaseValueType == PriceListBaseValueType.Inclusive
                    ? item.GstInPurchaseRate
                    : item.PurchaseRate;
            }

            // Calculate adjustment amount
            decimal adjustment = priceList.AdjustmentType == PriceListAdjustmentType.Percentage
                ? Math.Round(baseRate * priceList.AdjustmentValue / 100, 2)
                : priceList.AdjustmentValue;

            // Apply increment or decrement
            decimal newRate = priceList.PriceListType == PriceListType.Increment
                ? baseRate + adjustment
                : baseRate - adjustment;

            // Update item prices
            if (priceList.BaseValueType == PriceListBaseValueType.Inclusive)
            {
                // newRate is GST-inclusive, so set GstInSalesRate directly and derive exclusive rate
                item.GstInSalesRate = newRate;
                decimal taxMultiplier = 1 + (item.Tax / 100);
                item.SalesRate = item.SalesInclusive ? newRate : (item.Tax > 0 ? Math.Round(newRate / taxMultiplier, 2) : newRate);
                item.SaleValue = item.SalesInclusive ? (item.Tax > 0 ? Math.Round(newRate / taxMultiplier, 2) : newRate) : Math.Round(newRate / taxMultiplier, 2);
            }
            else
            {
                // newRate is exclusive, recalculate GST-inclusive
                item.SalesRate = newRate;
                var gstRates = CalculateGstInRates(item.PurchaseRate, newRate, item.Tax, item.SalesInclusive, item.PurchaseInclusive);
                item.GstInSalesRate = gstRates.gstInSalesRate;
                item.SaleValue = gstRates.saleValue;
            }

            // Update variant prices
            if (item.Variants != null)
            {
                foreach (var v in item.Variants)
                {
                    decimal vBaseRate;
                    if (priceList.BaseValue == PriceListBaseValue.SaleRate)
                    {
                        vBaseRate = priceList.BaseValueType == PriceListBaseValueType.Inclusive
                            ? v.GstInSalesRate
                            : (v.SaleRate ?? v.Price);
                    }
                    else if (priceList.BaseValue == PriceListBaseValue.MRP)
                    {
                        vBaseRate = v.MRP ?? item.MRP;
                    }
                    else
                    {
                        vBaseRate = priceList.BaseValueType == PriceListBaseValueType.Inclusive
                            ? v.GstInPurchaseRate
                            : (v.PurchaseRate ?? item.PurchaseRate);
                    }

                    decimal vAdj = priceList.AdjustmentType == PriceListAdjustmentType.Percentage
                        ? Math.Round(vBaseRate * priceList.AdjustmentValue / 100, 2)
                        : priceList.AdjustmentValue;

                    decimal vNewRate = priceList.PriceListType == PriceListType.Increment
                        ? vBaseRate + vAdj
                        : vBaseRate - vAdj;

                    v.Price = vNewRate;
                    v.SaleRate = vNewRate;
                    var vTax = v.Tax ?? item.Tax;
                    if (priceList.BaseValueType == PriceListBaseValueType.Inclusive)
                    {
                        v.GstInSalesRate = vNewRate;
                    }
                    else
                    {
                        var vGstRates = CalculateGstInRates(v.PurchaseRate ?? item.PurchaseRate, vNewRate, vTax, item.SalesInclusive, item.PurchaseInclusive);
                        v.GstInSalesRate = vGstRates.gstInSalesRate;
                    }
                }
            }
        }

        private static void ApplyLaundryPriceListAdjustment(CategoryItemDto item, LaundryPriceList priceList)
        {
            // Base is always LaundryRate; Inclusive/Exclusive determines which value to use
            decimal baseRate = priceList.BaseValueType == PriceListBaseValueType.Inclusive
                ? item.GstInLaundryRate ?? 0
                : item.LaundryRate ?? 0;

            if (baseRate <= 0) return;

            decimal adjustment = priceList.AdjustmentType == PriceListAdjustmentType.Percentage
                ? Math.Round(baseRate * priceList.AdjustmentValue / 100, 2)
                : priceList.AdjustmentValue;

            decimal newRate = priceList.PriceListType == PriceListType.Increment
                ? baseRate + adjustment
                : baseRate - adjustment;

            if (priceList.BaseValueType == PriceListBaseValueType.Inclusive)
            {
                item.GstInLaundryRate = newRate;
                decimal taxMultiplier = 1 + (item.Tax / 100);
                item.LaundryRate = item.Tax > 0 ? Math.Round(newRate / taxMultiplier, 2) : newRate;
            }
            else
            {
                item.LaundryRate = newRate;
                item.GstInLaundryRate = CalculateGstInLaundryRate(newRate, item.Tax, item.SalesInclusive);
            }

            // Apply to variants
            if (item.Variants != null)
            {
                foreach (var v in item.Variants)
                {
                    decimal vBase = priceList.BaseValueType == PriceListBaseValueType.Inclusive
                        ? v.GstInLaundryRate ?? 0
                        : v.LaundryRate ?? 0;

                    if (vBase <= 0) continue;

                    decimal vAdj = priceList.AdjustmentType == PriceListAdjustmentType.Percentage
                        ? Math.Round(vBase * priceList.AdjustmentValue / 100, 2)
                        : priceList.AdjustmentValue;

                    decimal vNewRate = priceList.PriceListType == PriceListType.Increment
                        ? vBase + vAdj
                        : vBase - vAdj;

                    if (priceList.BaseValueType == PriceListBaseValueType.Inclusive)
                    {
                        v.GstInLaundryRate = vNewRate;
                        decimal taxMultiplier = 1 + (item.Tax / 100);
                        v.LaundryRate = item.Tax > 0 ? Math.Round(vNewRate / taxMultiplier, 2) : vNewRate;
                    }
                    else
                    {
                        v.LaundryRate = vNewRate;
                        v.GstInLaundryRate = CalculateGstInLaundryRate(vNewRate, item.Tax, item.SalesInclusive);
                    }
                }
            }
        }

        public async Task<CategoryDto> CreateAsync(CreateCategoryDto dto)
        {
            // Check if category already exists
            var existing = await _repository.GetByNameAsync(dto.CategoryName);
            if (existing != null)
            {
                throw new ArgumentException($"Category with name '{dto.CategoryName}' already exists.");
            }

            // Generate category code
            var allCategories = await _repository.GetAllAsync();
            var maxNumber = 0;
            foreach (var cat in allCategories)
            {
                if (cat.CategoryCode != null && cat.CategoryCode.StartsWith("CAT") && int.TryParse(cat.CategoryCode.Substring(3), out int number))
                {
                    if (number > maxNumber)
                        maxNumber = number;
                }
            }
            var categoryCode = $"CAT{(maxNumber + 1):D2}";

            var entity = new Category 
            { 
                StoreId = _tenantService.GetCurrentStoreId(),
                CategoryCode = categoryCode, 
                CategoryName = dto.CategoryName 
            };
            await _repository.AddAsync(entity);
            InvalidateCache();
            return new CategoryDto { Id = entity.Id, CategoryCode = entity.CategoryCode, CategoryName = entity.CategoryName };
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            // Check which transactions use items in this category
            var itemIds = await _context.Items.Where(i => i.CategoryId == id).Select(i => i.Id).ToListAsync();
            if (itemIds.Any())
            {
                var usages = new List<string>();

                if (await _context.PurchaseItems.AnyAsync(pi => itemIds.Contains(pi.ItemId)))
                    usages.Add("Purchase");
                if (await _context.PurchaseOrderItems.AnyAsync(poi => itemIds.Contains(poi.ItemId)))
                    usages.Add("Purchase Order");
                if (await _context.SalesItems.AnyAsync(si => si.ItemId.HasValue && itemIds.Contains(si.ItemId.Value)))
                    usages.Add("Sales");
                if (await _context.PurchaseReturnItems.AnyAsync(pri => itemIds.Contains(pri.ItemId)))
                    usages.Add("Purchase Return");
                if (await _context.SalesReturnItems.AnyAsync(sri => itemIds.Contains(sri.ItemId)))
                    usages.Add("Sales Return");
                if (await _context.DeliveryNoteItems.AnyAsync(dni => itemIds.Contains(dni.ItemId)))
                    usages.Add("Delivery Note");
                if (await _context.QuotationItems.AnyAsync(qi => itemIds.Contains(qi.ItemId)))
                    usages.Add("Quotation");

                if (usages.Any())
                    throw new InvalidOperationException($"Cannot delete this category because it is used in {string.Join(", ", usages)}.");
                else
                    throw new InvalidOperationException("Cannot delete this category because it has items assigned to it.");
            }

            await _repository.DeleteAsync(id);
            InvalidateCache();
            return true;
        }

        public async Task<IEnumerable<CategoryDto>> GetAllAsync()
        {
            var cacheKey = GetCacheKey();
            if (_cache.TryGetValue(cacheKey, out IEnumerable<CategoryDto>? cached) && cached != null)
                return cached;

            var list = await _repository.GetAllAsync();
            
            // If no categories exist for this store, create a default one
            if (!list.Any())
            {
                var defaultCategory = new Category
                {
                    StoreId = _tenantService.GetCurrentStoreId(),
                    CategoryCode = "CAT01",
                    CategoryName = "Default"
                };
                await _repository.AddAsync(defaultCategory);
                
                // Refresh the list
                list = await _repository.GetAllAsync();
            }
            
            // Get GeneralSettings for all branches
            var storeId = _tenantService.GetCurrentStoreId();
            var allSettings = await _context.GeneralSettings.Where(s => s.StoreId == storeId).ToListAsync();
            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);

            // Get all item IDs that have variants
            var itemIds = list.SelectMany(c => c.Items.Select(i => i.Id)).ToList();
            var variants = await _context.ItemVariants
                .Where(v => itemIds.Contains(v.ItemId) && v.IsActive)
                .ToListAsync();
            var variantsByItemId = variants.GroupBy(v => v.ItemId)
                .ToDictionary(g => g.Key, g => g.ToList());
            
            var fallbackBranchId = _tenantService.GetCurrentBranchId();
            var result = list.Select(c => new CategoryDto 
            { 
                Id = c.Id, 
                CategoryCode = c.CategoryCode,
                CategoryName = c.CategoryName,
                Items = c.Items.Select(i => {
                    var gstRates = CalculateGstInRates(i.PurchaseRate, i.SalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                    var effectiveBranchId = i.BranchId ?? fallbackBranchId;
                    var hasSettings = effectiveBranchId.HasValue && settingsDict.ContainsKey(effectiveBranchId.Value);
                    var switchToRegional = hasSettings
                        ? settingsDict[effectiveBranchId!.Value].SwitchToRegionalLanguage 
                        : false;
                    var negativeStock = hasSettings
                        ? settingsDict[effectiveBranchId!.Value].NegativeStockEntry 
                        : true;
                    
                    // Get variants for this item
                    List<CategoryItemVariantDto>? itemVariants = null;
                    
                    if (i.HasVariants && i.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        // For Qty variants, include the base unit as a "virtual" variant with Multiplier=1
                        // All pricing is proportional to the multiplier (base = 1x)
                        var baseUnitName = i.BaseUnit ?? i.Unit ?? "Base";
                        var baseGstRates = CalculateGstInRates(i.PurchaseRate, i.SalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                        var baseVariant = new CategoryItemVariantDto
                        {
                            Id = 0, // 0 indicates base variant (no actual variant record)
                            Name = $"1{baseUnitName}",
                            Multiplier = 1,
                            Price = i.SalesRate,
                            MRP = i.MRP,
                            SaleRate = i.SalesRate,
                            PurchaseRate = i.PurchaseRate,
                            Tax = i.Tax, // Tax percentage stays same for all Qty variants
                            GstInPurchaseRate = baseGstRates.gstInPurchaseRate,
                            GstInSalesRate = baseGstRates.gstInSalesRate,
                            Stock = i.Stock,
                            Barcode = i.Barcode,
                            SerialNumberAvailable = i.SerialNumberAvailable
                        };
                        
                        // Add base variant first, then other variants with proportional pricing
                        var otherVariants = variantsByItemId.ContainsKey(i.Id)
                            ? variantsByItemId[i.Id]
                                .OrderBy(v => v.SortOrder)
                                .ThenBy(v => v.Name)
                                .Select(v => {
                                    var vPurchaseRate = Math.Round(i.PurchaseRate * v.Multiplier, 2);
                                    var vSalesRate = v.Price.HasValue ? v.Price.Value : Math.Round(i.SalesRate * v.Multiplier, 2);
                                    var vGstRates = CalculateGstInRates(vPurchaseRate, vSalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                                    return new CategoryItemVariantDto
                                    {
                                        Id = v.Id,
                                        Name = v.Name,
                                        Multiplier = v.Multiplier,
                                        Price = vSalesRate,
                                        MRP = Math.Round(i.MRP * v.Multiplier, 2),
                                        SaleRate = vSalesRate,
                                        PurchaseRate = vPurchaseRate,
                                        Tax = i.Tax,
                                        GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                        GstInSalesRate = vGstRates.gstInSalesRate,
                                        Stock = i.Stock,
                                        Barcode = v.Barcode,
                                        SerialNumberAvailable = i.SerialNumberAvailable
                                    };
                                }).ToList()
                            : new List<CategoryItemVariantDto>();
                        
                        itemVariants = new List<CategoryItemVariantDto> { baseVariant };
                        itemVariants.AddRange(otherVariants);
                    }
                    else if (variantsByItemId.ContainsKey(i.Id))
                    {
                        // For Feature variants or other types with explicit variants
                        itemVariants = variantsByItemId[i.Id]
                            .OrderBy(v => v.SortOrder)
                            .ThenBy(v => v.Name)
                            .Select(v => {
                                var vSaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.SaleRate ?? i.SalesRate) : (v.Price ?? i.SalesRate * v.Multiplier);
                                var vPurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : i.PurchaseRate * v.Multiplier;
                                var vTax = i.VariantType == Domain.Enums.VariantType.Feature ? (v.Tax > 0 ? v.Tax ?? i.Tax : i.Tax) : i.Tax;
                                var vGstRates = CalculateGstInRates(vPurchaseRate, vSaleRate, vTax, i.SalesInclusive, i.PurchaseInclusive);
                                return new CategoryItemVariantDto
                                {
                                    Id = v.Id,
                                    Name = v.Name,
                                    Multiplier = v.Multiplier,
                                    Price = i.VariantType == Domain.Enums.VariantType.Feature 
                                        ? (v.SaleRate ?? v.Price ?? i.SalesRate) 
                                        : (v.Price ?? i.SalesRate * v.Multiplier),
                                    MRP = i.VariantType == Domain.Enums.VariantType.Feature ? (v.MRP ?? i.MRP) : null,
                                    SaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.SaleRate ?? i.SalesRate) : null,
                                    PurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : null,
                                    Tax = i.VariantType == Domain.Enums.VariantType.Feature ? (v.Tax > 0 ? v.Tax : i.Tax) : null,
                                    GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                    GstInSalesRate = vGstRates.gstInSalesRate,
                                    Stock = i.VariantType == Domain.Enums.VariantType.Feature ? v.Stock : i.Stock,
                                    Barcode = v.Barcode,
                                    SerialNumberAvailable = i.SerialNumberAvailable,
                                    SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson)
                                };
                            }).ToList();
                    }

                    return new CategoryItemDto
                    {
                        Id = i.Id,
                        ItemCode = i.ItemCode,
                        Barcode = i.Barcode,
                        ItemName = i.ItemName,
                        RegionalName = i.RegionalName,
                        ItemClass = i.ItemClass,
                        Stock = i.Stock,
                        SalesRate = i.SalesRate,
                        PurchaseRate = i.PurchaseRate,
                        MRP = i.MRP,
                        Tax = i.Tax,
                        ImageUrl = i.ImageUrl,
                        BranchId = i.BranchId,
                        GstType = i.GSTType ?? "Exclusive",
                        GstInPurchaseRate = gstRates.gstInPurchaseRate,
                        GstInSalesRate = gstRates.gstInSalesRate,
                        SalesInclusive = i.SalesInclusive,
                        PurchaseInclusive = i.PurchaseInclusive,
                        CostValue = gstRates.costValue,
                        SaleValue = gstRates.saleValue,
                        SwitchToRegionalLanguage = switchToRegional,
                        NegativeStockEntry = negativeStock,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        // Variant fields
                        VariantType = i.VariantType,
                        BaseUnit = i.BaseUnit,
                        Unit = i.Unit,
                        HasVariants = i.HasVariants,
                        SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                        Variants = itemVariants
                    };
                }).ToList()
            }).ToList();

            _cache.Set(cacheKey, (IEnumerable<CategoryDto>)result, CacheDuration);
            return result;
        }

        public async Task<IEnumerable<CategorySummaryDto>> GetCategorySummariesAsync(int? branchId = null, string? type = null)
        {
            var effectiveBranchId = branchId ?? _tenantService.GetCurrentBranchId();
            var cacheKey = $"CategorySummaries_{_tenantService.GetCurrentStoreId()}_{effectiveBranchId}_{type ?? "all"}";
            if (_cache.TryGetValue(cacheKey, out IEnumerable<CategorySummaryDto>? cached) && cached != null)
                return cached;

            var storeId = _tenantService.GetCurrentStoreId();

            // Build item query with type-based filtering
            var itemQuery = _context.Items
                .Where(i => i.StoreId == storeId && i.IsActive);

            if (effectiveBranchId.HasValue)
                itemQuery = itemQuery.Where(i => i.BranchId == effectiveBranchId.Value);

            if (string.Equals(type, "rental", StringComparison.OrdinalIgnoreCase))
            {
                // Only items with AlsoRental = true
                itemQuery = itemQuery.Where(i => i.AlsoRental);
            }
            else if (string.Equals(type, "laundry", StringComparison.OrdinalIgnoreCase))
            {
                // Only items with AlsoLaundry = true
                itemQuery = itemQuery.Where(i => i.AlsoLaundry);
            }
            else if (string.Equals(type, "sale", StringComparison.OrdinalIgnoreCase))
            {
                // Check RentalItemShowSale setting for the branch
                var rentalItemShowSale = false;
                if (effectiveBranchId.HasValue)
                {
                    var settings = await _context.GeneralSettings
                        .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == effectiveBranchId.Value);
                    rentalItemShowSale = settings?.RentalItemShowSale ?? false;
                }

                if (!rentalItemShowSale)
                {
                    // Only items with AlsoRental = false (exclude rental-only items)
                    itemQuery = itemQuery.Where(i => !i.AlsoRental);
                }
                // If rentalItemShowSale is true, show all items (no filter)
            }
            // type=purchase or null => show all (no filter)

            var itemCounts = await itemQuery
                .GroupBy(i => i.CategoryId)
                .Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count);

            var allCategories = await _context.Categories
                .FilterByTenant(_tenantService)
                .ToListAsync();

            var categories = allCategories
                .Select(c => new CategorySummaryDto
                {
                    Id = c.Id,
                    CategoryCode = c.CategoryCode,
                    CategoryName = c.CategoryName,
                    ItemCount = itemCounts.GetValueOrDefault(c.Id, 0)
                }).ToList();

            // Prepend "All" category with total item count
            var allCategory = new CategorySummaryDto
            {
                Id = 0,
                CategoryCode = "ALL",
                CategoryName = "All",
                ItemCount = categories.Sum(c => c.ItemCount)
            };

            var result = new List<CategorySummaryDto> { allCategory };
            result.AddRange(categories);

            _cache.Set(cacheKey, (IEnumerable<CategorySummaryDto>)result, CacheDuration);
            _summaryCacheKeys.TryAdd(cacheKey, 0);
            return result;
        }

        public async Task<PaginatedResult<CategoryItemDto>> GetItemsByCategoryAsync(int categoryId, int page, int pageSize, string? search = null, int? branchId = null, string? type = null, string? priceListName = null)
        {
            var (items, totalCount) = await _repository.GetItemsByCategoryAsync(categoryId, page, pageSize, search, branchId, type);

            // Get GeneralSettings for all branches
            var storeId = _tenantService.GetCurrentStoreId();
            var allSettings = await _context.GeneralSettings.Where(s => s.StoreId == storeId).ToListAsync();
            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);

            // Load price list if specified and not "Default"
            PriceList? priceList = null;
            LaundryPriceList? laundryPriceList = null;
            if (!string.IsNullOrEmpty(priceListName) && !priceListName.Equals("Default", StringComparison.OrdinalIgnoreCase))
            {
                var effectiveBranchId = branchId ?? _tenantService.GetCurrentBranchId();
                if (string.Equals(type, "laundry", StringComparison.OrdinalIgnoreCase))
                {
                    laundryPriceList = await _context.LaundryPriceLists
                        .FirstOrDefaultAsync(p => p.BranchId == effectiveBranchId
                            && p.StoreId == storeId
                            && p.PriceListName == priceListName);
                }
                else
                {
                    priceList = await _context.PriceLists
                        .FirstOrDefaultAsync(p => p.BranchId == effectiveBranchId
                            && p.StoreId == storeId
                            && p.PriceListName == priceListName);
                }
            }

            // Get variants for the page of items
            var itemIds = items.Select(i => i.Id).ToList();
            var variants = await _context.ItemVariants
                .Where(v => itemIds.Contains(v.ItemId) && v.IsActive)
                .ToListAsync();
            var variantsByItemId = variants.GroupBy(v => v.ItemId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var fallbackBranchId = branchId ?? _tenantService.GetCurrentBranchId();
            var mappedItems = items.Select(i =>
            {
                var gstRates = CalculateGstInRates(i.PurchaseRate, i.SalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                var effectiveBranchId = i.BranchId ?? fallbackBranchId;
                var hasSettings = effectiveBranchId.HasValue && settingsDict.ContainsKey(effectiveBranchId.Value);
                var switchToRegional = hasSettings
                    ? settingsDict[effectiveBranchId!.Value].SwitchToRegionalLanguage
                    : false;
                var negativeStock = hasSettings
                    ? settingsDict[effectiveBranchId!.Value].NegativeStockEntry
                    : true;

                // Get variants for this item (same logic as GetAllAsync)
                List<CategoryItemVariantDto>? itemVariants = null;

                if (i.HasVariants && i.VariantType == Domain.Enums.VariantType.Qty)
                {
                    var baseUnitName = i.BaseUnit ?? i.Unit ?? "Base";
                    var baseGstRates2 = CalculateGstInRates(i.PurchaseRate, i.SalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                    var baseVariant = new CategoryItemVariantDto
                    {
                        Id = 0,
                        Name = $"1{baseUnitName}",
                        Multiplier = 1,
                        Price = i.SalesRate,
                        MRP = i.MRP,
                        SaleRate = i.SalesRate,
                        PurchaseRate = i.PurchaseRate,
                        Tax = i.Tax,
                        GstInPurchaseRate = baseGstRates2.gstInPurchaseRate,
                        GstInSalesRate = baseGstRates2.gstInSalesRate,
                        Stock = i.Stock,
                        Barcode = i.Barcode,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        RentalRate = i.RentalRate,
                        GstInRentalRate = CalculateGstInRentalRate(i.RentalRate, i.Tax, i.SalesInclusive),
                        LaundryRate = i.LaundryRate,
                        GstInLaundryRate = CalculateGstInLaundryRate(i.LaundryRate, i.Tax, i.SalesInclusive)
                    };

                    var otherVariants = variantsByItemId.ContainsKey(i.Id)
                        ? variantsByItemId[i.Id]
                            .OrderBy(v => v.SortOrder)
                            .ThenBy(v => v.Name)
                            .Select(v => {
                                var vPurchaseRate = Math.Round(i.PurchaseRate * v.Multiplier, 2);
                                var vSalesRate = v.Price.HasValue ? v.Price.Value : Math.Round(i.SalesRate * v.Multiplier, 2);
                                var vGstRates = CalculateGstInRates(vPurchaseRate, vSalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                                return new CategoryItemVariantDto
                                {
                                    Id = v.Id,
                                    Name = v.Name,
                                    Multiplier = v.Multiplier,
                                    Price = vSalesRate,
                                    MRP = Math.Round(i.MRP * v.Multiplier, 2),
                                    SaleRate = vSalesRate,
                                    PurchaseRate = vPurchaseRate,
                                    Tax = i.Tax,
                                    GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                    GstInSalesRate = vGstRates.gstInSalesRate,
                                    Stock = i.Stock,
                                    Barcode = v.Barcode,
                                    SerialNumberAvailable = i.SerialNumberAvailable,
                                    RentalRate = v.RentalRate,
                                    GstInRentalRate = CalculateGstInRentalRate(v.RentalRate, i.Tax, i.SalesInclusive),
                                    LaundryRate = v.LaundryRate,
                                    GstInLaundryRate = CalculateGstInLaundryRate(v.LaundryRate, i.Tax, i.SalesInclusive)
                                };
                            }).ToList()
                        : new List<CategoryItemVariantDto>();

                    itemVariants = new List<CategoryItemVariantDto> { baseVariant };
                    itemVariants.AddRange(otherVariants);
                }
                else if (variantsByItemId.ContainsKey(i.Id))
                {
                    itemVariants = variantsByItemId[i.Id]
                        .OrderBy(v => v.SortOrder)
                        .ThenBy(v => v.Name)
                        .Select(v => {
                            var vSaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.SaleRate ?? i.SalesRate) : (v.Price ?? i.SalesRate * v.Multiplier);
                            var vPurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : i.PurchaseRate * v.Multiplier;
                            var vTax = i.VariantType == Domain.Enums.VariantType.Feature ? (v.Tax > 0 ? v.Tax ?? i.Tax : i.Tax) : i.Tax;
                            var vGstRates = CalculateGstInRates(vPurchaseRate, vSaleRate, vTax, i.SalesInclusive, i.PurchaseInclusive);
                            return new CategoryItemVariantDto
                            {
                                Id = v.Id,
                                Name = v.Name,
                                Multiplier = v.Multiplier,
                                Price = i.VariantType == Domain.Enums.VariantType.Feature
                                    ? (v.SaleRate ?? v.Price ?? i.SalesRate)
                                    : (v.Price ?? i.SalesRate * v.Multiplier),
                                MRP = i.VariantType == Domain.Enums.VariantType.Feature ? (v.MRP ?? i.MRP) : null,
                                SaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.SaleRate ?? i.SalesRate) : null,
                                PurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : null,
                                Tax = i.VariantType == Domain.Enums.VariantType.Feature ? (v.Tax > 0 ? v.Tax : i.Tax) : null,
                                GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                GstInSalesRate = vGstRates.gstInSalesRate,
                                Stock = i.VariantType == Domain.Enums.VariantType.Feature ? v.Stock : i.Stock,
                                Barcode = v.Barcode,
                                SerialNumberAvailable = i.SerialNumberAvailable,
                                SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                                RentalRate = v.RentalRate,
                                GstInRentalRate = CalculateGstInRentalRate(v.RentalRate, i.Tax, i.SalesInclusive),
                                    LaundryRate = v.LaundryRate,
                                    GstInLaundryRate = CalculateGstInLaundryRate(v.LaundryRate, i.Tax, i.SalesInclusive)
                            };
                        }).ToList();
                }

                return new CategoryItemDto
                {
                    Id = i.Id,
                    ItemCode = i.ItemCode,
                    Barcode = i.Barcode,
                    ItemName = i.ItemName,
                    CategoryId = i.CategoryId,
                    CategoryName = i.Category?.CategoryName,
                    RegionalName = i.RegionalName,
                    ItemClass = i.ItemClass,
                    Stock = i.Stock,
                    SalesRate = i.SalesRate,
                    PurchaseRate = i.PurchaseRate,
                    MRP = i.MRP,
                    Tax = i.Tax,
                    ImageUrl = i.ImageUrl,
                    BranchId = i.BranchId,
                    GstType = i.GSTType ?? "Exclusive",
                    GstInPurchaseRate = gstRates.gstInPurchaseRate,
                    GstInSalesRate = gstRates.gstInSalesRate,
                    SalesInclusive = i.SalesInclusive,
                    PurchaseInclusive = i.PurchaseInclusive,
                    CostValue = gstRates.costValue,
                    SaleValue = gstRates.saleValue,
                    SwitchToRegionalLanguage = switchToRegional,
                    NegativeStockEntry = negativeStock,
                    IsActive = i.IsActive,
                    SerialNumberAvailable = i.SerialNumberAvailable,
                    VariantType = i.VariantType,
                    BaseUnit = i.BaseUnit,
                    Unit = i.Unit,
                    HasVariants = i.HasVariants,
                    SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                    Variants = itemVariants,
                    AlsoRental = i.AlsoRental,
                    AlsoLaundry = i.AlsoLaundry,
                    RentalRate = i.RentalRate,
                    GstInRentalRate = CalculateGstInRentalRate(i.RentalRate, i.Tax, i.SalesInclusive),
                        LaundryRate = i.LaundryRate,
                        GstInLaundryRate = CalculateGstInLaundryRate(i.LaundryRate, i.Tax, i.SalesInclusive)
                };
            }).ToList();

            // Apply price list adjustments if a non-Default price list is selected
            if (priceList != null)
            {
                // Load per-item overrides for this price list
                var priceListItemOverrides = await _context.PriceListItems
                    .Where(p => p.PriceListId == priceList.Id)
                    .Where(p => (p.ItemId.HasValue && itemIds.Contains(p.ItemId.Value))
                             || (p.VariantId.HasValue))
                    .ToListAsync();

                var itemOverrides = priceListItemOverrides
                    .Where(p => p.ItemId.HasValue && p.VariantId == null)
                    .ToDictionary(p => p.ItemId!.Value, p => p.SaleRate);

                var variantOverrides = priceListItemOverrides
                    .Where(p => p.VariantId.HasValue)
                    .ToDictionary(p => p.VariantId!.Value, p => p.SaleRate);

                foreach (var item in mappedItems)
                {
                    // Check for per-item override first, otherwise apply formula
                    if (itemOverrides.TryGetValue(item.Id, out var overrideRate))
                    {
                        item.SalesRate = overrideRate;
                        var gstRatesOverride = CalculateGstInRates(item.PurchaseRate, overrideRate, item.Tax, item.SalesInclusive, item.PurchaseInclusive);
                        item.GstInSalesRate = gstRatesOverride.gstInSalesRate;
                        item.SaleValue = gstRatesOverride.saleValue;
                    }
                    else
                    {
                        ApplyPriceListAdjustment(item, priceList);
                    }

                    // Apply variant overrides
                    if (item.Variants != null)
                    {
                        foreach (var v in item.Variants)
                        {
                            if (variantOverrides.TryGetValue(v.Id, out var vOverrideRate))
                            {
                                v.Price = vOverrideRate;
                                v.SaleRate = vOverrideRate;
                                var vTax = v.Tax ?? item.Tax;
                                var vGstRates = CalculateGstInRates(v.PurchaseRate ?? item.PurchaseRate, vOverrideRate, vTax, item.SalesInclusive, item.PurchaseInclusive);
                                v.GstInSalesRate = vGstRates.gstInSalesRate;
                            }
                        }
                    }
                }
            }

            // Apply laundry price list adjustments to LaundryRate
            if (laundryPriceList != null)
            {
                // Load per-item overrides for this laundry price list
                var laundryItemOverrides = await _context.LaundryPriceListItems
                    .Where(p => p.LaundryPriceListId == laundryPriceList.Id)
                    .Where(p => (p.ItemId.HasValue && itemIds.Contains(p.ItemId.Value))
                             || p.VariantId.HasValue)
                    .ToListAsync();

                var laundryItemOverrideDict = laundryItemOverrides
                    .Where(p => p.ItemId.HasValue && p.VariantId == null)
                    .ToDictionary(p => p.ItemId!.Value, p => p.LaundryRate);

                var laundryVariantOverrideDict = laundryItemOverrides
                    .Where(p => p.VariantId.HasValue)
                    .ToDictionary(p => p.VariantId!.Value, p => p.LaundryRate);

                foreach (var item in mappedItems)
                {
                    if (laundryItemOverrideDict.TryGetValue(item.Id, out var overrideRate))
                    {
                        item.LaundryRate = overrideRate;
                        item.GstInLaundryRate = CalculateGstInLaundryRate(overrideRate, item.Tax, item.SalesInclusive);
                    }
                    else
                    {
                        ApplyLaundryPriceListAdjustment(item, laundryPriceList);
                    }

                    if (item.Variants != null)
                    {
                        foreach (var v in item.Variants)
                        {
                            if (laundryVariantOverrideDict.TryGetValue(v.Id, out var vOverride))
                            {
                                v.LaundryRate = vOverride;
                                v.GstInLaundryRate = CalculateGstInLaundryRate(vOverride, item.Tax, item.SalesInclusive);
                            }
                        }
                    }
                }
            }

            return new PaginatedResult<CategoryItemDto>
            {
                Data = mappedItems,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<PaginatedResult<CategoryItemDto>> SearchItemsAsync(string search, int page, int pageSize, int? branchId = null, string? type = null, string? priceListName = null)
        {
            var (items, totalCount) = await _repository.SearchItemsAsync(search, page, pageSize, branchId);

            // Get GeneralSettings for all branches
            var storeId = _tenantService.GetCurrentStoreId();
            var allSettings = await _context.GeneralSettings.Where(s => s.StoreId == storeId).ToListAsync();
            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);

            // Load price list if specified and not "Default"
            PriceList? priceList = null;
            LaundryPriceList? laundryPriceList = null;
            if (!string.IsNullOrEmpty(priceListName) && !priceListName.Equals("Default", StringComparison.OrdinalIgnoreCase))
            {
                var effectiveBranchId = branchId ?? _tenantService.GetCurrentBranchId();
                if (string.Equals(type, "laundry", StringComparison.OrdinalIgnoreCase))
                {
                    laundryPriceList = await _context.LaundryPriceLists
                        .FirstOrDefaultAsync(p => p.BranchId == effectiveBranchId
                            && p.StoreId == storeId
                            && p.PriceListName == priceListName);
                }
                else
                {
                    priceList = await _context.PriceLists
                        .FirstOrDefaultAsync(p => p.BranchId == effectiveBranchId
                            && p.StoreId == storeId
                            && p.PriceListName == priceListName);
                }
            }

            // Get variants for the page of items
            var itemIds = items.Select(i => i.Id).ToList();
            var variants = await _context.ItemVariants
                .Where(v => itemIds.Contains(v.ItemId) && v.IsActive)
                .ToListAsync();
            var variantsByItemId = variants.GroupBy(v => v.ItemId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var fallbackBranchId = branchId ?? _tenantService.GetCurrentBranchId();
            var mappedItems = items.Select(i =>
            {
                var gstRates = CalculateGstInRates(i.PurchaseRate, i.SalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                var effectiveBranchId = i.BranchId ?? fallbackBranchId;
                var hasSettings = effectiveBranchId.HasValue && settingsDict.ContainsKey(effectiveBranchId.Value);
                var switchToRegional = hasSettings
                    ? settingsDict[effectiveBranchId!.Value].SwitchToRegionalLanguage
                    : false;
                var negativeStock = hasSettings
                    ? settingsDict[effectiveBranchId!.Value].NegativeStockEntry
                    : true;

                List<CategoryItemVariantDto>? itemVariants = null;

                if (i.HasVariants && i.VariantType == Domain.Enums.VariantType.Qty)
                {
                    var baseUnitName = i.BaseUnit ?? i.Unit ?? "Base";
                    var baseGstRates3 = CalculateGstInRates(i.PurchaseRate, i.SalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                    var baseVariant = new CategoryItemVariantDto
                    {
                        Id = 0,
                        Name = $"1{baseUnitName}",
                        Multiplier = 1,
                        Price = i.SalesRate,
                        MRP = i.MRP,
                        SaleRate = i.SalesRate,
                        PurchaseRate = i.PurchaseRate,
                        Tax = i.Tax,
                        GstInPurchaseRate = baseGstRates3.gstInPurchaseRate,
                        GstInSalesRate = baseGstRates3.gstInSalesRate,
                        Stock = i.Stock,
                        Barcode = i.Barcode,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        RentalRate = i.RentalRate,
                        GstInRentalRate = CalculateGstInRentalRate(i.RentalRate, i.Tax, i.SalesInclusive),
                        LaundryRate = i.LaundryRate,
                        GstInLaundryRate = CalculateGstInLaundryRate(i.LaundryRate, i.Tax, i.SalesInclusive)
                    };

                    var otherVariants = variantsByItemId.ContainsKey(i.Id)
                        ? variantsByItemId[i.Id]
                            .OrderBy(v => v.SortOrder)
                            .ThenBy(v => v.Name)
                            .Select(v => {
                                var vPurchaseRate = Math.Round(i.PurchaseRate * v.Multiplier, 2);
                                var vSalesRate = v.Price.HasValue ? v.Price.Value : Math.Round(i.SalesRate * v.Multiplier, 2);
                                var vGstRates = CalculateGstInRates(vPurchaseRate, vSalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                                return new CategoryItemVariantDto
                                {
                                    Id = v.Id,
                                    Name = v.Name,
                                    Multiplier = v.Multiplier,
                                    Price = vSalesRate,
                                    MRP = Math.Round(i.MRP * v.Multiplier, 2),
                                    SaleRate = vSalesRate,
                                    PurchaseRate = vPurchaseRate,
                                    Tax = i.Tax,
                                    GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                    GstInSalesRate = vGstRates.gstInSalesRate,
                                    Stock = i.Stock,
                                    Barcode = v.Barcode,
                                    SerialNumberAvailable = i.SerialNumberAvailable,
                                    RentalRate = v.RentalRate,
                                    GstInRentalRate = CalculateGstInRentalRate(v.RentalRate, i.Tax, i.SalesInclusive),
                                    LaundryRate = v.LaundryRate,
                                    GstInLaundryRate = CalculateGstInLaundryRate(v.LaundryRate, i.Tax, i.SalesInclusive)
                                };
                            }).ToList()
                        : new List<CategoryItemVariantDto>();

                    itemVariants = new List<CategoryItemVariantDto> { baseVariant };
                    itemVariants.AddRange(otherVariants);
                }
                else if (variantsByItemId.ContainsKey(i.Id))
                {
                    itemVariants = variantsByItemId[i.Id]
                        .OrderBy(v => v.SortOrder)
                        .ThenBy(v => v.Name)
                        .Select(v => {
                            var vSaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.SaleRate ?? i.SalesRate) : (v.Price ?? i.SalesRate * v.Multiplier);
                            var vPurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : i.PurchaseRate * v.Multiplier;
                            var vTax = i.VariantType == Domain.Enums.VariantType.Feature ? (v.Tax > 0 ? v.Tax ?? i.Tax : i.Tax) : i.Tax;
                            var vGstRates = CalculateGstInRates(vPurchaseRate, vSaleRate, vTax, i.SalesInclusive, i.PurchaseInclusive);
                            return new CategoryItemVariantDto
                            {
                                Id = v.Id,
                                Name = v.Name,
                                Multiplier = v.Multiplier,
                                Price = i.VariantType == Domain.Enums.VariantType.Feature
                                    ? (v.SaleRate ?? v.Price ?? i.SalesRate)
                                    : (v.Price ?? i.SalesRate * v.Multiplier),
                                MRP = i.VariantType == Domain.Enums.VariantType.Feature ? (v.MRP ?? i.MRP) : null,
                                SaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.SaleRate ?? i.SalesRate) : null,
                                PurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : null,
                                Tax = i.VariantType == Domain.Enums.VariantType.Feature ? (v.Tax > 0 ? v.Tax : i.Tax) : null,
                                GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                GstInSalesRate = vGstRates.gstInSalesRate,
                                Stock = i.VariantType == Domain.Enums.VariantType.Feature ? v.Stock : i.Stock,
                                Barcode = v.Barcode,
                                SerialNumberAvailable = i.SerialNumberAvailable,
                                SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                                RentalRate = v.RentalRate,
                                GstInRentalRate = CalculateGstInRentalRate(v.RentalRate, i.Tax, i.SalesInclusive),
                                    LaundryRate = v.LaundryRate,
                                    GstInLaundryRate = CalculateGstInLaundryRate(v.LaundryRate, i.Tax, i.SalesInclusive)
                            };
                        }).ToList();
                }

                return new CategoryItemDto
                {
                    Id = i.Id,
                    ItemCode = i.ItemCode,
                    Barcode = i.Barcode,
                    ItemName = i.ItemName,
                    CategoryId = i.CategoryId,
                    CategoryName = i.Category?.CategoryName,
                    RegionalName = i.RegionalName,
                    ItemClass = i.ItemClass,
                    Stock = i.Stock,
                    SalesRate = i.SalesRate,
                    PurchaseRate = i.PurchaseRate,
                    MRP = i.MRP,
                    Tax = i.Tax,
                    ImageUrl = i.ImageUrl,
                    BranchId = i.BranchId,
                    GstType = i.GSTType ?? "Exclusive",
                    GstInPurchaseRate = gstRates.gstInPurchaseRate,
                    GstInSalesRate = gstRates.gstInSalesRate,
                    SalesInclusive = i.SalesInclusive,
                    PurchaseInclusive = i.PurchaseInclusive,
                    CostValue = gstRates.costValue,
                    SaleValue = gstRates.saleValue,
                    SwitchToRegionalLanguage = switchToRegional,
                    NegativeStockEntry = negativeStock,
                    IsActive = i.IsActive,
                    SerialNumberAvailable = i.SerialNumberAvailable,
                    VariantType = i.VariantType,
                    BaseUnit = i.BaseUnit,
                    Unit = i.Unit,
                    HasVariants = i.HasVariants,
                    SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                    Variants = itemVariants,
                    AlsoRental = i.AlsoRental,
                    AlsoLaundry = i.AlsoLaundry,
                    RentalRate = i.RentalRate,
                    GstInRentalRate = CalculateGstInRentalRate(i.RentalRate, i.Tax, i.SalesInclusive),
                        LaundryRate = i.LaundryRate,
                        GstInLaundryRate = CalculateGstInLaundryRate(i.LaundryRate, i.Tax, i.SalesInclusive)
                };
            }).ToList();

            // Apply price list adjustments if a non-Default price list is selected
            if (priceList != null)
            {
                var priceListItemOverrides = await _context.PriceListItems
                    .Where(p => p.PriceListId == priceList.Id)
                    .Where(p => (p.ItemId.HasValue && itemIds.Contains(p.ItemId.Value))
                             || (p.VariantId.HasValue))
                    .ToListAsync();

                var itemOverrides = priceListItemOverrides
                    .Where(p => p.ItemId.HasValue && p.VariantId == null)
                    .ToDictionary(p => p.ItemId!.Value, p => p.SaleRate);

                var variantOverrides = priceListItemOverrides
                    .Where(p => p.VariantId.HasValue)
                    .ToDictionary(p => p.VariantId!.Value, p => p.SaleRate);

                foreach (var item in mappedItems)
                {
                    if (itemOverrides.TryGetValue(item.Id, out var overrideRate))
                    {
                        item.SalesRate = overrideRate;
                        var gstRatesOverride = CalculateGstInRates(item.PurchaseRate, overrideRate, item.Tax, item.SalesInclusive, item.PurchaseInclusive);
                        item.GstInSalesRate = gstRatesOverride.gstInSalesRate;
                        item.SaleValue = gstRatesOverride.saleValue;
                    }
                    else
                    {
                        ApplyPriceListAdjustment(item, priceList);
                    }

                    if (item.Variants != null)
                    {
                        foreach (var v in item.Variants)
                        {
                            if (variantOverrides.TryGetValue(v.Id, out var vOverrideRate))
                            {
                                v.Price = vOverrideRate;
                                v.SaleRate = vOverrideRate;
                                var vTax = v.Tax ?? item.Tax;
                                var vGstRates = CalculateGstInRates(v.PurchaseRate ?? item.PurchaseRate, vOverrideRate, vTax, item.SalesInclusive, item.PurchaseInclusive);
                                v.GstInSalesRate = vGstRates.gstInSalesRate;
                            }
                        }
                    }
                }
            }

            if (laundryPriceList != null)
            {
                var laundryItemOverrides = await _context.LaundryPriceListItems
                    .Where(p => p.LaundryPriceListId == laundryPriceList.Id)
                    .Where(p => (p.ItemId.HasValue && itemIds.Contains(p.ItemId.Value))
                             || p.VariantId.HasValue)
                    .ToListAsync();

                var laundryItemOverrideDict = laundryItemOverrides
                    .Where(p => p.ItemId.HasValue && p.VariantId == null)
                    .ToDictionary(p => p.ItemId!.Value, p => p.LaundryRate);

                var laundryVariantOverrideDict = laundryItemOverrides
                    .Where(p => p.VariantId.HasValue)
                    .ToDictionary(p => p.VariantId!.Value, p => p.LaundryRate);

                foreach (var item in mappedItems)
                {
                    if (laundryItemOverrideDict.TryGetValue(item.Id, out var overrideRate))
                    {
                        item.LaundryRate = overrideRate;
                        item.GstInLaundryRate = CalculateGstInLaundryRate(overrideRate, item.Tax, item.SalesInclusive);
                    }
                    else
                    {
                        ApplyLaundryPriceListAdjustment(item, laundryPriceList);
                    }

                    if (item.Variants != null)
                    {
                        foreach (var v in item.Variants)
                        {
                            if (laundryVariantOverrideDict.TryGetValue(v.Id, out var vOverride))
                            {
                                v.LaundryRate = vOverride;
                                v.GstInLaundryRate = CalculateGstInLaundryRate(vOverride, item.Tax, item.SalesInclusive);
                            }
                        }
                    }
                }
            }

            return new PaginatedResult<CategoryItemDto>
            {
                Data = mappedItems,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<PaginatedResult<CategoryItemDto>> GetAllItemsAsync(int page, int pageSize, int? branchId = null)
        {
            var (items, totalCount) = await _repository.GetAllItemsAsync(page, pageSize, branchId);

            // Get GeneralSettings for all branches
            var storeId = _tenantService.GetCurrentStoreId();
            var allSettings = await _context.GeneralSettings.Where(s => s.StoreId == storeId).ToListAsync();
            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);

            // Get variants for the page of items
            var itemIds = items.Select(i => i.Id).ToList();
            var variants = await _context.ItemVariants
                .Where(v => itemIds.Contains(v.ItemId) && v.IsActive)
                .ToListAsync();
            var variantsByItemId = variants.GroupBy(v => v.ItemId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var fallbackBranchId = branchId ?? _tenantService.GetCurrentBranchId();
            var mappedItems = items.Select(i =>
            {
                var gstRates = CalculateGstInRates(i.PurchaseRate, i.SalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                var effectiveBranchId = i.BranchId ?? fallbackBranchId;
                var hasSettings = effectiveBranchId.HasValue && settingsDict.ContainsKey(effectiveBranchId.Value);
                var switchToRegional = hasSettings
                    ? settingsDict[effectiveBranchId!.Value].SwitchToRegionalLanguage
                    : false;
                var negativeStock = hasSettings
                    ? settingsDict[effectiveBranchId!.Value].NegativeStockEntry
                    : true;

                List<CategoryItemVariantDto>? itemVariants = null;

                if (i.HasVariants && i.VariantType == Domain.Enums.VariantType.Qty)
                {
                    var baseUnitName = i.BaseUnit ?? i.Unit ?? "Base";
                    var baseGstRates5 = CalculateGstInRates(i.PurchaseRate, i.SalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                    var baseVariant = new CategoryItemVariantDto
                    {
                        Id = 0,
                        Name = $"1{baseUnitName}",
                        Multiplier = 1,
                        Price = i.SalesRate,
                        MRP = i.MRP,
                        SaleRate = i.SalesRate,
                        PurchaseRate = i.PurchaseRate,
                        Tax = i.Tax,
                        GstInPurchaseRate = baseGstRates5.gstInPurchaseRate,
                        GstInSalesRate = baseGstRates5.gstInSalesRate,
                        Stock = i.Stock,
                        Barcode = i.Barcode,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        RentalRate = i.RentalRate,
                        GstInRentalRate = CalculateGstInRentalRate(i.RentalRate, i.Tax, i.SalesInclusive),
                        LaundryRate = i.LaundryRate,
                        GstInLaundryRate = CalculateGstInLaundryRate(i.LaundryRate, i.Tax, i.SalesInclusive)
                    };

                    var otherVariants = variantsByItemId.ContainsKey(i.Id)
                        ? variantsByItemId[i.Id]
                            .OrderBy(v => v.SortOrder)
                            .ThenBy(v => v.Name)
                            .Select(v => {
                                var vPurchaseRate = Math.Round(i.PurchaseRate * v.Multiplier, 2);
                                var vSalesRate = v.Price.HasValue ? v.Price.Value : Math.Round(i.SalesRate * v.Multiplier, 2);
                                var vGstRates = CalculateGstInRates(vPurchaseRate, vSalesRate, i.Tax, i.SalesInclusive, i.PurchaseInclusive);
                                return new CategoryItemVariantDto
                                {
                                    Id = v.Id,
                                    Name = v.Name,
                                    Multiplier = v.Multiplier,
                                    Price = vSalesRate,
                                    MRP = Math.Round(i.MRP * v.Multiplier, 2),
                                    SaleRate = vSalesRate,
                                    PurchaseRate = vPurchaseRate,
                                    Tax = i.Tax,
                                    GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                    GstInSalesRate = vGstRates.gstInSalesRate,
                                    Stock = i.Stock,
                                    Barcode = v.Barcode,
                                    SerialNumberAvailable = i.SerialNumberAvailable,
                                    RentalRate = v.RentalRate,
                                    GstInRentalRate = CalculateGstInRentalRate(v.RentalRate, i.Tax, i.SalesInclusive),
                                    LaundryRate = v.LaundryRate,
                                    GstInLaundryRate = CalculateGstInLaundryRate(v.LaundryRate, i.Tax, i.SalesInclusive)
                                };
                            }).ToList()
                        : new List<CategoryItemVariantDto>();

                    itemVariants = new List<CategoryItemVariantDto> { baseVariant };
                    itemVariants.AddRange(otherVariants);
                }
                else if (variantsByItemId.ContainsKey(i.Id))
                {
                    itemVariants = variantsByItemId[i.Id]
                        .OrderBy(v => v.SortOrder)
                        .ThenBy(v => v.Name)
                        .Select(v => {
                            var vSaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.SaleRate ?? i.SalesRate) : (v.Price ?? i.SalesRate * v.Multiplier);
                            var vPurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : i.PurchaseRate * v.Multiplier;
                            var vTax = i.VariantType == Domain.Enums.VariantType.Feature ? (v.Tax > 0 ? v.Tax ?? i.Tax : i.Tax) : i.Tax;
                            var vGstRates = CalculateGstInRates(vPurchaseRate, vSaleRate, vTax, i.SalesInclusive, i.PurchaseInclusive);
                            return new CategoryItemVariantDto
                            {
                                Id = v.Id,
                                Name = v.Name,
                                Multiplier = v.Multiplier,
                                Price = i.VariantType == Domain.Enums.VariantType.Feature
                                    ? (v.SaleRate ?? v.Price ?? i.SalesRate)
                                    : (v.Price ?? i.SalesRate * v.Multiplier),
                                MRP = i.VariantType == Domain.Enums.VariantType.Feature ? (v.MRP ?? i.MRP) : null,
                                SaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.SaleRate ?? i.SalesRate) : null,
                                PurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : null,
                                Tax = i.VariantType == Domain.Enums.VariantType.Feature ? (v.Tax > 0 ? v.Tax : i.Tax) : null,
                                GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                GstInSalesRate = vGstRates.gstInSalesRate,
                                Stock = i.VariantType == Domain.Enums.VariantType.Feature ? v.Stock : i.Stock,
                                Barcode = v.Barcode,
                                SerialNumberAvailable = i.SerialNumberAvailable,
                                SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                                RentalRate = v.RentalRate,
                                GstInRentalRate = CalculateGstInRentalRate(v.RentalRate, i.Tax, i.SalesInclusive),
                                    LaundryRate = v.LaundryRate,
                                    GstInLaundryRate = CalculateGstInLaundryRate(v.LaundryRate, i.Tax, i.SalesInclusive)
                            };
                        }).ToList();
                }

                return new CategoryItemDto
                {
                    Id = i.Id,
                    ItemCode = i.ItemCode,
                    Barcode = i.Barcode,
                    ItemName = i.ItemName,
                    CategoryId = i.CategoryId,
                    CategoryName = i.Category?.CategoryName,
                    RegionalName = i.RegionalName,
                    ItemClass = i.ItemClass,
                    Stock = i.Stock,
                    SalesRate = i.SalesRate,
                    PurchaseRate = i.PurchaseRate,
                    MRP = i.MRP,
                    Tax = i.Tax,
                    ImageUrl = i.ImageUrl,
                    BranchId = i.BranchId,
                    GstType = i.GSTType ?? "Exclusive",
                    GstInPurchaseRate = gstRates.gstInPurchaseRate,
                    GstInSalesRate = gstRates.gstInSalesRate,
                    SalesInclusive = i.SalesInclusive,
                    PurchaseInclusive = i.PurchaseInclusive,
                    CostValue = gstRates.costValue,
                    SaleValue = gstRates.saleValue,
                    SwitchToRegionalLanguage = switchToRegional,
                    NegativeStockEntry = negativeStock,
                    IsActive = i.IsActive,
                    SerialNumberAvailable = i.SerialNumberAvailable,
                    VariantType = i.VariantType,
                    BaseUnit = i.BaseUnit,
                    Unit = i.Unit,
                    HasVariants = i.HasVariants,
                    SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                    Variants = itemVariants,
                    AlsoRental = i.AlsoRental,
                    AlsoLaundry = i.AlsoLaundry,
                    RentalRate = i.RentalRate,
                    GstInRentalRate = CalculateGstInRentalRate(i.RentalRate, i.Tax, i.SalesInclusive),
                        LaundryRate = i.LaundryRate,
                        GstInLaundryRate = CalculateGstInLaundryRate(i.LaundryRate, i.Tax, i.SalesInclusive)
                };
            }).ToList();

            return new PaginatedResult<CategoryItemDto>
            {
                Data = mappedItems,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        // ============================================
        // KOT-SPECIFIC METHODS (ItemClass == General only)
        // ============================================

        public async Task<IEnumerable<CategorySummaryDto>> GetKotCategorySummariesAsync(int? branchId = null)
        {
            var effectiveBranchId = branchId ?? _tenantService.GetCurrentBranchId();
            var cacheKey = $"KotCategorySummaries_{_tenantService.GetCurrentStoreId()}_{effectiveBranchId}";
            if (_cache.TryGetValue(cacheKey, out IEnumerable<CategorySummaryDto>? cached) && cached != null)
                return cached;

            var categoriesWithCounts = await _repository.GetKotCategoriesWithCountAsync(branchId);
            var categories = categoriesWithCounts.Select(c => new CategorySummaryDto
            {
                Id = c.Category.Id,
                CategoryCode = c.Category.CategoryCode,
                CategoryName = c.Category.CategoryName,
                ItemCount = c.ItemCount
            }).ToList();

            var allCategory = new CategorySummaryDto
            {
                Id = 0,
                CategoryCode = "ALL",
                CategoryName = "All",
                ItemCount = categories.Sum(c => c.ItemCount)
            };

            var result = new List<CategorySummaryDto> { allCategory };
            result.AddRange(categories);

            _cache.Set(cacheKey, (IEnumerable<CategorySummaryDto>)result, CacheDuration);
            _summaryCacheKeys.TryAdd(cacheKey, 0);
            return result;
        }

        public async Task<PaginatedResult<CategoryItemDto>> GetKotItemsByCategoryAsync(int categoryId, int page, int pageSize, string? search = null, int? branchId = null, int? orderTypeId = null)
        {
            var (items, totalCount) = await _repository.GetKotItemsByCategoryAsync(categoryId, page, pageSize, search, branchId);
            var mappedItems = await MapItemsToCategoryItemDtos(items, orderTypeId);

            return new PaginatedResult<CategoryItemDto>
            {
                Data = mappedItems,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<PaginatedResult<CategoryItemDto>> SearchKotItemsAsync(string search, int page, int pageSize, int? branchId = null, int? orderTypeId = null)
        {
            var (items, totalCount) = await _repository.SearchKotItemsAsync(search, page, pageSize, branchId);
            var mappedItems = await MapItemsToCategoryItemDtos(items, orderTypeId);

            return new PaginatedResult<CategoryItemDto>
            {
                Data = mappedItems,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<PaginatedResult<CategoryItemDto>> GetAllKotItemsAsync(int page, int pageSize, int? branchId = null, int? orderTypeId = null)
        {
            var (items, totalCount) = await _repository.GetAllKotItemsAsync(page, pageSize, branchId);
            var mappedItems = await MapItemsToCategoryItemDtos(items, orderTypeId);

            return new PaginatedResult<CategoryItemDto>
            {
                Data = mappedItems,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        /// <summary>
        /// Shared mapping helper for KOT methods to avoid code duplication.
        /// When orderTypeId is provided, overrides SalesRate/MRP/Tax from ItemOrderTypePrices.
        /// </summary>
        private async Task<List<CategoryItemDto>> MapItemsToCategoryItemDtos(IEnumerable<Domain.Models.Item> items, int? orderTypeId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var allSettings = await _context.GeneralSettings.Where(s => s.StoreId == storeId).ToListAsync();
            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);

            var itemIds = items.Select(i => i.Id).ToList();
            var variants = await _context.ItemVariants
                .Where(v => itemIds.Contains(v.ItemId) && v.IsActive)
                .ToListAsync();
            var variantsByItemId = variants.GroupBy(v => v.ItemId)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Fetch order type price overrides if orderTypeId is provided
            // Parent overrides: keyed by (ItemId, BranchId) where VariantId == null
            // Variant overrides: keyed by VariantId
            Dictionary<(int ItemId, int? BranchId), Domain.Models.ItemOrderTypePrice> orderTypePrices = new();
            Dictionary<int, Domain.Models.ItemOrderTypePrice> orderTypeVariantPrices = new();
            if (orderTypeId.HasValue)
            {
                var priceList = await _context.ItemOrderTypePrices
                    .Where(p => p.OrderTypeId == orderTypeId.Value
                             && itemIds.Contains(p.ItemId))
                    .ToListAsync();
                foreach (var p in priceList)
                {
                    if (p.VariantId == null)
                        orderTypePrices[(p.ItemId, p.BranchId)] = p;
                    else
                        orderTypeVariantPrices[p.VariantId.Value] = p;
                }
            }

            return items.Select(i =>
            {
                // Apply order type price override if exists for this item's branch
                var salesRate = i.SalesRate;
                var mrp = i.MRP;
                var tax = i.Tax;
                var gstType = i.GSTType;
                var salesInclusive = i.SalesInclusive;

                if (orderTypePrices.TryGetValue((i.Id, i.BranchId), out var priceOverride))
                {
                    salesRate = priceOverride.SalesRate;
                    mrp = priceOverride.MRP;
                    tax = priceOverride.Tax;
                    gstType = priceOverride.GSTType ?? gstType;
                    salesInclusive = priceOverride.SalesInclusive;
                }

                var gstRates = CalculateGstInRates(i.PurchaseRate, salesRate, tax, salesInclusive, i.PurchaseInclusive);
                var effectiveBranchId = i.BranchId ?? _tenantService.GetCurrentBranchId();
                var hasSettings = effectiveBranchId.HasValue && settingsDict.ContainsKey(effectiveBranchId.Value);
                var switchToRegional = hasSettings
                    ? settingsDict[effectiveBranchId!.Value].SwitchToRegionalLanguage
                    : false;
                var negativeStock = hasSettings
                    ? settingsDict[effectiveBranchId!.Value].NegativeStockEntry
                    : true;

                List<CategoryItemVariantDto>? itemVariants = null;

                if (i.HasVariants && i.VariantType == Domain.Enums.VariantType.Qty)
                {
                    var baseUnitName = i.BaseUnit ?? i.Unit ?? "Base";
                    var baseGstRatesKot = CalculateGstInRates(i.PurchaseRate, salesRate, tax, salesInclusive, i.PurchaseInclusive);
                    var baseVariant = new CategoryItemVariantDto
                    {
                        Id = 0,
                        Name = $"1{baseUnitName}",
                        Multiplier = 1,
                        Price = salesRate,
                        MRP = mrp,
                        SaleRate = salesRate,
                        PurchaseRate = i.PurchaseRate,
                        Tax = tax,
                        GstInPurchaseRate = baseGstRatesKot.gstInPurchaseRate,
                        GstInSalesRate = baseGstRatesKot.gstInSalesRate,
                        Stock = i.Stock,
                        Barcode = i.Barcode,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        RentalRate = i.RentalRate,
                        GstInRentalRate = CalculateGstInRentalRate(i.RentalRate, i.Tax, i.SalesInclusive),
                        LaundryRate = i.LaundryRate,
                        GstInLaundryRate = CalculateGstInLaundryRate(i.LaundryRate, i.Tax, i.SalesInclusive)
                    };

                    var otherVariants = variantsByItemId.ContainsKey(i.Id)
                        ? variantsByItemId[i.Id]
                            .OrderBy(v => v.SortOrder)
                            .ThenBy(v => v.Name)
                            .Select(v => {
                                // Check for per-variant order type price override (Qty variants)
                                var hasVarOverride = orderTypeVariantPrices.TryGetValue(v.Id, out var varOverride);
                                var vSaleRate = hasVarOverride ? varOverride!.SalesRate : (v.Price.HasValue ? v.Price.Value : Math.Round(salesRate * v.Multiplier, 2));
                                var vPurchaseRate = Math.Round(i.PurchaseRate * v.Multiplier, 2);
                                var vTax = hasVarOverride ? varOverride!.Tax : tax;
                                var vSalesInclusive = hasVarOverride ? varOverride!.SalesInclusive : salesInclusive;
                                var vGstRates = CalculateGstInRates(vPurchaseRate, vSaleRate, vTax, vSalesInclusive, i.PurchaseInclusive);
                                return new CategoryItemVariantDto
                                {
                                    Id = v.Id,
                                    Name = v.Name,
                                    Multiplier = v.Multiplier,
                                    Price = hasVarOverride ? varOverride!.SalesRate : (v.Price ?? Math.Round(salesRate * v.Multiplier, 2)),
                                    MRP = hasVarOverride ? varOverride!.MRP : Math.Round(mrp * v.Multiplier, 2),
                                    SaleRate = vSaleRate,
                                    PurchaseRate = vPurchaseRate,
                                    Tax = vTax,
                                    GstInPurchaseRate = vGstRates.gstInPurchaseRate,
                                    GstInSalesRate = vGstRates.gstInSalesRate,
                                    Stock = i.Stock,
                                    Barcode = v.Barcode,
                                    SerialNumberAvailable = i.SerialNumberAvailable,
                                    RentalRate = v.RentalRate,
                                    GstInRentalRate = CalculateGstInRentalRate(v.RentalRate, i.Tax, i.SalesInclusive),
                                    LaundryRate = v.LaundryRate,
                                    GstInLaundryRate = CalculateGstInLaundryRate(v.LaundryRate, i.Tax, i.SalesInclusive)
                                };
                            }).ToList()
                        : new List<CategoryItemVariantDto>();

                    itemVariants = new List<CategoryItemVariantDto> { baseVariant };
                    itemVariants.AddRange(otherVariants);
                }
                else if (variantsByItemId.ContainsKey(i.Id))
                {
                    itemVariants = variantsByItemId[i.Id]
                        .OrderBy(v => v.SortOrder)
                        .ThenBy(v => v.Name)
                        .Select(v => {
                            // Check for per-variant order type price override
                            var hasVarOverride = orderTypeVariantPrices.TryGetValue(v.Id, out var varOverride);

                            var fSaleRate = i.VariantType == Domain.Enums.VariantType.Feature
                                ? (hasVarOverride ? varOverride!.SalesRate : (v.SaleRate ?? salesRate))
                                : salesRate * v.Multiplier;
                            var fPurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : i.PurchaseRate * v.Multiplier;
                            var fTax = i.VariantType == Domain.Enums.VariantType.Feature
                                ? (hasVarOverride ? varOverride!.Tax : (v.Tax > 0 ? v.Tax : tax))
                                : tax;
                            var fMrp = i.VariantType == Domain.Enums.VariantType.Feature
                                ? (hasVarOverride ? varOverride!.MRP : (v.MRP ?? mrp))
                                : (decimal?)null;
                            var fSalesInclusive = hasVarOverride ? varOverride!.SalesInclusive : salesInclusive;
                            var fGstRates = CalculateGstInRates(fPurchaseRate, fSaleRate, fTax ?? tax, fSalesInclusive, i.PurchaseInclusive);
                            return new CategoryItemVariantDto
                            {
                                Id = v.Id,
                                Name = v.Name,
                                Multiplier = v.Multiplier,
                                Price = i.VariantType == Domain.Enums.VariantType.Feature
                                    ? fSaleRate
                                    : (v.Price ?? salesRate * v.Multiplier),
                                MRP = fMrp,
                                SaleRate = i.VariantType == Domain.Enums.VariantType.Feature ? fSaleRate : null,
                                PurchaseRate = i.VariantType == Domain.Enums.VariantType.Feature ? (v.PurchaseRate ?? i.PurchaseRate) : null,
                                Tax = i.VariantType == Domain.Enums.VariantType.Feature ? fTax : (decimal?)null,
                                GstInPurchaseRate = fGstRates.gstInPurchaseRate,
                                GstInSalesRate = fGstRates.gstInSalesRate,
                                Stock = i.VariantType == Domain.Enums.VariantType.Feature ? v.Stock : i.Stock,
                                Barcode = v.Barcode,
                                SerialNumberAvailable = i.SerialNumberAvailable,
                                SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                                RentalRate = v.RentalRate,
                                GstInRentalRate = CalculateGstInRentalRate(v.RentalRate, i.Tax, i.SalesInclusive),
                                    LaundryRate = v.LaundryRate,
                                    GstInLaundryRate = CalculateGstInLaundryRate(v.LaundryRate, i.Tax, i.SalesInclusive)
                            };
                        }).ToList();
                }

                return new CategoryItemDto
                {
                    Id = i.Id,
                    ItemCode = i.ItemCode,
                    Barcode = i.Barcode,
                    ItemName = i.ItemName,
                    CategoryId = i.CategoryId,
                    CategoryName = i.Category?.CategoryName,
                    RegionalName = i.RegionalName,
                    ItemClass = i.ItemClass,
                    Stock = i.Stock,
                    SalesRate = salesRate,
                    PurchaseRate = i.PurchaseRate,
                    MRP = mrp,
                    Tax = tax,
                    ImageUrl = i.ImageUrl,
                    BranchId = i.BranchId,
                    GstType = gstType ?? "Exclusive",
                    GstInPurchaseRate = gstRates.gstInPurchaseRate,
                    GstInSalesRate = gstRates.gstInSalesRate,
                    SalesInclusive = salesInclusive,
                    PurchaseInclusive = i.PurchaseInclusive,
                    CostValue = gstRates.costValue,
                    SaleValue = gstRates.saleValue,
                    SwitchToRegionalLanguage = switchToRegional,
                    NegativeStockEntry = negativeStock,
                    IsActive = i.IsActive,
                    SerialNumberAvailable = i.SerialNumberAvailable,
                    VariantType = i.VariantType,
                    BaseUnit = i.BaseUnit,
                    Unit = i.Unit,
                    HasVariants = i.HasVariants,
                    SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                    Variants = itemVariants,
                    AlsoRental = i.AlsoRental,
                    AlsoLaundry = i.AlsoLaundry,
                    RentalRate = i.RentalRate,
                    GstInRentalRate = CalculateGstInRentalRate(i.RentalRate, i.Tax, i.SalesInclusive),
                        LaundryRate = i.LaundryRate,
                        GstInLaundryRate = CalculateGstInLaundryRate(i.LaundryRate, i.Tax, i.SalesInclusive)
                };
            }).ToList();
        }

        public async Task<CategoryDto?> GetByIdAsync(int id)
        {
            var c = await _repository.GetByIdAsync(id);
            if (c == null) return null;
            return new CategoryDto { Id = c.Id, CategoryCode = c.CategoryCode, CategoryName = c.CategoryName };
        }

        public async Task<bool> UpdateAsync(int id, UpdateCategoryDto dto)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            // Check if another category with the same name already exists
            var duplicate = await _repository.GetByNameAsync(dto.CategoryName);
            if (duplicate != null && duplicate.Id != id)
            {
                throw new ArgumentException($"Category with name '{dto.CategoryName}' already exists.");
            }

            existing.CategoryName = dto.CategoryName;
            await _repository.UpdateAsync(existing);
            InvalidateCache();
            return true;
        }
    }
}
