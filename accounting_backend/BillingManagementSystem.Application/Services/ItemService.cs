using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Item;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Repositories;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
        public class ItemService : IItemService
        {
            private readonly IItemRepository repository;
            private readonly ICategoryRepository categoryRepository;
            private readonly IManufacturerRepository _manufacturerRepository;
            private readonly IWebHostEnvironment webHostEnvironment;
            private readonly ITenantService _tenantService;
            private readonly ApplicationDbContext _context;
            private readonly ICategoryService _categoryService;

            public ItemService(IItemRepository repository, ICategoryRepository categoryRepository, IManufacturerRepository manufacturerRepository, IWebHostEnvironment webHostEnvironment, ITenantService tenantService, ApplicationDbContext context, ICategoryService categoryService)
            {
                this.repository = repository;
                this.categoryRepository = categoryRepository;
                _manufacturerRepository = manufacturerRepository;
                this.webHostEnvironment = webHostEnvironment;
                _tenantService = tenantService;
                _context = context;
                _categoryService = categoryService;
            }

            // Helper method to calculate GST-inclusive rates and Cost
            private static (decimal gstInPurchaseRate, decimal gstInSalesRate, decimal cost) CalculateGstRatesAndCost(
                decimal purchaseRate, decimal salesRate, decimal tax, string purchaseGstType, string saleGstType)
            {
                decimal taxMultiplier = 1 + (tax / 100);
                
                // Calculate GstInPurchaseRate based on PurchaseGstType
                decimal gstInPurchaseRate;
                decimal cost;
                if (purchaseGstType?.Equals("Inclusive", StringComparison.OrdinalIgnoreCase) == true)
                {
                    // Purchase rate already includes GST
                    gstInPurchaseRate = purchaseRate;
                    cost = Math.Round(purchaseRate / taxMultiplier, 2);
                }
                else
                {
                    // Purchase rate is exclusive, calculate GST-inclusive rate
                    gstInPurchaseRate = Math.Round(purchaseRate * taxMultiplier, 2);
                    cost = purchaseRate;
                }
                
                // Calculate GstInSalesRate based on SaleGstType
                decimal gstInSalesRate;
                if (saleGstType?.Equals("Inclusive", StringComparison.OrdinalIgnoreCase) == true)
                {
                    // Sales rate already includes GST
                    gstInSalesRate = salesRate;
                }
                else
                {
                    // Sales rate is exclusive, calculate GST-inclusive rate
                    gstInSalesRate = Math.Round(salesRate * taxMultiplier, 2);
                }
                
                return (gstInPurchaseRate, gstInSalesRate, cost);
            }

            private static List<string>? NormalizeSerialNumbers(List<string>? serialNumbers)
            {
                if (serialNumbers == null)
                    return null;

                var normalized = serialNumbers
                    .Where(s => !string.IsNullOrWhiteSpace(s))
                    .Select(s => s.Trim())
                    .Distinct(StringComparer.OrdinalIgnoreCase)
                    .ToList();

                return normalized.Count > 0 ? normalized : null;
            }

            private static string? SerializeSerialNumbers(List<string>? serialNumbers)
            {
                var normalized = NormalizeSerialNumbers(serialNumbers);
                return normalized == null ? null : JsonSerializer.Serialize(normalized);
            }

            private static List<string>? DeserializeSerialNumbers(string? serialNumbersJson)
            {
                if (string.IsNullOrWhiteSpace(serialNumbersJson))
                    return null;

                try
                {
                    return NormalizeSerialNumbers(JsonSerializer.Deserialize<List<string>>(serialNumbersJson));
                }
                catch
                {
                    return null;
                }
            }

            public async Task DecreaseStockAsync(int itemId, decimal quantity, int? variantId = null, decimal multiplier = 1)
            {
                var item = await _context.Items
                    .Include(i => i.Variants)
                    .FirstOrDefaultAsync(i => i.Id == itemId);
                if (item == null) throw new ArgumentException("Item not found", nameof(itemId));
                
                if (item.HasVariants && variantId.HasValue)
                {
                    if (item.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        // Qty variant - deduct from parent stock (qty × multiplier)
                        decimal deductAmount = quantity * multiplier;
                        if (item.Stock < deductAmount) throw new InvalidOperationException("Insufficient stock");
                        item.Stock -= deductAmount;
                    }
                    else if (item.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        // Feature variant - deduct from variant's own stock
                        var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                        if (variant == null) throw new ArgumentException("Variant not found", nameof(variantId));
                        if (variant.Stock < quantity) throw new InvalidOperationException("Insufficient variant stock");
                        variant.Stock -= quantity;
                    }
                }
                else
                {
                    // Simple item
                    if (item.Stock < quantity) throw new InvalidOperationException("Insufficient stock");
                    item.Stock -= quantity;
                }
                await _context.SaveChangesAsync();
            }

            public async Task IncreaseStockAsync(int itemId, decimal quantity, int? variantId = null, decimal multiplier = 1)
            {
                var item = await _context.Items
                    .Include(i => i.Variants)
                    .FirstOrDefaultAsync(i => i.Id == itemId);
                if (item == null) throw new ArgumentException("Item not found", nameof(itemId));
                
                if (item.HasVariants && variantId.HasValue)
                {
                    if (item.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        // Qty variant - add to parent stock (qty × multiplier)
                        item.Stock += quantity * multiplier;
                    }
                    else if (item.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        // Feature variant - add to variant's own stock
                        var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                        if (variant == null) throw new ArgumentException("Variant not found", nameof(variantId));
                        variant.Stock += quantity;
                    }
                }
                else
                {
                    // Simple item
                    item.Stock += quantity;
                }
                await _context.SaveChangesAsync();
            }

        public async Task<ItemDto> CreateAsync(CreateItemDto dto)
        {
            var cat = await categoryRepository.GetByIdAsync(dto.CategoryId);
            if (cat == null) throw new ArgumentException("Category not found", nameof(dto.CategoryId));

            if (dto.BranchIds == null || dto.BranchIds.Count == 0)
                throw new ArgumentException("At least one BranchId must be provided", nameof(dto.BranchIds));

            // Check for duplicate barcode
            if (!string.IsNullOrEmpty(dto.Barcode))
            {
                var existingByBarcode = await repository.GetByBarcodeAsync(dto.Barcode);
                if (existingByBarcode != null)
                    throw new InvalidOperationException($"An item with barcode '{dto.Barcode}' already exists.");
            }

            // Check for duplicate item name within each target branch
            foreach (var branchId in dto.BranchIds)
            {
                if (await repository.ExistsByNameInBranchAsync(dto.ItemName, branchId))
                    throw new InvalidOperationException($"An item with name '{dto.ItemName}' already exists in this branch.");
            }

            // Auto-generate ItemCode
            string itemCode = await GenerateItemCodeAsync();

            string? imageUrl = null;
            if (dto.Image != null)
            {
                imageUrl = await SaveImageAsync(dto.Image);
            }

            ItemDto? firstItemDto = null;

            // Create item for each branch
            for (int i = 0; i < dto.BranchIds.Count; i++)
            {
                var branchId = dto.BranchIds[i];
                
                // Get regional name from RegionalNames array (matching branchIds order)
                string? regionalName = null;
                if (dto.RegionalNames != null && dto.RegionalNames.Count > i)
                {
                    regionalName = dto.RegionalNames[i];
                }

                // Auto-generate barcode from BranchBarcodeSetting if not provided
                string? barcode = dto.Barcode;
                if (string.IsNullOrEmpty(barcode))
                {
                    var storeId = _tenantService.GetCurrentStoreId();
                    var barcodeSetting = await _context.BranchBarcodeSettings
                        .FirstOrDefaultAsync(s => s.BranchId == branchId && s.StoreId == storeId);

                    if (barcodeSetting != null)
                    {
                        barcode = $"{barcodeSetting.BarcodePrefix}{barcodeSetting.StartingNumber}";
                        barcodeSetting.StartingNumber++;
                        barcodeSetting.UpdatedAt = DateTime.Now;
                        await _context.SaveChangesAsync();
                    }
                }

                var entity = new Item
                {
                    ItemCode = itemCode,
                    Barcode = barcode,
                    ItemName = dto.ItemName,
                    CategoryId = dto.CategoryId,
                    ItemClass = dto.ItemClass,
                    PurchaseRate = dto.PurchaseRate,
                    SalesRate = dto.SalesRate,
                    MRP = dto.MRP,
                    Stock = dto.Stock,
                    Tax = dto.Tax,
                    GSTType = dto.SalesInclusive ? "Inclusive" : "Exclusive",
                    HSNCode = dto.HSNCode,
                    SACCode = dto.SACCode,
                    RegionalName = regionalName,
                    ManufacturerId = dto.ManufacturerId,
                    SalesInclusive = dto.SalesInclusive,
                    PurchaseInclusive = dto.PurchaseInclusive,
                    Unit = dto.Unit,
                    NetWeight = dto.NetWeight,
                    Rack = dto.Rack,
                    ImageUrl = imageUrl,
                    IsActive = dto.IsActive,
                    SerialNumberAvailable = dto.SerialNumberAvailable,
                    SerialNumbersJson = dto.SerialNumberAvailable ? SerializeSerialNumbers(dto.SerialNumbers) : null,
                    StoreId = _tenantService.GetCurrentStoreId(),
                    BranchId = branchId,
                    // Variant fields
                    VariantType = dto.VariantType,
                    BaseUnit = dto.BaseUnit,
                    HasVariants = dto.HasVariants,
                    // Rental fields
                    AlsoRental = dto.AlsoRental,
                    RentalRate = dto.RentalRate,
                    // Laundry fields
                    AlsoLaundry = dto.AlsoLaundry,
                    LaundryRate = dto.LaundryRate,
                    Remarks = dto.Remarks
                };

                await repository.AddAsync(entity);

                // Create opening stock record if initial stock > 0
                if (dto.Stock > 0)
                {
                    _context.OpeningStocks.Add(new BillingManagementSystem.Domain.Models.OpeningStock
                    {
                        StoreId = _tenantService.GetCurrentStoreId(),
                        BranchId = branchId,
                        ItemId = entity.Id,
                        VariantId = null,
                        Quantity = dto.Stock,
                        Cost = dto.PurchaseRate,
                        OpeningDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        IsLocked = false
                    });
                    await _context.SaveChangesAsync();
                }

                // Create variants if provided (check Variants list directly, HasVariants might not be set correctly from form)
                if (dto.Variants != null && dto.Variants.Any())
                {
                    // Ensure HasVariants is set
                    entity.HasVariants = true;
                    await repository.UpdateAsync(entity);
                    
                    foreach (var variantDto in dto.Variants)
                    {
                        var variant = new ItemVariant
                        {
                            ItemId = entity.Id,
                            Name = variantDto.Name,
                            Multiplier = variantDto.Multiplier,
                            Price = variantDto.Price,
                            MRP = variantDto.MRP,
                            SaleRate = variantDto.SaleRate,
                            PurchaseRate = variantDto.PurchaseRate,
                            Tax = variantDto.Tax ?? entity.Tax,
                            Stock = variantDto.Stock,
                            Barcode = variantDto.Barcode,
                            SortOrder = variantDto.SortOrder,
                            IsActive = true,
                            StoreId = _tenantService.GetCurrentStoreId(),
                            BranchId = branchId,
                            RentalRate = variantDto.RentalRate,
                            LaundryRate = variantDto.LaundryRate
                        };
                        _context.ItemVariants.Add(variant);
                    }
                    await _context.SaveChangesAsync();
                }

                if (firstItemDto == null)
                {
                    var purchaseGstType = entity.PurchaseInclusive ? "Inclusive" : "Exclusive";
                    var saleGstType = entity.SalesInclusive ? "Inclusive" : "Exclusive";
                    var gstRates = CalculateGstRatesAndCost(entity.PurchaseRate, entity.SalesRate, entity.Tax, purchaseGstType, saleGstType);
                    
                    // Fetch variants for the response (load entities first so DeserializeSerialNumbers can run in-memory)
                    var createdVariantEntities = await _context.ItemVariants
                        .Where(v => v.ItemId == entity.Id)
                        .ToListAsync();
                    var createdVariants = createdVariantEntities.Select(v => new ItemVariantDto
                        {
                            Id = v.Id,
                            ItemId = v.ItemId,
                            Name = v.Name,
                            Multiplier = v.Multiplier,
                            Price = v.Price,
                            MRP = v.MRP,
                            SaleRate = v.SaleRate,
                            PurchaseRate = v.PurchaseRate,
                            Tax = v.Tax,
                            Stock = v.Stock,
                            Barcode = v.Barcode,
                            SortOrder = v.SortOrder,
                            IsActive = v.IsActive,
                            SerialNumberAvailable = entity.SerialNumberAvailable,
                            SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                            RentalRate = v.RentalRate,
                            LaundryRate = v.LaundryRate
                        })
                        .ToList();
                    
                    firstItemDto = new ItemDto
                    {
                        Id = entity.Id,
                        ItemCode = entity.ItemCode,
                        Barcode = entity.Barcode,
                        ItemName = entity.ItemName,
                        CategoryId = entity.CategoryId,
                        CategoryName = cat.CategoryName,
                        ItemClass = entity.ItemClass,
                        PurchaseRate = entity.PurchaseRate,
                        SalesRate = entity.SalesRate,
                        MRP = entity.MRP,
                        Cost = gstRates.cost,
                        Stock = entity.Stock,
                        Tax = entity.Tax,
                        SaleGstType = saleGstType,
                        PurchaseGstType = purchaseGstType,
                        HSNCode = entity.HSNCode,
                        SACCode = entity.SACCode,
                        RegionalName = entity.RegionalName,
                        ManufacturerId = entity.ManufacturerId,
                        SalesInclusive = entity.SalesInclusive,
                        PurchaseInclusive = entity.PurchaseInclusive,
                        Unit = entity.Unit,
                        NetWeight = entity.NetWeight,
                        Rack = entity.Rack,
                        GstInPurchaseRate = gstRates.gstInPurchaseRate,
                        GstInSalesRate = gstRates.gstInSalesRate,
                        ImageUrl = entity.ImageUrl,
                        SerialNumberAvailable = entity.SerialNumberAvailable,
                        SerialNumbers = entity.HasVariants ? null : DeserializeSerialNumbers(entity.SerialNumbersJson),
                        // Variant fields
                        VariantType = entity.VariantType,
                        BaseUnit = entity.BaseUnit,
                        HasVariants = entity.HasVariants,
                        Variants = createdVariants.Any() ? createdVariants : null,
                        // Rental fields
                        AlsoRental = entity.AlsoRental,
                        RentalRate = entity.RentalRate,
                        // Laundry fields
                        AlsoLaundry = entity.AlsoLaundry,
                        LaundryRate = entity.LaundryRate,
                        Remarks = entity.Remarks,
                        AdditionalBarcodes = new List<AdditionalBarcodeDto>()
                    };
                }
            }

            _categoryService.InvalidateCache();
            return firstItemDto ?? throw new InvalidOperationException("Failed to create item");
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await repository.GetByIdAsync(id);
            if (existing == null) return false;
            await repository.DeleteAsync(id);
            _categoryService.InvalidateCache();
            return true;
        }

        public async Task<IEnumerable<ItemDto>> GetAllAsync()
        {
            var list = await repository.GetAllAsync();
            var branchRepository = new BranchRepository(_context, _tenantService);
            var allBranches = await branchRepository.GetAllAsync();
            var branchDict = allBranches.ToDictionary(b => b.Id, b => new { b.BranchName, b.RegionalLanguage });
            
            // Get GeneralSettings for all branches
            var storeId = _tenantService.GetCurrentStoreId();
            var allSettings = await _context.GeneralSettings.Where(s => s.StoreId == storeId).ToListAsync();
            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);
            
            return list
            .OrderBy(i => int.TryParse(i.ItemCode, out var num) ? num : int.MaxValue)
            .ThenBy(i => i.ItemCode)
            .Select(i => {
                var purchaseGstType = i.PurchaseInclusive ? "Inclusive" : "Exclusive";
                var saleGstType = i.SalesInclusive ? "Inclusive" : "Exclusive";
                var gstRates = CalculateGstRatesAndCost(i.PurchaseRate, i.SalesRate, i.Tax, purchaseGstType, saleGstType);
                var branchInfo = i.BranchId.HasValue && branchDict.ContainsKey(i.BranchId.Value) ? branchDict[i.BranchId.Value] : null;
                return new ItemDto
                {
                    Id = i.Id,
                    ItemCode = i.ItemCode,
                    Barcode = i.Barcode,
                    ItemName = i.ItemName,
                    CategoryId = i.CategoryId,
                    CategoryName = i.Category?.CategoryName,
                    ItemClass = i.ItemClass,
                    PurchaseRate = i.PurchaseRate,
                    SalesRate = i.SalesRate,
                    MRP = i.MRP,
                    Cost = gstRates.cost,
                    Stock = i.Stock,
                    Tax = i.Tax,
                    SaleGstType = saleGstType,
                    PurchaseGstType = purchaseGstType,
                    HSNCode = i.HSNCode,
                    SACCode = i.SACCode,
                    RegionalName = i.RegionalName,
                    ManufacturerId = i.ManufacturerId,
                    ManufacturerName = i.Manufacturer?.Name,
                    SalesInclusive = i.SalesInclusive,
                    PurchaseInclusive = i.PurchaseInclusive,
                    Unit = i.Unit,
                    NetWeight = i.NetWeight,
                    Rack = i.Rack,
                    GstInPurchaseRate = gstRates.gstInPurchaseRate,
                    GstInSalesRate = gstRates.gstInSalesRate,
                    ImageUrl = i.ImageUrl,
                    BranchId = i.BranchId,
                    BranchName = branchInfo?.BranchName,
                    RegionalLanguage = branchInfo?.RegionalLanguage,
                    SwitchToRegionalLanguage = i.BranchId.HasValue && settingsDict.ContainsKey(i.BranchId.Value) ? settingsDict[i.BranchId.Value].SwitchToRegionalLanguage : false,
                    NegativeStockEntry = i.BranchId.HasValue && settingsDict.ContainsKey(i.BranchId.Value) ? settingsDict[i.BranchId.Value].NegativeStockEntry : false,
                    IsActive = i.IsActive,
                    SerialNumberAvailable = i.SerialNumberAvailable,
                    SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                    // Variant fields
                    VariantType = i.VariantType,
                    BaseUnit = i.BaseUnit,
                    HasVariants = i.HasVariants,
                    Variants = i.Variants?.Where(v => v.IsActive).Select(v => new ItemVariantDto
                    {
                        Id = v.Id,
                        ItemId = v.ItemId,
                        Name = v.Name,
                        Multiplier = v.Multiplier,
                        Price = v.Price,
                        MRP = v.MRP,
                        SaleRate = v.SaleRate,
                        PurchaseRate = v.PurchaseRate,
                        Tax = v.Tax,
                        Stock = v.Stock,
                        Barcode = v.Barcode,
                        SortOrder = v.SortOrder,
                        IsActive = v.IsActive,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                        RentalRate = v.RentalRate,
                        LaundryRate = v.LaundryRate
                    }).OrderBy(v => v.SortOrder).ToList(),
                    // Rental fields
                    AlsoRental = i.AlsoRental,
                    RentalRate = i.RentalRate,
                    // Laundry fields
                    AlsoLaundry = i.AlsoLaundry,
                    LaundryRate = i.LaundryRate,
                    Remarks = i.Remarks,
                    AdditionalBarcodes = i.AdditionalBarcodes?.Select(ab => new AdditionalBarcodeDto
                    {
                        Id = ab.Id,
                        ItemId = ab.ItemId,
                        Barcode = ab.Barcode
                    }).ToList()
                };
            });
        }

        public async Task<PaginatedResult<ItemDto>> GetAllPagedAsync(int page, int pageSize, string? search = null, int? branchId = null, int? categoryId = null, int? itemClass = null)
        {
            var (list, totalCount) = await repository.GetAllPagedAsync(page, pageSize, search, branchId, categoryId, itemClass);
            var branchRepository = new BranchRepository(_context, _tenantService);
            var allBranches = await branchRepository.GetAllAsync();
            var branchDict = allBranches.ToDictionary(b => b.Id, b => new { b.BranchName, b.RegionalLanguage });

            var storeId = _tenantService.GetCurrentStoreId();
            var allSettings = await _context.GeneralSettings.Where(s => s.StoreId == storeId).ToListAsync();
            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);

            var data = list
            .Select(i => {
                var purchaseGstType = i.PurchaseInclusive ? "Inclusive" : "Exclusive";
                var saleGstType = i.SalesInclusive ? "Inclusive" : "Exclusive";
                var gstRates = CalculateGstRatesAndCost(i.PurchaseRate, i.SalesRate, i.Tax, purchaseGstType, saleGstType);
                var branchInfo = i.BranchId.HasValue && branchDict.ContainsKey(i.BranchId.Value) ? branchDict[i.BranchId.Value] : null;
                return new ItemDto
                {
                    Id = i.Id,
                    ItemCode = i.ItemCode,
                    Barcode = i.Barcode,
                    ItemName = i.ItemName,
                    CategoryId = i.CategoryId,
                    CategoryName = i.Category?.CategoryName,
                    ItemClass = i.ItemClass,
                    PurchaseRate = i.PurchaseRate,
                    SalesRate = i.SalesRate,
                    MRP = i.MRP,
                    Cost = gstRates.cost,
                    Stock = i.Stock,
                    Tax = i.Tax,
                    SaleGstType = saleGstType,
                    PurchaseGstType = purchaseGstType,
                    HSNCode = i.HSNCode,
                    SACCode = i.SACCode,
                    RegionalName = i.RegionalName,
                    ManufacturerId = i.ManufacturerId,
                    ManufacturerName = i.Manufacturer?.Name,
                    SalesInclusive = i.SalesInclusive,
                    PurchaseInclusive = i.PurchaseInclusive,
                    Unit = i.Unit,
                    NetWeight = i.NetWeight,
                    Rack = i.Rack,
                    GstInPurchaseRate = gstRates.gstInPurchaseRate,
                    GstInSalesRate = gstRates.gstInSalesRate,
                    ImageUrl = i.ImageUrl,
                    BranchId = i.BranchId,
                    BranchName = branchInfo?.BranchName,
                    RegionalLanguage = branchInfo?.RegionalLanguage,
                    SwitchToRegionalLanguage = i.BranchId.HasValue && settingsDict.ContainsKey(i.BranchId.Value) ? settingsDict[i.BranchId.Value].SwitchToRegionalLanguage : false,
                    NegativeStockEntry = i.BranchId.HasValue && settingsDict.ContainsKey(i.BranchId.Value) ? settingsDict[i.BranchId.Value].NegativeStockEntry : false,
                    IsActive = i.IsActive,
                    SerialNumberAvailable = i.SerialNumberAvailable,
                    SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                    VariantType = i.VariantType,
                    BaseUnit = i.BaseUnit,
                    HasVariants = i.HasVariants,
                    Variants = i.Variants?.Where(v => v.IsActive).Select(v => new ItemVariantDto
                    {
                        Id = v.Id,
                        ItemId = v.ItemId,
                        Name = v.Name,
                        Multiplier = v.Multiplier,
                        Price = v.Price,
                        MRP = v.MRP,
                        SaleRate = v.SaleRate,
                        PurchaseRate = v.PurchaseRate,
                        Tax = v.Tax,
                        Stock = v.Stock,
                        Barcode = v.Barcode,
                        SortOrder = v.SortOrder,
                        IsActive = v.IsActive,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                        RentalRate = v.RentalRate,
                        LaundryRate = v.LaundryRate
                    }).OrderBy(v => v.SortOrder).ToList(),
                    // Rental fields
                    AlsoRental = i.AlsoRental,
                    RentalRate = i.RentalRate,
                    // Laundry fields
                    AlsoLaundry = i.AlsoLaundry,
                    LaundryRate = i.LaundryRate,
                    Remarks = i.Remarks,
                    AdditionalBarcodes = i.AdditionalBarcodes?.Select(ab => new AdditionalBarcodeDto
                    {
                        Id = ab.Id,
                        ItemId = ab.ItemId,
                        Barcode = ab.Barcode
                    }).ToList()
                };
            }).ToList();

            return new PaginatedResult<ItemDto>
            {
                Data = data,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<IEnumerable<ItemDto>> GetByCategoryIdAsync(int categoryId)
        {
            var list = await repository.GetByCategoryIdAsync(categoryId);
            return list
            .OrderBy(i => int.TryParse(i.ItemCode, out var num) ? num : int.MaxValue)
            .ThenBy(i => i.ItemCode)
            .Select(i => {
                var purchaseGstType = i.PurchaseInclusive ? "Inclusive" : "Exclusive";
                var saleGstType = i.SalesInclusive ? "Inclusive" : "Exclusive";
                var gstRates = CalculateGstRatesAndCost(i.PurchaseRate, i.SalesRate, i.Tax, purchaseGstType, saleGstType);
                return new ItemDto
                {
                    Id = i.Id,
                    ItemCode = i.ItemCode,
                    Barcode = i.Barcode,
                    ItemName = i.ItemName,
                    CategoryId = i.CategoryId,
                    CategoryName = i.Category?.CategoryName,
                    ItemClass = i.ItemClass,
                    PurchaseRate = i.PurchaseRate,
                    SalesRate = i.SalesRate,
                    MRP = i.MRP,
                    Cost = gstRates.cost,
                    Stock = i.Stock,
                    Tax = i.Tax,
                    SaleGstType = saleGstType,
                    PurchaseGstType = purchaseGstType,
                    HSNCode = i.HSNCode,
                    SACCode = i.SACCode,
                    RegionalName = i.RegionalName,
                    ManufacturerId = i.ManufacturerId,
                    ManufacturerName = i.Manufacturer?.Name,
                    SalesInclusive = i.SalesInclusive,
                    PurchaseInclusive = i.PurchaseInclusive,
                    Unit = i.Unit,
                    NetWeight = i.NetWeight,
                    Rack = i.Rack,
                    GstInPurchaseRate = gstRates.gstInPurchaseRate,
                    GstInSalesRate = gstRates.gstInSalesRate,
                    ImageUrl = i.ImageUrl,
                    IsActive = i.IsActive,
                    SerialNumberAvailable = i.SerialNumberAvailable,
                    SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                    // Variant fields
                    VariantType = i.VariantType,
                    BaseUnit = i.BaseUnit,
                    HasVariants = i.HasVariants,
                    Variants = i.Variants?.Where(v => v.IsActive).Select(v => new ItemVariantDto
                    {
                        Id = v.Id,
                        ItemId = v.ItemId,
                        Name = v.Name,
                        Multiplier = v.Multiplier,
                        Price = v.Price,
                        MRP = v.MRP,
                        SaleRate = v.SaleRate,
                        PurchaseRate = v.PurchaseRate,
                        Tax = v.Tax,
                        Stock = v.Stock,
                        Barcode = v.Barcode,
                        SortOrder = v.SortOrder,
                        IsActive = v.IsActive,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                        RentalRate = v.RentalRate,
                        LaundryRate = v.LaundryRate
                    }).OrderBy(v => v.SortOrder).ToList(),
                    // Rental fields
                    AlsoRental = i.AlsoRental,
                    RentalRate = i.RentalRate,
                    // Laundry fields
                    AlsoLaundry = i.AlsoLaundry,
                    LaundryRate = i.LaundryRate,
                    Remarks = i.Remarks,
                    AdditionalBarcodes = i.AdditionalBarcodes?.Select(ab => new AdditionalBarcodeDto
                    {
                        Id = ab.Id,
                        ItemId = ab.ItemId,
                        Barcode = ab.Barcode
                    }).ToList()
                };
            });
        }

        public async Task<IEnumerable<ItemDto>> GetByBranchIdAsync(int branchId)
        {
            var list = await repository.GetByBranchIdAsync(branchId);
            
            var branchRepository = new BranchRepository(_context, _tenantService);
            var branch = await branchRepository.GetByIdAsync(branchId);
            
            return list
            .OrderBy(i => int.TryParse(i.ItemCode, out var num) ? num : int.MaxValue)
            .ThenBy(i => i.ItemCode)
            .Select(i => {
                var purchaseGstType = i.PurchaseInclusive ? "Inclusive" : "Exclusive";
                var saleGstType = i.SalesInclusive ? "Inclusive" : "Exclusive";
                var gstRates = CalculateGstRatesAndCost(i.PurchaseRate, i.SalesRate, i.Tax, purchaseGstType, saleGstType);
                return new ItemDto
                {
                    Id = i.Id,
                    ItemCode = i.ItemCode,
                    Barcode = i.Barcode,
                    ItemName = i.ItemName,
                    CategoryId = i.CategoryId,
                    CategoryName = i.Category?.CategoryName,
                    ItemClass = i.ItemClass,
                    PurchaseRate = i.PurchaseRate,
                    SalesRate = i.SalesRate,
                    MRP = i.MRP,
                    Cost = gstRates.cost,
                    Stock = i.Stock,
                    Tax = i.Tax,
                    SaleGstType = saleGstType,
                    PurchaseGstType = purchaseGstType,
                    HSNCode = i.HSNCode,
                    SACCode = i.SACCode,
                    RegionalName = i.RegionalName,
                    ManufacturerId = i.ManufacturerId,
                    ManufacturerName = i.Manufacturer?.Name,
                    SalesInclusive = i.SalesInclusive,
                    PurchaseInclusive = i.PurchaseInclusive,
                    Unit = i.Unit,
                    NetWeight = i.NetWeight,
                    Rack = i.Rack,
                    GstInPurchaseRate = gstRates.gstInPurchaseRate,
                    GstInSalesRate = gstRates.gstInSalesRate,
                    ImageUrl = i.ImageUrl,
                    BranchId = i.BranchId,
                    BranchName = branch?.BranchName,
                    IsActive = i.IsActive,
                    // Variant fields
                    VariantType = i.VariantType,
                    BaseUnit = i.BaseUnit,
                    HasVariants = i.HasVariants,
                    Variants = i.Variants?.Where(v => v.IsActive).Select(v => new ItemVariantDto
                    {
                        Id = v.Id,
                        ItemId = v.ItemId,
                        Name = v.Name,
                        Multiplier = v.Multiplier,
                        Price = v.Price,
                        MRP = v.MRP,
                        SaleRate = v.SaleRate,
                        PurchaseRate = v.PurchaseRate,
                        Tax = v.Tax,
                        Stock = v.Stock,
                        Barcode = v.Barcode,
                        SortOrder = v.SortOrder,
                        IsActive = v.IsActive,
                        SerialNumberAvailable = i.SerialNumberAvailable,
                        SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                        RentalRate = v.RentalRate,
                        LaundryRate = v.LaundryRate
                    }).OrderBy(v => v.SortOrder).ToList(),
                    // Rental fields
                    AlsoRental = i.AlsoRental,
                    RentalRate = i.RentalRate,
                    // Laundry fields
                    AlsoLaundry = i.AlsoLaundry,
                    LaundryRate = i.LaundryRate,
                    Remarks = i.Remarks,
                    AdditionalBarcodes = i.AdditionalBarcodes?.Select(ab => new AdditionalBarcodeDto
                    {
                        Id = ab.Id,
                        ItemId = ab.ItemId,
                        Barcode = ab.Barcode
                    }).ToList()
                };
            });
        }

        public async Task<ItemDto?> GetByIdAsync(int id)
        {
            var i = await repository.GetByIdAsync(id);
            if (i == null) return null;
            var purchaseGstType = i.PurchaseInclusive ? "Inclusive" : "Exclusive";
            var saleGstType = i.SalesInclusive ? "Inclusive" : "Exclusive";
            var gstRates = CalculateGstRatesAndCost(i.PurchaseRate, i.SalesRate, i.Tax, purchaseGstType, saleGstType);

            // Resolve branch info for BranchId, BranchName, RegionalLanguage, and settings
            string? branchName = null;
            string? regionalLanguage = null;
            bool switchToRegionalLanguage = false;
            bool negativeStockEntry = false;
            if (i.BranchId.HasValue)
            {
                var branch = await _context.Branches.FirstOrDefaultAsync(b => b.Id == i.BranchId.Value);
                if (branch != null)
                {
                    branchName = branch.BranchName;
                    regionalLanguage = branch.RegionalLanguage;
                }
                var storeId = _tenantService.GetCurrentStoreId();
                var settings = await _context.GeneralSettings
                    .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == i.BranchId.Value);
                if (settings != null)
                {
                    switchToRegionalLanguage = settings.SwitchToRegionalLanguage;
                    negativeStockEntry = settings.NegativeStockEntry;
                }
            }

            return new ItemDto
            {
                Id = i.Id,
                ItemCode = i.ItemCode,
                Barcode = i.Barcode,
                ItemName = i.ItemName,
                CategoryId = i.CategoryId,
                CategoryName = i.Category?.CategoryName,
                ItemClass = i.ItemClass,
                PurchaseRate = i.PurchaseRate,
                SalesRate = i.SalesRate,
                MRP = i.MRP,
                Cost = gstRates.cost,
                Stock = i.Stock,
                Tax = i.Tax,
                SaleGstType = saleGstType,
                PurchaseGstType = purchaseGstType,
                HSNCode = i.HSNCode,
                SACCode = i.SACCode,
                RegionalName = i.RegionalName,
                ManufacturerId = i.ManufacturerId,
                ManufacturerName = i.Manufacturer?.Name,
                SalesInclusive = i.SalesInclusive,
                PurchaseInclusive = i.PurchaseInclusive,
                Unit = i.Unit,
                NetWeight = i.NetWeight,
                Rack = i.Rack,
                GstInPurchaseRate = gstRates.gstInPurchaseRate,
                GstInSalesRate = gstRates.gstInSalesRate,
                ImageUrl = i.ImageUrl,
                IsActive = i.IsActive,
                SerialNumberAvailable = i.SerialNumberAvailable,
                SerialNumbers = i.HasVariants ? null : DeserializeSerialNumbers(i.SerialNumbersJson),
                BranchId = i.BranchId,
                BranchName = branchName,
                RegionalLanguage = regionalLanguage,
                SwitchToRegionalLanguage = switchToRegionalLanguage,
                NegativeStockEntry = negativeStockEntry,
                // Variant fields
                VariantType = i.VariantType,
                BaseUnit = i.BaseUnit,
                HasVariants = i.HasVariants,
                Variants = i.Variants?.Where(v => v.IsActive).Select(v => new ItemVariantDto
                {
                    Id = v.Id,
                    ItemId = v.ItemId,
                    Name = v.Name,
                    Multiplier = v.Multiplier,
                    Price = v.Price,
                    MRP = v.MRP,
                    SaleRate = v.SaleRate,
                    PurchaseRate = v.PurchaseRate,
                    Tax = v.Tax,
                    Stock = v.Stock,
                    Barcode = v.Barcode,
                    SortOrder = v.SortOrder,
                    IsActive = v.IsActive,
                    SerialNumberAvailable = i.SerialNumberAvailable,
                    SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson),
                    RentalRate = v.RentalRate,
                    LaundryRate = v.LaundryRate
                }).OrderBy(v => v.SortOrder).ToList(),
                // Rental fields
                AlsoRental = i.AlsoRental,
                RentalRate = i.RentalRate,
                // Laundry fields
                AlsoLaundry = i.AlsoLaundry,
                LaundryRate = i.LaundryRate,
                Remarks = i.Remarks,
                AdditionalBarcodes = i.AdditionalBarcodes?.Select(ab => new AdditionalBarcodeDto
                {
                    Id = ab.Id,
                    ItemId = ab.ItemId,
                    Barcode = ab.Barcode
                }).ToList()
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateItemDto dto)
        {
            var existing = await repository.GetByIdAsync(id);
            if (existing == null) return false;

            var cat = await categoryRepository.GetByIdAsync(dto.CategoryId);
            if (cat == null) throw new ArgumentException("Category not found", nameof(dto.CategoryId));

            // Check for duplicate item name within the same branch (excluding current item)
            if (await repository.ExistsByNameInBranchExcludingIdAsync(dto.ItemName, existing.BranchId, id))
                throw new InvalidOperationException($"An item with name '{dto.ItemName}' already exists in this branch.");

            // Check for duplicate barcode within the same branch (excluding current item)
            if (!string.IsNullOrEmpty(dto.Barcode))
            {
                if (await repository.ExistsByBarcodeInBranchExcludingIdAsync(dto.Barcode, existing.BranchId, id))
                    throw new InvalidOperationException($"An item with barcode '{dto.Barcode}' already exists in this branch.");
            }

            // Check for duplicate item code within the same branch (excluding current item)
            if (!string.IsNullOrEmpty(dto.ItemCode))
            {
                if (await repository.ExistsByCodeInBranchExcludingIdAsync(dto.ItemCode, existing.BranchId, id))
                    throw new InvalidOperationException($"An item with code '{dto.ItemCode}' already exists in this branch.");
            }

            existing.ItemCode = dto.ItemCode;
            existing.Barcode = dto.Barcode;
            existing.ItemName = dto.ItemName;
            existing.CategoryId = dto.CategoryId;
            existing.ItemClass = dto.ItemClass;
            existing.PurchaseRate = dto.PurchaseRate;
            existing.SalesRate = dto.SalesRate;
            existing.MRP = dto.MRP;
            existing.Stock = dto.Stock;
            existing.Tax = dto.Tax;
            existing.GSTType = dto.SalesInclusive ? "Inclusive" : "Exclusive";
            existing.HSNCode = dto.HSNCode;
            existing.SACCode = dto.SACCode;
            existing.RegionalName = dto.RegionalNames != null && dto.RegionalNames.Count > 0 ? dto.RegionalNames[0] : null;
            existing.ManufacturerId = dto.ManufacturerId;
            existing.SalesInclusive = dto.SalesInclusive;
            existing.PurchaseInclusive = dto.PurchaseInclusive;
            existing.Unit = dto.Unit;
            existing.NetWeight = dto.NetWeight;
            existing.Rack = dto.Rack;
            if (dto.SerialNumberAvailable.HasValue)
                existing.SerialNumberAvailable = dto.SerialNumberAvailable.Value;
            if (!existing.SerialNumberAvailable)
            {
                existing.SerialNumbersJson = null;
            }
            else if (dto.SerialNumbers != null)
            {
                existing.SerialNumbersJson = SerializeSerialNumbers(dto.SerialNumbers);
            }

            // Update active status if provided
            if (dto.IsActive.HasValue)
                existing.IsActive = dto.IsActive.Value;

            // Update variant fields if provided
            if (dto.VariantType.HasValue)
                existing.VariantType = dto.VariantType.Value;
            if (dto.BaseUnit != null)
                existing.BaseUnit = dto.BaseUnit;
            if (dto.HasVariants.HasValue)
                existing.HasVariants = dto.HasVariants.Value;

            // Update rental fields if provided
            if (dto.AlsoRental.HasValue)
                existing.AlsoRental = dto.AlsoRental.Value;
            if (dto.RentalRate.HasValue)
                existing.RentalRate = dto.RentalRate;
            if (dto.AlsoRental.HasValue && !dto.AlsoRental.Value)
                existing.RentalRate = null;

            // Update laundry fields if provided
            if (dto.AlsoLaundry.HasValue)
                existing.AlsoLaundry = dto.AlsoLaundry.Value;
            if (dto.LaundryRate.HasValue)
                existing.LaundryRate = dto.LaundryRate;
            if (dto.AlsoLaundry.HasValue && !dto.AlsoLaundry.Value)
                existing.LaundryRate = null;
            if (dto.Remarks != null)
                existing.Remarks = dto.Remarks;

            // Update image if new one is provided
            if (dto.Image != null)
            {
                // Delete old image if exists
                if (!string.IsNullOrEmpty(existing.ImageUrl))
                {
                    DeleteImageFile(existing.ImageUrl);
                }
                existing.ImageUrl = await SaveImageAsync(dto.Image);
            }

            await repository.UpdateAsync(existing);

            // Handle variant updates if provided
            if (dto.Variants != null && dto.Variants.Any())
            {
                var existingVariants = await _context.ItemVariants
                    .Where(v => v.ItemId == id)
                    .ToListAsync();
                var existingVariantNames = existingVariants.Select(v => v.Name).ToHashSet();
                var newVariantNames = dto.Variants.Select(v => v.Name).ToHashSet();

                // Delete variants that are no longer in the list
                var variantsToRemove = existingVariants
                    .Where(v => !newVariantNames.Contains(v.Name))
                    .ToList();

                if (variantsToRemove.Any())
                {
                    var variantIdsToRemove = variantsToRemove.Select(v => v.Id).ToList();

                    // Check which variants are referenced by transaction tables
                    var referencedVariantIds = new HashSet<int>();
                    referencedVariantIds.UnionWith(await _context.SalesItems.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.KotItems.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.PurchaseItems.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.SalesReturns.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.SalesReturnItems.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.PurchaseReturnItems.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.InventoryBatches.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.OpeningStocks.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.StockAdjustments.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.QuotationItems.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());
                    referencedVariantIds.UnionWith(await _context.PurchaseOrderItems.Where(x => x.VariantId.HasValue && variantIdsToRemove.Contains(x.VariantId.Value)).Select(x => x.VariantId!.Value).Distinct().ToListAsync());

                    // Soft-delete variants that are referenced by transactions
                    foreach (var variant in variantsToRemove.Where(v => referencedVariantIds.Contains(v.Id)))
                    {
                        variant.IsActive = false;
                    }

                    // Hard-delete variants that have no transaction references
                    var safeToDelete = variantsToRemove.Where(v => !referencedVariantIds.Contains(v.Id)).ToList();
                    if (safeToDelete.Any())
                    {
                        // Nullify FK in HeldCartItems (temporary data) before hard delete
                        var safeIds = safeToDelete.Select(v => v.Id).ToList();
                        var heldCartRefs = await _context.HeldCartItems
                            .Where(hci => hci.VariantId.HasValue && safeIds.Contains(hci.VariantId.Value))
                            .ToListAsync();
                        foreach (var cartItem in heldCartRefs)
                        {
                            cartItem.VariantId = null;
                        }
                        _context.ItemVariants.RemoveRange(safeToDelete);
                    }
                }

                // Add or update variants
                foreach (var variantDto in dto.Variants)
                {
                    var existingVariant = existingVariants.FirstOrDefault(v => v.Name == variantDto.Name);
                    if (existingVariant != null)
                    {
                        // Update existing variant
                        existingVariant.Multiplier = variantDto.Multiplier;
                        existingVariant.Price = variantDto.Price;
                        existingVariant.MRP = variantDto.MRP;
                        existingVariant.SaleRate = variantDto.SaleRate;
                        existingVariant.PurchaseRate = variantDto.PurchaseRate;
                        existingVariant.Tax = variantDto.Tax ?? existing.Tax;
                        existingVariant.Stock = variantDto.Stock;
                        existingVariant.Barcode = variantDto.Barcode;
                        existingVariant.SortOrder = variantDto.SortOrder;
                        existingVariant.RentalRate = variantDto.RentalRate;
                        existingVariant.LaundryRate = variantDto.LaundryRate;
                    }
                    else
                    {
                        // Add new variant
                        var newVariant = new ItemVariant
                        {
                            ItemId = id,
                            Name = variantDto.Name,
                            Multiplier = variantDto.Multiplier,
                            Price = variantDto.Price,
                            MRP = variantDto.MRP,
                            SaleRate = variantDto.SaleRate,
                            PurchaseRate = variantDto.PurchaseRate,
                            Tax = variantDto.Tax ?? existing.Tax,
                            Stock = variantDto.Stock,
                            Barcode = variantDto.Barcode,
                            SortOrder = variantDto.SortOrder,
                            IsActive = true,
                            RentalRate = variantDto.RentalRate,
                            LaundryRate = variantDto.LaundryRate
                        };
                        _context.ItemVariants.Add(newVariant);
                    }
                }
                await _context.SaveChangesAsync();
            }

            _categoryService.InvalidateCache();
            return true;
        }

        private async Task<string> SaveImageAsync(IFormFile image)
        {
            var uploadsFolder = Path.Combine(webHostEnvironment.WebRootPath, "uploads", "items");
            Directory.CreateDirectory(uploadsFolder);

            var uniqueFileName = $"{Guid.NewGuid()}_{image.FileName}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await image.CopyToAsync(fileStream);
            }

            return $"/uploads/items/{uniqueFileName}";
        }

        private void DeleteImageFile(string imageUrl)
        {
            try
            {
                var fileName = imageUrl.Replace("/uploads/items/", "");
                var filePath = Path.Combine(webHostEnvironment.WebRootPath, "uploads", "items", fileName);
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch
            {
                // Silently fail if file deletion fails
            }
        }

        private async Task<string> GenerateItemCodeAsync()
        {
            var allItems = await repository.GetAllAsync();
            var itemCount = allItems.Count();
            var nextNumber = itemCount + 1;
            
            string newCode;
            do
            {
                newCode = nextNumber.ToString();
                var existing = await repository.GetByCodeAsync(newCode);
                if (existing == null) break;
                nextNumber++;
            } while (true);

            return newCode;
        }

        public async Task<ItemStockMovementHistoryDto?> GetStockMovementHistoryAsync(int itemId, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var item = await repository.GetByIdAsync(itemId);
            if (item == null) return null;

            var movements = new List<StockMovementEntryDto>();

            // Date range boundaries
            var fromDateStart = fromDate?.Date;
            var toDateEnd = toDate?.Date.AddDays(1).AddTicks(-1);

            // Get opening stock entries for this item
            var openingStockQuery = _context.OpeningStocks
                .Where(os => os.ItemId == itemId)
                .AsQueryable();
            if (fromDateStart.HasValue)
                openingStockQuery = openingStockQuery.Where(os => os.OpeningDate >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                openingStockQuery = openingStockQuery.Where(os => os.OpeningDate <= toDateEnd.Value);
            var openingStocks = await openingStockQuery.ToListAsync();

            foreach (var os in openingStocks)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Opening Stock",
                    ReferenceNumber = "Opening",
                    ReferenceId = os.Id,
                    QuantityMoved = os.Quantity,
                    Rate = os.Cost,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    TotalAmount = os.Cost * os.Quantity,
                    MovementDate = os.OpeningDate,
                    PartyName = string.Empty,
                    Remarks = null
                });
            }

            // Get all purchase entries for this item
            var purchaseQuery = _context.PurchaseItems
                .Where(pi => pi.ItemId == itemId)
                .Join(_context.PurchaseHeaders,
                    pi => pi.PurchaseId,
                    ph => ph.PurchaseId,
                    (pi, ph) => new { PurchaseItem = pi, PurchaseHeader = ph })
                .GroupJoin(_context.Vendors,
                    x => x.PurchaseHeader.VendorId,
                    v => v.Id,
                    (x, vendors) => new { x.PurchaseItem, x.PurchaseHeader, Vendor = vendors.FirstOrDefault() });
            if (fromDateStart.HasValue)
                purchaseQuery = purchaseQuery.Where(x => x.PurchaseHeader.InvoiceDate >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                purchaseQuery = purchaseQuery.Where(x => x.PurchaseHeader.InvoiceDate <= toDateEnd.Value);
            var purchases = purchaseQuery.ToList();

            foreach (var p in purchases)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Purchase",
                    ReferenceNumber = p.PurchaseHeader.InvoiceNumber,
                    ReferenceId = p.PurchaseHeader.PurchaseId,
                    QuantityMoved = p.PurchaseItem.Quantity,
                    Rate = p.PurchaseItem.Rate,
                    TaxPercent = p.PurchaseItem.TaxPercent,
                    TaxAmount = p.PurchaseItem.TaxAmount,
                    TotalAmount = p.PurchaseItem.LineTotal,
                    MovementDate = p.PurchaseHeader.InvoiceDate,
                    PartyName = p.Vendor?.VendorName ?? string.Empty,
                    Remarks = p.PurchaseHeader.Remarks
                });
            }

            // Get all purchase returns for this item
            var purchaseReturnQuery = _context.PurchaseReturnItems
                .Where(pri => pri.ItemId == itemId)
                .Join(_context.PurchaseReturns,
                    pri => pri.PurchaseReturnId,
                    pr => pr.PurchaseReturnId,
                    (pri, pr) => new { PurchaseReturnItem = pri, PurchaseReturn = pr })
                .Join(_context.Vendors,
                    pr => pr.PurchaseReturn.VendorId,
                    v => v.Id,
                    (pr, v) => new { pr.PurchaseReturnItem, pr.PurchaseReturn, Vendor = v });
            if (fromDateStart.HasValue)
                purchaseReturnQuery = purchaseReturnQuery.Where(x => x.PurchaseReturn.ReturnDate >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                purchaseReturnQuery = purchaseReturnQuery.Where(x => x.PurchaseReturn.ReturnDate <= toDateEnd.Value);
            var purchaseReturns = purchaseReturnQuery.ToList();

            foreach (var pr in purchaseReturns)
            {
                // Compute tax amount if stored as 0 but tax percent exists (legacy data fix)
                var prTaxAmount = pr.PurchaseReturnItem.TaxAmount;
                if (prTaxAmount == 0m && pr.PurchaseReturnItem.TaxPercent > 0m && pr.PurchaseReturnItem.LineTotal > 0m)
                {
                    prTaxAmount = Math.Round(pr.PurchaseReturnItem.LineTotal * pr.PurchaseReturnItem.TaxPercent / (100m + pr.PurchaseReturnItem.TaxPercent), 2);
                }

                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Purchase Return",
                    ReferenceNumber = pr.PurchaseReturn.ReturnNumber,
                    ReferenceId = pr.PurchaseReturn.PurchaseReturnId,
                    QuantityMoved = -pr.PurchaseReturnItem.Quantity, // Negative for return
                    Rate = pr.PurchaseReturnItem.Rate,
                    TaxPercent = pr.PurchaseReturnItem.TaxPercent,
                    TaxAmount = prTaxAmount,
                    TotalAmount = -pr.PurchaseReturnItem.LineTotal,
                    MovementDate = pr.PurchaseReturn.ReturnDate,
                    PartyName = pr.Vendor?.VendorName ?? string.Empty,
                    Remarks = pr.PurchaseReturn.Remarks
                });
            }

            // Get all sales entries for this item
            var salesQuery = _context.SalesItems
                .Where(si => si.ItemId == itemId)
                .Include(si => si.SalesHeader)
                .AsQueryable();
            if (fromDateStart.HasValue)
                salesQuery = salesQuery.Where(si => (si.SalesHeader!.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                salesQuery = salesQuery.Where(si => (si.SalesHeader!.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= toDateEnd.Value);
            var sales = await salesQuery.ToListAsync();

            // Get customer names for sales
            var customerIds = sales.Where(s => s.SalesHeader?.CustomerId != null).Select(s => s.SalesHeader!.CustomerId!.Value).Distinct().ToList();
            var customers = await _context.Customers.Where(c => customerIds.Contains(c.Id)).ToDictionaryAsync(c => c.Id, c => c.Name);

            foreach (var s in sales)
            {
                var customerName = "Walk-in Customer";
                if (s.SalesHeader?.CustomerId != null && customers.TryGetValue(s.SalesHeader.CustomerId.Value, out var name))
                {
                    customerName = name ?? "Walk-in Customer";
                }

                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Sale",
                    ReferenceNumber = s.SalesHeader?.BillNo ?? string.Empty,
                    ReferenceId = s.SalesHeaderId,
                    QuantityMoved = -s.Quantity, // Negative for sales (stock out)
                    Rate = s.Rate,
                    TaxPercent = s.TaxPercent,
                    TaxAmount = s.Tax,
                    TotalAmount = s.Amount,
                    MovementDate = s.SalesHeader?.BillDates ?? s.SalesHeader?.InvoiceDate ?? s.SalesHeader?.CreatedAt ?? DateTime.MinValue,
                    PartyName = customerName,
                    Remarks = null
                });
            }

            // Get all sales returns for this item
            var salesReturnQuery = _context.SalesReturnItems
                .Where(sri => sri.ItemId == itemId)
                .Include(sri => sri.SalesReturnHeader)
                    .ThenInclude(srh => srh!.Customer)
                .AsQueryable();
            if (fromDateStart.HasValue)
                salesReturnQuery = salesReturnQuery.Where(sri => sri.SalesReturnHeader!.ReturnDate >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                salesReturnQuery = salesReturnQuery.Where(sri => sri.SalesReturnHeader!.ReturnDate <= toDateEnd.Value);
            var salesReturns = await salesReturnQuery.ToListAsync();

            foreach (var sr in salesReturns)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Sales Return",
                    ReferenceNumber = sr.SalesReturnHeader?.ReturnNumber ?? string.Empty,
                    ReferenceId = sr.SalesReturnHeaderId,
                    QuantityMoved = sr.Quantity, // Positive for sales return (stock in)
                    Rate = sr.Rate,
                    TaxPercent = 0, // Sales return items may not have tax percent stored
                    TaxAmount = sr.Tax,
                    TotalAmount = sr.Amount,
                    MovementDate = sr.SalesReturnHeader?.ReturnDate ?? DateTime.MinValue,
                    PartyName = sr.SalesReturnHeader?.Customer?.Name ?? "Walk-in Customer",
                    Remarks = null
                });
            }

            // Get all stock adjustments for this item
            var stockAdjQuery = _context.StockAdjustments
                .Where(sa => sa.ItemId == itemId)
                .AsQueryable();
            if (fromDateStart.HasValue)
                stockAdjQuery = stockAdjQuery.Where(sa => sa.AdjustmentDate >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                stockAdjQuery = stockAdjQuery.Where(sa => sa.AdjustmentDate <= toDateEnd.Value);
            var stockAdjustments = await stockAdjQuery.ToListAsync();

            foreach (var sa in stockAdjustments)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Stock Adjustment",
                    ReferenceNumber = sa.StockAdjustmentCode ?? "ADJ",
                    ReferenceId = sa.Id,
                    QuantityMoved = sa.Difference,
                    Rate = 0,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    TotalAmount = 0,
                    MovementDate = sa.AdjustmentDate,
                    PartyName = string.Empty,
                    Remarks = sa.Reason
                });
            }

            // Get all recipe consumption entries for this item (raw material used in recipes)
            var recipeConsumptionQuery = _context.RecipeConsumptionLogs
                .Where(rc => rc.RawItemId == itemId)
                .AsQueryable();
            if (fromDateStart.HasValue)
                recipeConsumptionQuery = recipeConsumptionQuery.Where(rc => rc.ConsumedAt >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                recipeConsumptionQuery = recipeConsumptionQuery.Where(rc => rc.ConsumedAt <= toDateEnd.Value);
            var recipeConsumptions = await recipeConsumptionQuery
                .Include(rc => rc.SoldItem)
                .ToListAsync();

            foreach (var rc in recipeConsumptions)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Recipe Consumption",
                    ReferenceNumber = rc.BillNo ?? "",
                    ReferenceId = rc.SalesHeaderId ?? 0,
                    QuantityMoved = -rc.QuantityDeducted,
                    Rate = 0,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    TotalAmount = 0,
                    MovementDate = rc.ConsumedAt,
                    PartyName = rc.SoldItem?.ItemName ?? "",
                    Remarks = $"Used in {rc.SoldItem?.ItemName ?? "item"}"
                });
            }

            // Get all delivery note entries for this item (stock out to customer)
            var deliveryNoteQuery = _context.DeliveryNoteItems
                .Where(dni => dni.ItemId == itemId)
                .Include(dni => dni.DeliveryNote)
                    .ThenInclude(dn => dn.Customer)
                .AsQueryable();
            if (fromDateStart.HasValue)
                deliveryNoteQuery = deliveryNoteQuery.Where(dni => dni.DeliveryNote.Date >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                deliveryNoteQuery = deliveryNoteQuery.Where(dni => dni.DeliveryNote.Date <= toDateEnd.Value);
            var deliveryNotes = await deliveryNoteQuery.ToListAsync();

            foreach (var dn in deliveryNotes)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Delivery Note",
                    ReferenceNumber = dn.DeliveryNote?.DeliveryNoteID ?? "",
                    ReferenceId = dn.DeliveryNoteId,
                    QuantityMoved = -(decimal)dn.Quantity,
                    Rate = 0,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    TotalAmount = 0,
                    MovementDate = dn.DeliveryNote?.Date ?? DateTime.MinValue,
                    PartyName = dn.DeliveryNote?.Customer?.Name ?? "",
                    Remarks = dn.DeliveryNote?.Remarks
                });
            }

            // Get all wastage/expiry note entries for this item (DeliveryItemNote)
            var wastageQuery = _context.DeliveryItemNoteItems
                .Where(wni => wni.ItemId == itemId)
                .Include(wni => wni.DeliveryItemNote)
                .AsQueryable();
            if (fromDateStart.HasValue)
                wastageQuery = wastageQuery.Where(wni => wni.DeliveryItemNote!.Date >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                wastageQuery = wastageQuery.Where(wni => wni.DeliveryItemNote!.Date <= toDateEnd.Value);
            var wastageItems = await wastageQuery.ToListAsync();

            foreach (var wn in wastageItems)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Delivery Note",
                    ReferenceNumber = wn.DeliveryItemNote?.DINNumber ?? "",
                    ReferenceId = wn.DeliveryItemNoteId,
                    QuantityMoved = -wn.WastageQty,
                    Rate = 0,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    TotalAmount = 0,
                    MovementDate = wn.DeliveryItemNote?.Date ?? DateTime.MinValue,
                    PartyName = wn.DeliveryItemNote?.Reason ?? "Expired",
                    Remarks = wn.DeliveryItemNote?.Reference
                });
            }

            // Get all receipt note entries for this item (stock in)
            var receiptNoteQuery = _context.ReceiptNoteItems
                .Where(rni => rni.ItemId == itemId)
                .Include(rni => rni.ReceiptNote)
                .AsQueryable();
            if (fromDateStart.HasValue)
                receiptNoteQuery = receiptNoteQuery.Where(rni => rni.ReceiptNote!.Date >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                receiptNoteQuery = receiptNoteQuery.Where(rni => rni.ReceiptNote!.Date <= toDateEnd.Value);
            var receiptNoteItems = await receiptNoteQuery.ToListAsync();

            foreach (var rn in receiptNoteItems)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Receipt Note",
                    ReferenceNumber = rn.ReceiptNote?.RNNumber ?? "",
                    ReferenceId = rn.ReceiptNoteId,
                    QuantityMoved = rn.ReceiptQty,
                    Rate = 0,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    TotalAmount = 0,
                    MovementDate = rn.ReceiptNote?.Date ?? DateTime.MinValue,
                    PartyName = rn.ReceiptNote?.Reason ?? "",
                    Remarks = rn.ReceiptNote?.Reference
                });
            }

            // Get all production final product entries for this item (stock in from production)
            var productionInQuery = _context.ProductionFinalProductItems
                .Where(fp => fp.ItemId == itemId)
                .Include(fp => fp.ProductionEntry)
                .AsQueryable();
            if (fromDateStart.HasValue)
                productionInQuery = productionInQuery.Where(fp => fp.ProductionEntry!.Date >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                productionInQuery = productionInQuery.Where(fp => fp.ProductionEntry!.Date <= toDateEnd.Value);
            var productionInItems = await productionInQuery.ToListAsync();

            foreach (var pi in productionInItems)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Production In",
                    ReferenceNumber = pi.ProductionEntry?.PENumber ?? "",
                    ReferenceId = pi.ProductionEntryId,
                    QuantityMoved = pi.Qty,
                    Rate = pi.PurchaseRate,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    TotalAmount = pi.Qty * pi.PurchaseRate,
                    MovementDate = pi.ProductionEntry?.CreatedAt ?? pi.ProductionEntry?.Date ?? DateTime.MinValue,
                    PartyName = "",
                    Remarks = pi.ProductionEntry?.Reference
                });
            }

            // Get all production raw material entries for this item (stock out from production)
            var productionOutQuery = _context.ProductionRawMaterialItems
                .Where(rm => rm.ItemId == itemId)
                .Include(rm => rm.ProductionEntry)
                .AsQueryable();
            if (fromDateStart.HasValue)
                productionOutQuery = productionOutQuery.Where(rm => rm.ProductionEntry!.Date >= fromDateStart.Value);
            if (toDateEnd.HasValue)
                productionOutQuery = productionOutQuery.Where(rm => rm.ProductionEntry!.Date <= toDateEnd.Value);
            var productionOutItems = await productionOutQuery.ToListAsync();

            foreach (var po in productionOutItems)
            {
                movements.Add(new StockMovementEntryDto
                {
                    MovementType = "Production Out",
                    ReferenceNumber = po.ProductionEntry?.PENumber ?? "",
                    ReferenceId = po.ProductionEntryId,
                    QuantityMoved = -po.Qty,
                    Rate = po.PurchaseRate,
                    TaxPercent = 0,
                    TaxAmount = 0,
                    TotalAmount = po.Qty * po.PurchaseRate,
                    MovementDate = po.ProductionEntry?.CreatedAt ?? po.ProductionEntry?.Date ?? DateTime.MinValue,
                    PartyName = "",
                    Remarks = po.ProductionEntry?.Reference
                });
            }

            // Sort by date (oldest first)
            movements = movements.OrderBy(m => m.MovementDate).ToList();

            // Calculate opening balance before the date range
            // openingBalance = currentStock - sum of ALL movements from fromDate onwards (not just filtered ones)
            // For filtered views, we derive what stock was before fromDate
            decimal openingBalance = 0m;
            if (fromDateStart.HasValue)
            {
                // Sum of all movements in the result set represents changes within the range
                // Opening balance = currentStock - sum of movements from fromDate to now
                // We need to get ALL movements from fromDate to now (not just to toDate)
                var allMovementsFromDate = movements.Sum(m => m.QuantityMoved);
                
                // But movements list is filtered by toDate too, so we need the full picture
                // Simpler: openingBalance = currentStock - (sum of all movements ever)
                // Actually the simplest correct approach:
                // openingBalance = currentStock - sum(movements from fromDate onwards across ALL tables)
                
                // Get sum of all movements from fromDate onwards
                var fromDateMovementsSum = 0m;
                
                fromDateMovementsSum += await _context.OpeningStocks
                    .Where(os => os.ItemId == itemId && os.OpeningDate >= fromDateStart.Value)
                    .SumAsync(os => (decimal?)os.Quantity) ?? 0m;
                
                fromDateMovementsSum += await _context.PurchaseItems
                    .Where(pi => pi.ItemId == itemId && pi.PurchaseHeader != null && pi.PurchaseHeader.InvoiceDate >= fromDateStart.Value)
                    .SumAsync(pi => (decimal?)pi.Quantity) ?? 0m;
                
                fromDateMovementsSum -= await _context.PurchaseReturnItems
                    .Where(pri => pri.ItemId == itemId && pri.PurchaseReturn != null && pri.PurchaseReturn.ReturnDate >= fromDateStart.Value)
                    .SumAsync(pri => (decimal?)pri.Quantity) ?? 0m;
                
                fromDateMovementsSum -= await _context.SalesItems
                    .Where(si => si.ItemId == itemId && si.SalesHeader != null && (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= fromDateStart.Value)
                    .SumAsync(si => (decimal?)si.Quantity) ?? 0m;
                
                fromDateMovementsSum += await _context.SalesReturnItems
                    .Where(sri => sri.ItemId == itemId && sri.SalesReturnHeader != null && sri.SalesReturnHeader.ReturnDate >= fromDateStart.Value)
                    .SumAsync(sri => (decimal?)sri.Quantity) ?? 0m;
                
                fromDateMovementsSum += await _context.StockAdjustments
                    .Where(sa => sa.ItemId == itemId && sa.AdjustmentDate >= fromDateStart.Value)
                    .SumAsync(sa => (decimal?)sa.Difference) ?? 0m;
                
                fromDateMovementsSum -= await _context.RecipeConsumptionLogs
                    .Where(rc => rc.RawItemId == itemId && rc.ConsumedAt >= fromDateStart.Value)
                    .SumAsync(rc => (decimal?)rc.QuantityDeducted) ?? 0m;

                fromDateMovementsSum -= await _context.DeliveryItemNoteItems
                    .Where(wni => wni.ItemId == itemId && wni.DeliveryItemNote!.Date >= fromDateStart.Value)
                    .SumAsync(wni => (decimal?)wni.WastageQty) ?? 0m;

                fromDateMovementsSum += await _context.ReceiptNoteItems
                    .Where(rni => rni.ItemId == itemId && rni.ReceiptNote!.Date >= fromDateStart.Value)
                    .SumAsync(rni => (decimal?)rni.ReceiptQty) ?? 0m;

                fromDateMovementsSum += await _context.ProductionFinalProductItems
                    .Where(fp => fp.ItemId == itemId && fp.ProductionEntry!.Date >= fromDateStart.Value)
                    .SumAsync(fp => (decimal?)fp.Qty) ?? 0m;

                fromDateMovementsSum -= await _context.ProductionRawMaterialItems
                    .Where(rm => rm.ItemId == itemId && rm.ProductionEntry!.Date >= fromDateStart.Value)
                    .SumAsync(rm => (decimal?)rm.Qty) ?? 0m;

                openingBalance = item.Stock - fromDateMovementsSum;
            }

            // Calculate cumulative stock after each movement
            decimal cumulativeStock = openingBalance;
            foreach (var movement in movements)
            {
                cumulativeStock += movement.QuantityMoved;
                movement.StockAfterMovement = cumulativeStock;
            }

            return new ItemStockMovementHistoryDto
            {
                ItemId = item.Id,
                ItemCode = item.ItemCode,
                ItemName = item.ItemName,
                CurrentStock = item.Stock,
                Movements = movements
            };
        }

        // ============================================
        // VARIANT METHODS
        // ============================================

        /// <summary>
        /// Get all variants for an item
        /// </summary>
        public async Task<IEnumerable<ItemVariantDto>> GetVariantsAsync(int itemId)
        {
            var variants = await _context.ItemVariants
                .Where(v => v.ItemId == itemId && v.IsActive)
                .OrderBy(v => v.SortOrder)
                .ThenBy(v => v.Name)
                .ToListAsync();

            var item = await repository.GetByIdAsync(itemId);

            return variants.Select(v => new ItemVariantDto
            {
                Id = v.Id,
                ItemId = v.ItemId,
                Name = v.Name,
                Multiplier = v.Multiplier,
                Price = v.Price,
                MRP = v.MRP,
                SaleRate = v.SaleRate,
                PurchaseRate = v.PurchaseRate,
                Tax = v.Tax,
                CalculatedPrice = v.Price ?? (item?.SalesRate ?? 0) * v.Multiplier,
                Stock = v.Stock,
                Barcode = v.Barcode,
                SortOrder = v.SortOrder,
                IsActive = v.IsActive,
                SerialNumberAvailable = item?.SerialNumberAvailable ?? false,
                SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson)
            });
        }

        /// <summary>
        /// Add a variant to an item
        /// </summary>
        public async Task<ItemVariantDto> AddVariantAsync(CreateItemVariantDto dto)
        {
            var item = await repository.GetByIdAsync(dto.ItemId);
            if (item == null)
                throw new ArgumentException("Item not found", nameof(dto.ItemId));

            if (!item.HasVariants)
                throw new InvalidOperationException("This item does not support variants. Enable variants first.");

            var variant = new ItemVariant
            {
                ItemId = dto.ItemId,
                Name = dto.Name,
                Multiplier = dto.Multiplier,
                Price = dto.Price,
                MRP = dto.MRP,
                SaleRate = dto.SaleRate,
                PurchaseRate = dto.PurchaseRate,
                Tax = dto.Tax ?? item.Tax,
                Stock = dto.Stock,
                Barcode = dto.Barcode,
                SortOrder = dto.SortOrder,
                IsActive = true,
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = item.BranchId
            };

            _context.ItemVariants.Add(variant);
            await _context.SaveChangesAsync();

            return new ItemVariantDto
            {
                Id = variant.Id,
                ItemId = variant.ItemId,
                Name = variant.Name,
                Multiplier = variant.Multiplier,
                Price = variant.Price,
                MRP = variant.MRP,
                SaleRate = variant.SaleRate,
                PurchaseRate = variant.PurchaseRate,
                Tax = variant.Tax,
                CalculatedPrice = variant.Price ?? item.SalesRate * variant.Multiplier,
                Stock = variant.Stock,
                Barcode = variant.Barcode,
                SortOrder = variant.SortOrder,
                IsActive = variant.IsActive,
                SerialNumberAvailable = item.SerialNumberAvailable,
                SerialNumbers = DeserializeSerialNumbers(variant.SerialNumbersJson)
            };
        }

        /// <summary>
        /// Update a variant
        /// </summary>
        public async Task<bool> UpdateVariantAsync(int variantId, UpdateItemVariantDto dto)
        {
            var variant = await _context.ItemVariants.FindAsync(variantId);
            if (variant == null)
                return false;

            variant.Name = dto.Name;
            variant.Multiplier = dto.Multiplier;
            variant.Price = dto.Price;
            variant.MRP = dto.MRP;
            variant.SaleRate = dto.SaleRate;
            variant.PurchaseRate = dto.PurchaseRate;
            variant.Tax = dto.Tax;
            variant.Stock = dto.Stock;
            variant.Barcode = dto.Barcode;
            variant.SortOrder = dto.SortOrder;
            variant.IsActive = dto.IsActive;

            await _context.SaveChangesAsync();
            return true;
        }

        /// <summary>
        /// Delete a variant
        /// </summary>
        public async Task<bool> DeleteVariantAsync(int variantId)
        {
            var variant = await _context.ItemVariants.FindAsync(variantId);
            if (variant == null)
                return false;

            // Check if variant is referenced by any transaction table
            var isReferenced =
                await _context.SalesItems.AnyAsync(x => x.VariantId == variantId) ||
                await _context.KotItems.AnyAsync(x => x.VariantId == variantId) ||
                await _context.PurchaseItems.AnyAsync(x => x.VariantId == variantId) ||
                await _context.SalesReturns.AnyAsync(x => x.VariantId == variantId) ||
                await _context.SalesReturnItems.AnyAsync(x => x.VariantId == variantId) ||
                await _context.PurchaseReturnItems.AnyAsync(x => x.VariantId == variantId) ||
                await _context.InventoryBatches.AnyAsync(x => x.VariantId == variantId) ||
                await _context.OpeningStocks.AnyAsync(x => x.VariantId == variantId) ||
                await _context.StockAdjustments.AnyAsync(x => x.VariantId == variantId) ||
                await _context.QuotationItems.AnyAsync(x => x.VariantId == variantId) ||
                await _context.PurchaseOrderItems.AnyAsync(x => x.VariantId == variantId);

            if (isReferenced)
            {
                // Soft-delete: variant is used in transactions
                variant.IsActive = false;
            }
            else
            {
                // Nullify FK in HeldCartItems before hard delete
                var heldCartRefs = await _context.HeldCartItems
                    .Where(hci => hci.VariantId == variantId)
                    .ToListAsync();
                foreach (var cartItem in heldCartRefs)
                {
                    cartItem.VariantId = null;
                }
                _context.ItemVariants.Remove(variant);
            }

            await _context.SaveChangesAsync();
            return true;
        }

        /// <summary>
        /// Get item with variants by ID
        /// </summary>
        public async Task<ItemDto?> GetByIdWithVariantsAsync(int id)
        {
            var item = await _context.Items
                .Include(i => i.Category)
                .Include(i => i.Manufacturer)
                .Include(i => i.Variants)
                .Include(i => i.AdditionalBarcodes)
                .FirstOrDefaultAsync(i => i.Id == id);

            if (item == null)
                return null;

            var purchaseGstType = item.PurchaseInclusive ? "Inclusive" : "Exclusive";
            var saleGstType = item.SalesInclusive ? "Inclusive" : "Exclusive";
            var gstRates = CalculateGstRatesAndCost(item.PurchaseRate, item.SalesRate, item.Tax, purchaseGstType, saleGstType);

            var dto = new ItemDto
            {
                Id = item.Id,
                ItemCode = item.ItemCode,
                Barcode = item.Barcode,
                ItemName = item.ItemName,
                CategoryId = item.CategoryId,
                CategoryName = item.Category?.CategoryName,
                ItemClass = item.ItemClass,
                PurchaseRate = item.PurchaseRate,
                SalesRate = item.SalesRate,
                MRP = item.MRP,
                Cost = gstRates.cost,
                Stock = item.Stock,
                Tax = item.Tax,
                SaleGstType = saleGstType,
                PurchaseGstType = purchaseGstType,
                HSNCode = item.HSNCode,
                RegionalName = item.RegionalName,
                ManufacturerId = item.ManufacturerId,
                ManufacturerName = item.Manufacturer?.Name,
                SalesInclusive = item.SalesInclusive,
                PurchaseInclusive = item.PurchaseInclusive,
                Unit = item.Unit,
                NetWeight = item.NetWeight,
                Rack = item.Rack,
                GstInPurchaseRate = gstRates.gstInPurchaseRate,
                GstInSalesRate = gstRates.gstInSalesRate,
                ImageUrl = item.ImageUrl,
                BranchId = item.BranchId,
                SerialNumberAvailable = item.SerialNumberAvailable,
                SerialNumbers = item.HasVariants ? null : DeserializeSerialNumbers(item.SerialNumbersJson),
                // Variant fields
                VariantType = item.VariantType,
                BaseUnit = item.BaseUnit,
                HasVariants = item.HasVariants,
                Variants = item.Variants?.Where(v => v.IsActive).Select(v => new ItemVariantDto
                {
                    Id = v.Id,
                    ItemId = v.ItemId,
                    Name = v.Name,
                    Multiplier = v.Multiplier,
                    Price = v.Price,
                    CalculatedPrice = v.Price ?? item.SalesRate * v.Multiplier,
                    Stock = v.Stock,
                    Barcode = v.Barcode,
                    SortOrder = v.SortOrder,
                    IsActive = v.IsActive,
                    SerialNumberAvailable = item.SerialNumberAvailable,
                    SerialNumbers = DeserializeSerialNumbers(v.SerialNumbersJson)
                }).OrderBy(v => v.SortOrder).ThenBy(v => v.Name).ToList(),
                AdditionalBarcodes = item.AdditionalBarcodes?.Select(ab => new AdditionalBarcodeDto
                {
                    Id = ab.Id,
                    ItemId = ab.ItemId,
                    Barcode = ab.Barcode
                }).ToList()
            };

            return dto;
        }

        /// <summary>
        /// Decrease stock for variant sale
        /// For Qty variants: deduct from parent item stock (quantity × multiplier)
        /// For Feature variants: deduct from variant stock
        /// </summary>
        public async Task DecreaseVariantStockAsync(int itemId, int? variantId, decimal quantity, decimal multiplier)
        {
            var item = await repository.GetByIdAsync(itemId);
            if (item == null)
                throw new ArgumentException("Item not found", nameof(itemId));

            if (!item.HasVariants || item.VariantType == Domain.Enums.VariantType.None)
            {
                // Simple item - just deduct quantity
                if (item.Stock < quantity)
                    throw new InvalidOperationException("Insufficient stock");
                item.Stock -= quantity;
                await repository.UpdateAsync(item);
            }
            else if (item.VariantType == Domain.Enums.VariantType.Qty)
            {
                // Qty variant - deduct from parent item stock (quantity × multiplier)
                decimal deductAmount = quantity * multiplier;
                if (item.Stock < deductAmount)
                    throw new InvalidOperationException($"Insufficient stock. Need {deductAmount} {item.BaseUnit ?? "units"}, have {item.Stock}");
                item.Stock -= deductAmount;
                await repository.UpdateAsync(item);
            }
            else if (item.VariantType == Domain.Enums.VariantType.Feature)
            {
                // Feature variant - deduct from variant's own stock
                if (!variantId.HasValue)
                    throw new ArgumentException("Variant ID is required for Feature variants", nameof(variantId));

                var variant = await _context.ItemVariants.FindAsync(variantId.Value);
                if (variant == null)
                    throw new ArgumentException("Variant not found", nameof(variantId));

                if (variant.Stock < quantity)
                    throw new InvalidOperationException($"Insufficient stock for {variant.Name}. Need {quantity}, have {variant.Stock}");

                variant.Stock -= quantity;
                await _context.SaveChangesAsync();
            }
        }

        /// <summary>
        /// Bulk import items from an Excel file.
        /// Columns: Item Code, Item Name, Hsncode, Barcode, Regional Name, MainCategory, SubCategory,
        ///          Manufacturer, ROL, Rack, Unit, Alt Unit, Conv.Factor, PRate, SRate, MRP,
        ///          Quantity, GST %, PR TaxIncl, SL TaxIncl, Expiry, Expiry Date, Remarks
        /// </summary>
        public async Task<BulkImportResultDto> BulkImportAsync(byte[] fileBytes, List<int> branchIds)
        {
            var result = new BulkImportResultDto();
            var details = new List<BulkImportRowDetail>();
            var storeId = _tenantService.GetCurrentStoreId();

            if (branchIds == null || branchIds.Count == 0)
                throw new ArgumentException("At least one BranchId must be provided");

            using var stream = new MemoryStream(fileBytes);
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheets.First();

            var lastRow = worksheet.LastRowUsed()?.RowNumber() ?? 0;
            result.TotalRows = lastRow - 1; // Exclude header row

            // Cache lookups to avoid repeated DB calls
            var categoryCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var manufacturerCache = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
            var processedItemCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var processedItemNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var processedBarcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Pre-load default category
            var defaultCategory = await categoryRepository.GetByNameAsync("Default");
            var defaultCategoryId = defaultCategory?.Id ?? 0;

            // Pre-load existing item codes, names, and barcodes for target branches to avoid N+1 queries
            var existingItems = await _context.Items
                .Where(i => i.StoreId == storeId && branchIds.Contains(i.BranchId ?? 0))
                .Select(i => new { i.ItemCode, i.ItemName, i.Barcode })
                .ToListAsync();

            var existingCodes = new HashSet<string>(
                existingItems.Select(i => i.ItemCode).Where(c => c != null),
                StringComparer.OrdinalIgnoreCase);
            var existingNames = new HashSet<string>(
                existingItems.Select(i => i.ItemName).Where(n => n != null),
                StringComparer.OrdinalIgnoreCase);
            var existingBarcodes = new HashSet<string>(
                existingItems.Where(i => !string.IsNullOrEmpty(i.Barcode)).Select(i => i.Barcode!),
                StringComparer.OrdinalIgnoreCase);

            // ============================================================
            // PHASE 1: Parse all rows, validate, resolve categories/manufacturers
            // (Only categories/manufacturers need individual saves for auto-create)
            // ============================================================
            var validRows = new List<(BulkImportRowDetail detail, string itemCode, string itemName,
                string? barcode, string? hsnCode, string? regionalName, string? unit, string? rack,
                int categoryId, int? manufacturerId,
                decimal purchaseRate, decimal salesRate, decimal mrp, decimal stock, decimal tax,
                bool purchaseInclusive, bool salesInclusive)>();

            // Pre-compute next auto-generated item code number
            var allItemCount = await _context.Items.Where(i => i.StoreId == storeId).CountAsync();
            var nextAutoCodeNumber = allItemCount + 1;

            for (int row = 2; row <= lastRow; row++)
            {
                var rowDetail = new BulkImportRowDetail { Row = row };

                try
                {
                    // Read Excel columns
                    var itemCode = worksheet.Cell(row, 1).GetString().Trim();
                    var itemName = worksheet.Cell(row, 2).GetString().Trim();
                    var hsnCode = worksheet.Cell(row, 3).GetString().Trim();
                    var barcode = worksheet.Cell(row, 4).GetString().Trim();
                    var regionalName = worksheet.Cell(row, 5).GetString().Trim();
                    var categoryName = worksheet.Cell(row, 6).GetString().Trim();
                    // Column 7 = SubCategory (ignored)
                    var manufacturerName = worksheet.Cell(row, 8).GetString().Trim();
                    var rolStr = worksheet.Cell(row, 9).GetString().Trim();
                    var rack = worksheet.Cell(row, 10).GetString().Trim();
                    var unit = worksheet.Cell(row, 11).GetString().Trim();
                    // Column 12 = Alt Unit (ignored — not in model)
                    // Column 13 = Conv.Factor (ignored — not in model)
                    var purchaseRateStr = worksheet.Cell(row, 14).GetString().Trim();
                    var salesRateStr = worksheet.Cell(row, 15).GetString().Trim();
                    var mrpStr = worksheet.Cell(row, 16).GetString().Trim();
                    var quantityStr = worksheet.Cell(row, 17).GetString().Trim();
                    var gstStr = worksheet.Cell(row, 18).GetString().Trim();
                    var prTaxIncl = worksheet.Cell(row, 19).GetString().Trim();
                    var slTaxIncl = worksheet.Cell(row, 20).GetString().Trim();
                    // Column 21 = Expiry flag, Column 22 = Expiry Date, Column 23 = Remarks (ignored)

                    rowDetail.ItemCode = itemCode;
                    rowDetail.ItemName = itemName;

                    // === VALIDATION ===

                    // Skip empty rows
                    if (string.IsNullOrWhiteSpace(itemCode) && string.IsNullOrWhiteSpace(itemName))
                    {
                        result.TotalRows--;
                        continue;
                    }

                    if (string.IsNullOrWhiteSpace(itemName))
                    {
                        rowDetail.Status = "error";
                        rowDetail.Reason = "Item Name is required";
                        details.Add(rowDetail);
                        result.Errors++;
                        continue;
                    }

                    // Skip duplicate ItemCode within this Excel file
                    if (!string.IsNullOrWhiteSpace(itemCode) && processedItemCodes.Contains(itemCode))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Duplicate Item Code '{itemCode}' in Excel (already processed in earlier row)";
                        details.Add(rowDetail);
                        result.Skipped++;
                        continue;
                    }

                    // Skip duplicate Item Name within this Excel file
                    if (processedItemNames.Contains(itemName))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Duplicate Item Name '{itemName}' in Excel (already processed in earlier row)";
                        details.Add(rowDetail);
                        result.Skipped++;
                        continue;
                    }

                    // Skip if ItemCode already exists in DB
                    if (!string.IsNullOrWhiteSpace(itemCode) && existingCodes.Contains(itemCode))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Item Code '{itemCode}' already exists in database";
                        details.Add(rowDetail);
                        result.Skipped++;
                        processedItemCodes.Add(itemCode);
                        continue;
                    }

                    // Skip if Item Name already exists in DB
                    if (existingNames.Contains(itemName))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Item Name '{itemName}' already exists in database";
                        details.Add(rowDetail);
                        result.Skipped++;
                        if (!string.IsNullOrWhiteSpace(itemCode)) processedItemCodes.Add(itemCode);
                        continue;
                    }

                    // Skip if barcode already exists in DB
                    if (!string.IsNullOrWhiteSpace(barcode) && existingBarcodes.Contains(barcode))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Barcode '{barcode}' already exists in database";
                        details.Add(rowDetail);
                        result.Skipped++;
                        if (!string.IsNullOrWhiteSpace(itemCode)) processedItemCodes.Add(itemCode);
                        continue;
                    }

                    // Skip duplicate barcode within this Excel file
                    if (!string.IsNullOrWhiteSpace(barcode) && processedBarcodes.Contains(barcode))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Duplicate Barcode '{barcode}' in Excel (already processed in earlier row)";
                        details.Add(rowDetail);
                        result.Skipped++;
                        continue;
                    }

                    // Parse numeric fields
                    decimal.TryParse(purchaseRateStr, out var purchaseRate);
                    decimal.TryParse(salesRateStr, out var salesRate);
                    decimal.TryParse(mrpStr, out var mrp);
                    decimal.TryParse(quantityStr, out var stock);
                    decimal.TryParse(gstStr, out var tax);

                    var purchaseInclusive = prTaxIncl.Equals("TRUE", StringComparison.OrdinalIgnoreCase);
                    var salesInclusive = slTaxIncl.Equals("TRUE", StringComparison.OrdinalIgnoreCase);

                    // === RESOLVE CATEGORY ===
                    int categoryId;
                    if (string.IsNullOrWhiteSpace(categoryName) || categoryName.Equals("NONE", StringComparison.OrdinalIgnoreCase))
                    {
                        categoryId = defaultCategoryId;
                    }
                    else if (categoryCache.TryGetValue(categoryName, out var cachedCatId))
                    {
                        categoryId = cachedCatId;
                    }
                    else
                    {
                        var existingCat = await categoryRepository.GetByNameAsync(categoryName);
                        if (existingCat != null)
                        {
                            categoryId = existingCat.Id;
                        }
                        else
                        {
                            var allCats = await categoryRepository.GetAllAsync();
                            var nextCatNum = allCats.Count() + 1;
                            var newCat = new Category
                            {
                                StoreId = storeId,
                                CategoryCode = $"CAT{nextCatNum:D2}",
                                CategoryName = categoryName
                            };
                            await categoryRepository.AddAsync(newCat);
                            categoryId = newCat.Id;
                        }
                        categoryCache[categoryName] = categoryId;
                    }

                    // === RESOLVE MANUFACTURER ===
                    int? manufacturerId = null;
                    if (!string.IsNullOrWhiteSpace(manufacturerName) && !manufacturerName.Equals("NONE", StringComparison.OrdinalIgnoreCase))
                    {
                        if (manufacturerCache.TryGetValue(manufacturerName, out var cachedMfrId))
                        {
                            manufacturerId = cachedMfrId;
                        }
                        else
                        {
                            var existingMfr = await _manufacturerRepository.GetByNameAsync(manufacturerName);
                            if (existingMfr != null)
                            {
                                manufacturerId = existingMfr.Id;
                            }
                            else
                            {
                                var allMfrs = await _manufacturerRepository.GetAllAsync();
                                var nextMfrNum = allMfrs.Count() + 1;
                                var newMfr = new Manufacturer
                                {
                                    StoreId = storeId,
                                    Code = $"MFR{nextMfrNum:D2}",
                                    Name = manufacturerName
                                };
                                await _manufacturerRepository.AddAsync(newMfr);
                                manufacturerId = newMfr.Id;
                            }
                            manufacturerCache[manufacturerName] = manufacturerId;
                        }
                    }

                    // === AUTO-GENERATE ITEM CODE IF EMPTY ===
                    if (string.IsNullOrWhiteSpace(itemCode))
                    {
                        // Fast in-memory code generation (no DB call per row)
                        do
                        {
                            itemCode = nextAutoCodeNumber.ToString();
                            nextAutoCodeNumber++;
                        } while (existingCodes.Contains(itemCode) || processedItemCodes.Contains(itemCode));
                    }

                    // Track processed items
                    processedItemCodes.Add(itemCode);
                    processedItemNames.Add(itemName);
                    if (!string.IsNullOrWhiteSpace(barcode)) processedBarcodes.Add(barcode);
                    existingCodes.Add(itemCode);
                    existingNames.Add(itemName);
                    if (!string.IsNullOrWhiteSpace(barcode)) existingBarcodes.Add(barcode);

                    rowDetail.ItemCode = itemCode;
                    validRows.Add((rowDetail, itemCode, itemName,
                        string.IsNullOrWhiteSpace(barcode) ? null : barcode,
                        string.IsNullOrWhiteSpace(hsnCode) ? null : hsnCode,
                        string.IsNullOrWhiteSpace(regionalName) ? null : regionalName,
                        string.IsNullOrWhiteSpace(unit) ? null : unit,
                        string.IsNullOrWhiteSpace(rack) ? null : rack,
                        categoryId, manufacturerId,
                        purchaseRate, salesRate, mrp, stock, tax,
                        purchaseInclusive, salesInclusive));
                }
                catch (Exception ex)
                {
                    rowDetail.Status = "error";
                    rowDetail.Reason = ex.Message;
                    details.Add(rowDetail);
                    result.Errors++;
                }
            }

            // ============================================================
            // PHASE 2: Batch insert all items (ONE SaveChanges)
            // ============================================================
            var itemEntities = new List<(Item entity, decimal stock, decimal purchaseRate, int branchId, BulkImportRowDetail detail)>();
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            foreach (var r in validRows)
            {
                foreach (var branchId in branchIds)
                {
                    var entity = new Item
                    {
                        ItemCode = r.itemCode,
                        Barcode = r.barcode,
                        ItemName = r.itemName,
                        CategoryId = r.categoryId,
                        ItemClass = Domain.Enums.ItemClass.General,
                        PurchaseRate = r.purchaseRate,
                        SalesRate = r.salesRate,
                        MRP = r.mrp,
                        Stock = r.stock,
                        Tax = r.tax,
                        GSTType = r.salesInclusive ? "Inclusive" : "Exclusive",
                        HSNCode = r.hsnCode,
                        RegionalName = r.regionalName,
                        ManufacturerId = r.manufacturerId,
                        SalesInclusive = r.salesInclusive,
                        PurchaseInclusive = r.purchaseInclusive,
                        Unit = r.unit,
                        Rack = r.rack,
                        StoreId = storeId,
                        BranchId = branchId,
                        VariantType = Domain.Enums.VariantType.None,
                        HasVariants = false
                    };

                    _context.Items.Add(entity);
                    itemEntities.Add((entity, r.stock, r.purchaseRate, branchId, r.detail));
                }
            }

            await _context.SaveChangesAsync(); // ONE save — all items get their IDs

            // ============================================================
            // PHASE 3: Batch insert OpeningStock + InventoryBatch (ONE SaveChanges)
            // ============================================================
            foreach (var (entity, stock, purchaseRate, branchId, _) in itemEntities)
            {
                if (stock > 0)
                {
                    _context.OpeningStocks.Add(new BillingManagementSystem.Domain.Models.OpeningStock
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        ItemId = entity.Id,
                        VariantId = null,
                        Quantity = stock,
                        Cost = purchaseRate,
                        OpeningDate = now,
                        IsLocked = false
                    });

                    _context.InventoryBatches.Add(new InventoryBatch
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        ItemId = entity.Id,
                        PurchaseItemId = null,
                        BatchNo = $"OPENING-{entity.Id}",
                        CostRate = purchaseRate,
                        OriginalQuantity = stock,
                        RemainingQuantity = stock,
                        ReceivedDate = now,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }
            }

            if (itemEntities.Any(e => e.stock > 0))
                await _context.SaveChangesAsync(); // ONE save — all stock records

            // Mark all valid rows as imported
            foreach (var r in validRows)
            {
                r.detail.Status = "imported";
                details.Add(r.detail);
                result.Imported++;
            }

            // Invalidate caches
            _categoryService.InvalidateCache();

            // Save import history
            var history = new ImportHistory
            {
                StoreId = storeId,
                BranchIds = string.Join(",", branchIds),
                TotalRows = result.TotalRows,
                Imported = result.Imported,
                Skipped = result.Skipped,
                Errors = result.Errors,
                Source = "excel",
                ImportedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _context.ImportHistories.Add(history);
            await _context.SaveChangesAsync();

            // Link created items to this import so the import can be deleted later
            await LinkItemsToImportAsync(itemEntities.Select(e => e.entity.Id).ToList(), history.Id);

            result.Details = details;
            return result;
        }

        /// <summary>
        /// Export items for selected branches as Excel (header-based layout, compatible with bulk-import-mapped).
        /// </summary>
        public async Task<byte[]> ExportItemsAsync(List<int> branchIds, CancellationToken cancellationToken = default)
        {
            if (branchIds == null || branchIds.Count == 0 || branchIds.Any(id => id <= 0))
                throw new ArgumentException("At least one valid BranchId must be provided", nameof(branchIds));

            var storeId = _tenantService.GetCurrentStoreId();
            var selectedBranchIds = branchIds.Distinct().ToList();
            var items = await _context.Items
                .AsNoTracking()
                .Include(item => item.Category)
                .Include(item => item.Manufacturer)
                .Where(item => item.StoreId == storeId && item.BranchId.HasValue && selectedBranchIds.Contains(item.BranchId.Value))
                .OrderBy(item => item.BranchId)
                .ThenBy(item => item.ItemCode)
                .ToListAsync(cancellationToken);

            var headers = new[]
            {
                "Item Name", "Hsncode", "Regional Name", "Barcode", "MainCategory", "Manufacturer",
                "Rack", "Unit", "PRate", "SRate", "MRP", "Quantity", "GST %", "PR TaxIncl", "SL TaxIncl"
            };

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Items");

            for (var column = 0; column < headers.Length; column++)
                worksheet.Cell(1, column + 1).Value = headers[column];

            var headerRow = worksheet.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;
            worksheet.SheetView.FreezeRows(1);

            for (var index = 0; index < items.Count; index++)
            {
                var item = items[index];
                var row = index + 2;

                worksheet.Cell(row, 1).Value = item.ItemName;
                worksheet.Cell(row, 2).Value = item.HSNCode ?? string.Empty;
                worksheet.Cell(row, 3).Value = item.RegionalName ?? string.Empty;
                worksheet.Cell(row, 4).Value = item.Barcode ?? string.Empty;
                worksheet.Cell(row, 5).Value = item.Category?.CategoryName ?? string.Empty;
                worksheet.Cell(row, 6).Value = item.Manufacturer?.Name ?? string.Empty;
                worksheet.Cell(row, 7).Value = item.Rack ?? string.Empty;
                worksheet.Cell(row, 8).Value = item.Unit ?? string.Empty;
                worksheet.Cell(row, 9).Value = item.PurchaseRate;
                worksheet.Cell(row, 10).Value = item.SalesRate;
                worksheet.Cell(row, 11).Value = item.MRP;
                worksheet.Cell(row, 12).Value = item.Stock;
                worksheet.Cell(row, 13).Value = item.Tax;
                worksheet.Cell(row, 14).Value = item.PurchaseInclusive ? "TRUE" : "FALSE";
                worksheet.Cell(row, 15).Value = item.SalesInclusive ? "TRUE" : "FALSE";
            }

            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }

        /// <summary>
        /// Bulk import items from pre-mapped JSON payload.
        /// Flutter parses Excel client-side and maps by header name, avoiding column-position issues.
        /// </summary>
        public async Task<BulkImportResultDto> BulkImportMappedAsync(BulkImportMappedDto dto)
        {
            var result = new BulkImportResultDto();
            var details = new List<BulkImportRowDetail>();
            var storeId = _tenantService.GetCurrentStoreId();

            if (dto.BranchIds == null || dto.BranchIds.Count == 0)
                throw new ArgumentException("At least one BranchId must be provided");

            result.TotalRows = dto.Items.Count;

            // Cache lookups
            var categoryCache = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            var manufacturerCache = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
            var processedItemCodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var processedItemNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var processedBarcodes = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            // Pre-load default category (auto-create if not exists)
            var defaultCategory = await categoryRepository.GetByNameAsync("Default");
            if (defaultCategory == null)
            {
                var allCats = await categoryRepository.GetAllAsync();
                var nextCatNum = allCats.Count() + 1;
                defaultCategory = new Category
                {
                    StoreId = storeId,
                    CategoryCode = $"CAT{nextCatNum:D2}",
                    CategoryName = "Default"
                };
                await categoryRepository.AddAsync(defaultCategory);
            }
            var defaultCategoryId = defaultCategory.Id;

            // Pre-load existing items for duplicate checks (only within the target branches)
            var existingItems = await _context.Items
                .Where(i => i.StoreId == storeId && dto.BranchIds.Contains(i.BranchId ?? 0))
                .Select(i => new { i.ItemCode, i.ItemName, i.Barcode })
                .ToListAsync();

            var existingCodes = new HashSet<string>(
                existingItems.Select(i => i.ItemCode).Where(c => c != null),
                StringComparer.OrdinalIgnoreCase);
            var existingNames = new HashSet<string>(
                existingItems.Select(i => i.ItemName).Where(n => n != null),
                StringComparer.OrdinalIgnoreCase);
            var existingBarcodes = new HashSet<string>(
                existingItems.Where(i => !string.IsNullOrEmpty(i.Barcode)).Select(i => i.Barcode!),
                StringComparer.OrdinalIgnoreCase);

            // Pre-compute next auto-generated item code number
            var allItemCount = await _context.Items.Where(i => i.StoreId == storeId).CountAsync();
            var nextAutoCodeNumber = allItemCount + 1;

            // PHASE 1: Validate and resolve all rows
            var validRows = new List<(BulkImportRowDetail detail, string itemCode, string itemName,
                string? barcode, string? hsnCode, string? regionalName, string? unit, string? rack,
                int categoryId, int? manufacturerId,
                decimal purchaseRate, decimal salesRate, decimal mrp, decimal stock, decimal tax,
                bool purchaseInclusive, bool salesInclusive)>();

            for (int i = 0; i < dto.Items.Count; i++)
            {
                var item = dto.Items[i];
                var row = i + 2; // Match Excel row numbering (header = row 1)
                var rowDetail = new BulkImportRowDetail { Row = row };

                try
                {
                    var itemName = item.ItemName?.Trim() ?? "";
                    var barcode = item.Barcode?.Trim();
                    var hsnCode = item.HsnCode?.Trim();
                    var regionalName = item.RegionalName?.Trim();
                    var categoryName = item.Category?.Trim() ?? "";
                    var manufacturerName = item.Manufacturer?.Trim() ?? "";
                    var unit = item.Unit?.Trim();
                    var rack = item.Rack?.Trim();

                    rowDetail.ItemName = itemName;

                    // Skip empty rows
                    if (string.IsNullOrWhiteSpace(itemName))
                    {
                        result.TotalRows--;
                        continue;
                    }

                    // Duplicate item name within batch
                    if (processedItemNames.Contains(itemName))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Duplicate Item Name '{itemName}' (already processed in earlier row)";
                        details.Add(rowDetail);
                        result.Skipped++;
                        continue;
                    }

                    // Duplicate item name against DB
                    if (existingNames.Contains(itemName))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Item Name '{itemName}' already exists in database";
                        details.Add(rowDetail);
                        result.Skipped++;
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(barcode) && existingBarcodes.Contains(barcode))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Barcode '{barcode}' already exists in database";
                        details.Add(rowDetail);
                        result.Skipped++;
                        continue;
                    }

                    if (!string.IsNullOrWhiteSpace(barcode) && processedBarcodes.Contains(barcode))
                    {
                        rowDetail.Status = "skipped";
                        rowDetail.Reason = $"Duplicate Barcode '{barcode}' (already processed in earlier row)";
                        details.Add(rowDetail);
                        result.Skipped++;
                        continue;
                    }

                    var purchaseRate = item.PurchaseRate;
                    var salesRate = item.SalesRate;
                    var mrp = item.MRP;
                    var stock = item.Quantity;
                    var tax = item.GST;
                    var purchaseInclusive = item.PurchaseInclusive;
                    var salesInclusive = item.SalesInclusive;

                    // === RESOLVE CATEGORY ===
                    int categoryId;
                    if (string.IsNullOrWhiteSpace(categoryName) || categoryName.Equals("NONE", StringComparison.OrdinalIgnoreCase))
                    {
                        categoryId = defaultCategoryId;
                    }
                    else if (categoryCache.TryGetValue(categoryName, out var cachedCatId))
                    {
                        categoryId = cachedCatId;
                    }
                    else
                    {
                        var existingCat = await categoryRepository.GetByNameAsync(categoryName);
                        if (existingCat != null)
                        {
                            categoryId = existingCat.Id;
                        }
                        else
                        {
                            var allCats = await categoryRepository.GetAllAsync();
                            var nextCatNum = allCats.Count() + 1;
                            var newCat = new Category
                            {
                                StoreId = storeId,
                                CategoryCode = $"CAT{nextCatNum:D2}",
                                CategoryName = categoryName
                            };
                            await categoryRepository.AddAsync(newCat);
                            categoryId = newCat.Id;
                        }
                        categoryCache[categoryName] = categoryId;
                    }

                    // === RESOLVE MANUFACTURER ===
                    int? manufacturerId = null;
                    if (!string.IsNullOrWhiteSpace(manufacturerName) && !manufacturerName.Equals("NONE", StringComparison.OrdinalIgnoreCase))
                    {
                        if (manufacturerCache.TryGetValue(manufacturerName, out var cachedMfrId))
                        {
                            manufacturerId = cachedMfrId;
                        }
                        else
                        {
                            var existingMfr = await _manufacturerRepository.GetByNameAsync(manufacturerName);
                            if (existingMfr != null)
                            {
                                manufacturerId = existingMfr.Id;
                            }
                            else
                            {
                                var allMfrs = await _manufacturerRepository.GetAllAsync();
                                var nextMfrNum = allMfrs.Count() + 1;
                                var newMfr = new Manufacturer
                                {
                                    StoreId = storeId,
                                    Code = $"MFR{nextMfrNum:D2}",
                                    Name = manufacturerName
                                };
                                await _manufacturerRepository.AddAsync(newMfr);
                                manufacturerId = newMfr.Id;
                            }
                            manufacturerCache[manufacturerName] = manufacturerId;
                        }
                    }

                    // === AUTO-GENERATE ITEM CODE ===
                    string itemCode;
                    do
                    {
                        itemCode = nextAutoCodeNumber.ToString();
                        nextAutoCodeNumber++;
                    } while (existingCodes.Contains(itemCode) || processedItemCodes.Contains(itemCode));

                    // Truncate fields to fit DB column limits
                    if (itemName.Length > 200) itemName = itemName[..200];
                    if (barcode != null && barcode.Length > 100) barcode = barcode[..100];
                    if (hsnCode != null && hsnCode.Length > 20) hsnCode = hsnCode[..20];
                    if (regionalName != null && regionalName.Length > 200) regionalName = regionalName[..200];
                    if (unit != null && unit.Length > 20) unit = unit[..20];
                    if (rack != null && rack.Length > 50) rack = rack[..50];

                    // Track processed items
                    processedItemCodes.Add(itemCode);
                    processedItemNames.Add(itemName);
                    if (!string.IsNullOrWhiteSpace(barcode)) processedBarcodes.Add(barcode);
                    existingCodes.Add(itemCode);
                    existingNames.Add(itemName);
                    if (!string.IsNullOrWhiteSpace(barcode)) existingBarcodes.Add(barcode);

                    rowDetail.ItemCode = itemCode;
                    validRows.Add((rowDetail, itemCode, itemName,
                        string.IsNullOrWhiteSpace(barcode) ? null : barcode,
                        string.IsNullOrWhiteSpace(hsnCode) ? null : hsnCode,
                        string.IsNullOrWhiteSpace(regionalName) ? null : regionalName,
                        string.IsNullOrWhiteSpace(unit) ? null : unit,
                        string.IsNullOrWhiteSpace(rack) ? null : rack,
                        categoryId, manufacturerId,
                        purchaseRate, salesRate, mrp, stock, tax,
                        purchaseInclusive, salesInclusive));
                }
                catch (Exception ex)
                {
                    rowDetail.Status = "error";
                    rowDetail.Reason = ex.Message;
                    details.Add(rowDetail);
                    result.Errors++;
                }
            }

            // PHASE 2: Batch insert all items (ONE SaveChanges)
            var itemEntities = new List<(Item entity, decimal stock, decimal purchaseRate, int branchId)>();
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            foreach (var r in validRows)
            {
                foreach (var branchId in dto.BranchIds)
                {
                    var entity = new Item
                    {
                        ItemCode = r.itemCode,
                        Barcode = r.barcode,
                        ItemName = r.itemName,
                        CategoryId = r.categoryId,
                        ItemClass = Domain.Enums.ItemClass.General,
                        PurchaseRate = r.purchaseRate,
                        SalesRate = r.salesRate,
                        MRP = r.mrp,
                        Stock = r.stock,
                        Tax = r.tax,
                        GSTType = r.salesInclusive ? "Inclusive" : "Exclusive",
                        HSNCode = r.hsnCode,
                        RegionalName = r.regionalName,
                        ManufacturerId = r.manufacturerId,
                        SalesInclusive = r.salesInclusive,
                        PurchaseInclusive = r.purchaseInclusive,
                        Unit = r.unit,
                        Rack = r.rack,
                        StoreId = storeId,
                        BranchId = branchId,
                        VariantType = Domain.Enums.VariantType.None,
                        HasVariants = false
                    };

                    _context.Items.Add(entity);
                    itemEntities.Add((entity, r.stock, r.purchaseRate, branchId));
                }
            }

            if (itemEntities.Count > 0)
                await _context.SaveChangesAsync(); // ONE save — all items get their IDs

            // PHASE 3: Batch insert OpeningStock + InventoryBatch (ONE SaveChanges)
            foreach (var (entity, stock, purchaseRate, branchId) in itemEntities)
            {
                if (stock > 0)
                {
                    _context.OpeningStocks.Add(new BillingManagementSystem.Domain.Models.OpeningStock
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        ItemId = entity.Id,
                        VariantId = null,
                        Quantity = stock,
                        Cost = purchaseRate,
                        OpeningDate = now,
                        IsLocked = false
                    });

                    _context.InventoryBatches.Add(new InventoryBatch
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        ItemId = entity.Id,
                        PurchaseItemId = null,
                        BatchNo = $"OPENING-{entity.Id}",
                        CostRate = purchaseRate,
                        OriginalQuantity = stock,
                        RemainingQuantity = stock,
                        ReceivedDate = now,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }
            }

            if (itemEntities.Any(e => e.stock > 0))
                await _context.SaveChangesAsync(); // ONE save — all stock records

            // Mark all valid rows as imported
            foreach (var r in validRows)
            {
                r.detail.Status = "imported";
                details.Add(r.detail);
                result.Imported++;
            }

            // Invalidate caches
            _categoryService.InvalidateCache();

            // Save import history
            var history = new ImportHistory
            {
                StoreId = storeId,
                BranchIds = string.Join(",", dto.BranchIds),
                TotalRows = result.TotalRows,
                Imported = result.Imported,
                Skipped = result.Skipped,
                Errors = result.Errors,
                Source = "json",
                ImportedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _context.ImportHistories.Add(history);
            await _context.SaveChangesAsync();

            // Link created items to this import so the import can be deleted later
            await LinkItemsToImportAsync(itemEntities.Select(e => e.entity.Id).ToList(), history.Id);

            result.Details = details;
            return result;
        }

        public async Task<List<ImportHistoryDto>> GetImportHistoryAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var list = await _context.ImportHistories
                .Where(h => h.StoreId == storeId)
                .OrderByDescending(h => h.ImportedAt)
                .Select(h => new ImportHistoryDto
                {
                    Id = h.Id,
                    BranchIds = h.BranchIds,
                    TotalRows = h.TotalRows,
                    Imported = h.Imported,
                    Skipped = h.Skipped,
                    Errors = h.Errors,
                    Source = h.Source,
                    FileName = h.FileName,
                    ImportedAt = h.ImportedAt,
                    LinkedItemCount = _context.Items.Count(i => i.StoreId == storeId && i.ImportHistoryId == h.Id)
                })
                .ToListAsync();

            foreach (var h in list)
                h.CanDelete = h.LinkedItemCount > 0;

            return list;
        }

        private async Task LinkItemsToImportAsync(List<int> itemIds, int importHistoryId)
        {
            if (itemIds.Count == 0) return;

            // Chunk to keep the SQL IN list reasonable for large imports
            foreach (var chunk in itemIds.Chunk(1000))
            {
                var ids = chunk.ToList();
                await _context.Items
                    .Where(i => ids.Contains(i.Id))
                    .ExecuteUpdateAsync(s => s.SetProperty(i => i.ImportHistoryId, importHistoryId));
            }
        }

        /// <summary>
        /// Delete all items created by an import. Items already used in transactions
        /// (sales, purchases, KOT, returns, quotations, etc.) are kept and reported back.
        /// Returns null if the import history record is not found.
        /// </summary>
        public async Task<DeleteImportResultDto?> DeleteImportAsync(int importHistoryId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var history = await _context.ImportHistories
                .FirstOrDefaultAsync(h => h.Id == importHistoryId && h.StoreId == storeId);
            if (history == null) return null;

            var result = new DeleteImportResultDto { ImportHistoryId = importHistoryId };

            var items = await _context.Items
                .Where(i => i.StoreId == storeId && i.ImportHistoryId == importHistoryId)
                .Select(i => new { i.Id, i.ItemName })
                .ToListAsync();

            if (items.Count == 0)
            {
                result.Message = "No items are linked to this import. Imports made before delete support was added cannot be undone automatically.";
                return result;
            }

            var itemIds = items.Select(i => i.Id).ToList();

            // Find items already used in any transaction — these must not be deleted
            var usedIds = new HashSet<int>();
            usedIds.UnionWith(await _context.SalesItems.Where(x => x.ItemId.HasValue && itemIds.Contains(x.ItemId.Value)).Select(x => x.ItemId!.Value).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.PurchaseItems.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.PurchaseOrderItems.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.PurchaseReturnItems.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.SalesReturnItems.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.KotItems.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.QuotationItems.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.DeliveryNoteItems.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.ReceiptNoteItems.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());
            usedIds.UnionWith(await _context.StockAdjustments.Where(x => itemIds.Contains(x.ItemId)).Select(x => x.ItemId).Distinct().ToListAsync());

            var deleteIds = itemIds.Where(id => !usedIds.Contains(id)).ToList();
            result.SkippedInUseCount = itemIds.Count - deleteIds.Count;
            result.SkippedInUseItems = items
                .Where(i => usedIds.Contains(i.Id))
                .Select(i => i.ItemName)
                .Distinct()
                .ToList();

            using var tx = await _context.Database.BeginTransactionAsync();
            try
            {
                if (deleteIds.Count > 0)
                {
                    // Remove opening stock / batches / barcodes / variants created with the item
                    await _context.OpeningStocks.Where(x => deleteIds.Contains(x.ItemId)).ExecuteDeleteAsync();
                    await _context.InventoryBatches.Where(x => deleteIds.Contains(x.ItemId)).ExecuteDeleteAsync();
                    await _context.AdditionalBarcodes.Where(x => deleteIds.Contains(x.ItemId)).ExecuteDeleteAsync();
                    await _context.ItemVariants.Where(x => deleteIds.Contains(x.ItemId)).ExecuteDeleteAsync();
                    await _context.Items.Where(i => deleteIds.Contains(i.Id)).ExecuteDeleteAsync();
                }

                if (result.SkippedInUseCount == 0)
                {
                    await _context.ImportHistories.Where(h => h.Id == importHistoryId).ExecuteDeleteAsync();
                    result.HistoryDeleted = true;
                }

                await tx.CommitAsync();
            }
            catch (Exception ex) when (ex is DbUpdateException || ex is System.Data.Common.DbException)
            {
                await tx.RollbackAsync();
                throw new InvalidOperationException(
                    "Some imported items are referenced by other records (e.g. recipes, price lists, orders) and could not be deleted. " +
                    (ex.InnerException?.Message ?? ex.Message));
            }

            result.DeletedCount = deleteIds.Count;
            _categoryService.InvalidateCache();

            result.Message = result.SkippedInUseCount == 0
                ? $"Deleted {result.DeletedCount} imported item record(s)."
                : $"Deleted {result.DeletedCount} item record(s). {result.SkippedInUseCount} were kept because they are already used in transactions.";

            return result;
        }

        public async Task<List<StockAdjustmentResultDto>> BulkAdjustStockAsync(BulkAdjustStockDto dto)
        {
            var results  = new List<StockAdjustmentResultDto>();
            var storeId  = _tenantService.GetCurrentStoreId();
            var now      = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Generate next StockAdjustmentCode (SA001, SA002, ...)
            var lastCode = await _context.StockAdjustments
                .Where(s => s.StoreId == storeId && s.StockAdjustmentCode != null)
                .OrderByDescending(s => s.Id)
                .Select(s => s.StockAdjustmentCode)
                .FirstOrDefaultAsync();
            int nextNumber = 1;
            if (!string.IsNullOrEmpty(lastCode) && lastCode.StartsWith("SA"))
            {
                if (int.TryParse(lastCode.Substring(2), out var parsed))
                    nextNumber = parsed + 1;
            }

            var itemIds    = dto.Items.Where(e => e.ItemId.HasValue    && !e.VariantId.HasValue).Select(e => e.ItemId!.Value).Distinct().ToList();
            var variantIds = dto.Items.Where(e => e.VariantId.HasValue && !e.ItemId.HasValue).Select(e => e.VariantId!.Value).Distinct().ToList();

            var items = itemIds.Any()
                ? await _context.Items.Where(x => itemIds.Contains(x.Id)).ToListAsync()
                : new List<Domain.Models.Item>();

            var variants = variantIds.Any()
                ? await _context.ItemVariants.Where(v => variantIds.Contains(v.Id)).ToListAsync()
                : new List<Domain.Models.ItemVariant>();

            foreach (var entry in dto.Items)
            {
                if (entry.ItemId == null && entry.VariantId == null)
                {
                    results.Add(new StockAdjustmentResultDto { Success = false, Error = "Each entry must have either itemId or variantId." });
                    continue;
                }
                if (entry.ItemId.HasValue && entry.VariantId.HasValue)
                {
                    results.Add(new StockAdjustmentResultDto { ItemId = entry.ItemId, VariantId = entry.VariantId, Success = false, Error = "Provide either itemId or variantId, not both." });
                    continue;
                }
                if (entry.NewQuantity < 0)
                {
                    results.Add(new StockAdjustmentResultDto { ItemId = entry.ItemId, VariantId = entry.VariantId, Success = false, Error = "NewQuantity cannot be negative." });
                    continue;
                }

                if (entry.ItemId.HasValue)
                {
                    var item = items.FirstOrDefault(x => x.Id == entry.ItemId.Value);
                    if (item == null)
                    {
                        results.Add(new StockAdjustmentResultDto { ItemId = entry.ItemId, Success = false, Error = "Item not found." });
                        continue;
                    }

                    var delta = entry.NewQuantity - item.Stock;
                    item.Stock = entry.NewQuantity;

                    // Sync OpeningStock
                    var os = await _context.OpeningStocks
                        .FirstOrDefaultAsync(o => o.ItemId == item.Id && o.VariantId == null && o.StoreId == storeId);
                    if (os != null)
                        os.Quantity = entry.NewQuantity;
                    else
                        _context.OpeningStocks.Add(new Domain.Models.OpeningStock
                        {
                            StoreId = storeId, BranchId = item.BranchId,
                            ItemId = item.Id, VariantId = null,
                            Quantity = entry.NewQuantity, Cost = item.PurchaseRate,
                            OpeningDate = now
                        });

                    // Sync InventoryBatches
                    await SyncInventoryBatchAsync(item.Id, null, delta, item.PurchaseRate, storeId, item.BranchId, now);

                    // Record adjustment history
                    _context.StockAdjustments.Add(new Domain.Models.StockAdjustment
                    {
                        StockAdjustmentCode = $"SA{nextNumber.ToString().PadLeft(2, '0')}",
                        StoreId = storeId,
                        BranchId = item.BranchId,
                        ItemId = item.Id,
                        VariantId = null,
                        PreviousStock = entry.NewQuantity - delta,
                        NewStock = entry.NewQuantity,
                        Difference = delta,
                        Reason = "Stock Adjustment",
                        AdjustmentDate = now
                    });
                    nextNumber++;

                    results.Add(new StockAdjustmentResultDto { ItemId = entry.ItemId, Success = true, NewStock = item.Stock });
                }
                else
                {
                    var variant = variants.FirstOrDefault(v => v.Id == entry.VariantId!.Value);
                    if (variant == null)
                    {
                        results.Add(new StockAdjustmentResultDto { VariantId = entry.VariantId, Success = false, Error = "Variant not found." });
                        continue;
                    }

                    var delta = entry.NewQuantity - variant.Stock;
                    variant.Stock = entry.NewQuantity;

                    // Sync OpeningStock
                    var os = await _context.OpeningStocks
                        .FirstOrDefaultAsync(o => o.ItemId == variant.ItemId && o.VariantId == variant.Id && o.StoreId == storeId);
                    if (os != null)
                        os.Quantity = entry.NewQuantity;
                    else
                        _context.OpeningStocks.Add(new Domain.Models.OpeningStock
                        {
                            StoreId = storeId, BranchId = variant.BranchId,
                            ItemId = variant.ItemId, VariantId = variant.Id,
                            Quantity = entry.NewQuantity, Cost = variant.PurchaseRate ?? 0,
                            OpeningDate = now
                        });

                    // Sync InventoryBatches
                    await SyncInventoryBatchAsync(variant.ItemId, variant.Id, delta, variant.PurchaseRate ?? 0, storeId, variant.BranchId, now);

                    // Record adjustment history
                    _context.StockAdjustments.Add(new Domain.Models.StockAdjustment
                    {
                        StockAdjustmentCode = $"SA{nextNumber.ToString().PadLeft(2, '0')}",
                        StoreId = storeId,
                        BranchId = variant.BranchId,
                        ItemId = variant.ItemId,
                        VariantId = variant.Id,
                        PreviousStock = entry.NewQuantity - delta,
                        NewStock = entry.NewQuantity,
                        Difference = delta,
                        Reason = "Stock Adjustment",
                        AdjustmentDate = now
                    });
                    nextNumber++;

                    results.Add(new StockAdjustmentResultDto { VariantId = entry.VariantId, Success = true, NewStock = variant.Stock });
                }
            }

            await _context.SaveChangesAsync();
            return results;
        }

        /// <summary>
        /// Adjusts InventoryBatches to reflect a stock delta from a manual adjustment.
        /// delta > 0 → creates a new ADJ batch for the increase.
        /// delta &lt; 0 → deducts from oldest batches FIFO until covered.
        /// </summary>
        private async Task SyncInventoryBatchAsync(int itemId, int? variantId, decimal delta,
            decimal costRate, int? storeId, int? branchId, DateTime now)
        {
            if (delta == 0) return;

            if (delta > 0)
            {
                _context.InventoryBatches.Add(new Domain.Models.InventoryBatch
                {
                    StoreId = storeId, BranchId = branchId,
                    ItemId = itemId, VariantId = variantId,
                    BatchNo = $"ADJ-{now:yyyyMMddHHmmss}",
                    CostRate = costRate,
                    OriginalQuantity = delta, RemainingQuantity = delta,
                    ReceivedDate = now, CreatedAt = now, UpdatedAt = now
                });
            }
            else
            {
                // Deduct from oldest batches FIFO
                var toDeduct = Math.Abs(delta);
                var batches = await _context.InventoryBatches
                    .Where(b => b.ItemId == itemId && b.VariantId == variantId
                             && b.RemainingQuantity > 0
                             && (storeId == null || b.StoreId == storeId))
                    .OrderBy(b => b.ReceivedDate)
                    .ToListAsync();

                foreach (var batch in batches)
                {
                    if (toDeduct <= 0) break;
                    var deduct = Math.Min(batch.RemainingQuantity, toDeduct);
                    batch.RemainingQuantity -= deduct;
                    batch.UpdatedAt = now;
                    toDeduct -= deduct;
                }
            }
        }

        public async Task<List<BulkSaleRateResultDto>> BulkUpdateSaleRatesAsync(BulkUpdateSaleRateDto dto)
        {
            var results = new List<BulkSaleRateResultDto>();

            // Check if updating a specific price list (not Default)
            var isPriceListUpdate = !string.IsNullOrEmpty(dto.PriceListName)
                && !dto.PriceListName.Equals("Default", StringComparison.OrdinalIgnoreCase);

            int? priceListId = null;
            if (isPriceListUpdate)
            {
                var storeId = _tenantService.GetCurrentStoreId();
                var priceList = await _context.PriceLists
                    .FirstOrDefaultAsync(p => p.PriceListName == dto.PriceListName && p.StoreId == storeId);
                if (priceList == null)
                {
                    results.Add(new BulkSaleRateResultDto { Success = false, Error = $"Price list '{dto.PriceListName}' not found." });
                    return results;
                }
                priceListId = priceList.Id;
            }

            var itemIds    = dto.Items.Where(e => e.ItemId.HasValue    && !e.VariantId.HasValue).Select(e => e.ItemId!.Value).Distinct().ToList();
            var variantIds = dto.Items.Where(e => e.VariantId.HasValue && !e.ItemId.HasValue).Select(e => e.VariantId!.Value).Distinct().ToList();

            var items = itemIds.Any()
                ? await _context.Items.Where(x => itemIds.Contains(x.Id)).ToListAsync()
                : new List<Domain.Models.Item>();

            var variants = variantIds.Any()
                ? await _context.ItemVariants.Where(v => variantIds.Contains(v.Id)).ToListAsync()
                : new List<Domain.Models.ItemVariant>();

            // Load existing PriceListItems if updating a specific price list
            List<PriceListItem> existingOverrides = new();
            if (priceListId.HasValue)
            {
                var allIds = itemIds.Cast<int?>().Concat(variantIds.Cast<int?>()).ToList();
                existingOverrides = await _context.PriceListItems
                    .Where(p => p.PriceListId == priceListId.Value)
                    .Where(p => (p.ItemId.HasValue && itemIds.Contains(p.ItemId.Value))
                             || (p.VariantId.HasValue && variantIds.Contains(p.VariantId.Value)))
                    .ToListAsync();
            }

            foreach (var entry in dto.Items)
            {
                // Neither or both supplied — invalid entry
                if (entry.ItemId == null && entry.VariantId == null)
                {
                    results.Add(new BulkSaleRateResultDto { Success = false, Error = "Each entry must have either itemId or variantId." });
                    continue;
                }
                if (entry.ItemId.HasValue && entry.VariantId.HasValue)
                {
                    results.Add(new BulkSaleRateResultDto { ItemId = entry.ItemId, VariantId = entry.VariantId, Success = false, Error = "Provide either itemId or variantId, not both." });
                    continue;
                }

                if (priceListId.HasValue)
                {
                    // Update PriceListItems table (price list override)
                    var existing = existingOverrides.FirstOrDefault(p =>
                        (entry.ItemId.HasValue && p.ItemId == entry.ItemId && p.VariantId == null) ||
                        (entry.VariantId.HasValue && p.VariantId == entry.VariantId && p.ItemId == null));

                    if (existing != null)
                    {
                        existing.SaleRate = entry.SaleRate;
                    }
                    else
                    {
                        _context.PriceListItems.Add(new PriceListItem
                        {
                            PriceListId = priceListId.Value,
                            ItemId = entry.ItemId,
                            VariantId = entry.VariantId,
                            SaleRate = entry.SaleRate,
                            CreatedAt = DateTime.Now
                        });
                    }
                    results.Add(new BulkSaleRateResultDto { ItemId = entry.ItemId, VariantId = entry.VariantId, Success = true });
                }
                else if (entry.ItemId.HasValue)
                {
                    var item = items.FirstOrDefault(x => x.Id == entry.ItemId.Value);
                    if (item == null)
                    {
                        results.Add(new BulkSaleRateResultDto { ItemId = entry.ItemId, Success = false, Error = "Item not found." });
                        continue;
                    }
                    item.SalesRate = entry.SaleRate;
                    results.Add(new BulkSaleRateResultDto { ItemId = entry.ItemId, Success = true });
                }
                else
                {
                    var variant = variants.FirstOrDefault(v => v.Id == entry.VariantId!.Value);
                    if (variant == null)
                    {
                        results.Add(new BulkSaleRateResultDto { VariantId = entry.VariantId, Success = false, Error = "Variant not found." });
                        continue;
                    }
                    // Price = Qty variant override; SaleRate = Feature variant override
                    variant.Price = entry.SaleRate;
                    variant.SaleRate = entry.SaleRate;
                    results.Add(new BulkSaleRateResultDto { VariantId = entry.VariantId, Success = true });
                }
            }

            await _context.SaveChangesAsync();
            return results;
        }

        public async Task<List<BulkLaundryRateResultDto>> BulkUpdateLaundryRatesAsync(BulkUpdateLaundryRateDto dto)
        {
            var results = new List<BulkLaundryRateResultDto>();

            var isPriceListUpdate = !string.IsNullOrEmpty(dto.PriceListName)
                && !dto.PriceListName.Equals("Default", StringComparison.OrdinalIgnoreCase);

            int? laundryPriceListId = null;
            if (isPriceListUpdate)
            {
                var storeId = _tenantService.GetCurrentStoreId();
                var priceList = await _context.LaundryPriceLists
                    .FirstOrDefaultAsync(p => p.PriceListName == dto.PriceListName && p.StoreId == storeId);
                if (priceList == null)
                {
                    results.Add(new BulkLaundryRateResultDto { Success = false, Error = $"Laundry price list '{dto.PriceListName}' not found." });
                    return results;
                }
                laundryPriceListId = priceList.Id;
            }

            var itemIds    = dto.Items.Where(e => e.ItemId.HasValue    && !e.VariantId.HasValue).Select(e => e.ItemId!.Value).Distinct().ToList();
            var variantIds = dto.Items.Where(e => e.VariantId.HasValue && !e.ItemId.HasValue).Select(e => e.VariantId!.Value).Distinct().ToList();

            var items = itemIds.Any()
                ? await _context.Items.Where(x => itemIds.Contains(x.Id)).ToListAsync()
                : new List<Domain.Models.Item>();

            var variants = variantIds.Any()
                ? await _context.ItemVariants.Where(v => variantIds.Contains(v.Id)).ToListAsync()
                : new List<Domain.Models.ItemVariant>();

            List<Domain.Models.LaundryPriceListItem> existingOverrides = new();
            if (laundryPriceListId.HasValue)
            {
                existingOverrides = await _context.LaundryPriceListItems
                    .Where(p => p.LaundryPriceListId == laundryPriceListId.Value)
                    .Where(p => (p.ItemId.HasValue && itemIds.Contains(p.ItemId.Value))
                             || (p.VariantId.HasValue && variantIds.Contains(p.VariantId.Value)))
                    .ToListAsync();
            }

            foreach (var entry in dto.Items)
            {
                if (entry.ItemId == null && entry.VariantId == null)
                {
                    results.Add(new BulkLaundryRateResultDto { Success = false, Error = "Each entry must have either itemId or variantId." });
                    continue;
                }
                if (entry.ItemId.HasValue && entry.VariantId.HasValue)
                {
                    results.Add(new BulkLaundryRateResultDto { ItemId = entry.ItemId, VariantId = entry.VariantId, Success = false, Error = "Provide either itemId or variantId, not both." });
                    continue;
                }

                if (laundryPriceListId.HasValue)
                {
                    var existing = existingOverrides.FirstOrDefault(p =>
                        (entry.ItemId.HasValue && p.ItemId == entry.ItemId && p.VariantId == null) ||
                        (entry.VariantId.HasValue && p.VariantId == entry.VariantId && p.ItemId == null));

                    if (existing != null)
                    {
                        existing.LaundryRate = entry.LaundryRate;
                    }
                    else
                    {
                        _context.LaundryPriceListItems.Add(new Domain.Models.LaundryPriceListItem
                        {
                            LaundryPriceListId = laundryPriceListId.Value,
                            ItemId = entry.ItemId,
                            VariantId = entry.VariantId,
                            LaundryRate = entry.LaundryRate,
                            CreatedAt = DateTime.Now
                        });
                    }
                    results.Add(new BulkLaundryRateResultDto { ItemId = entry.ItemId, VariantId = entry.VariantId, Success = true });
                }
                else if (entry.ItemId.HasValue)
                {
                    var item = items.FirstOrDefault(x => x.Id == entry.ItemId.Value);
                    if (item == null)
                    {
                        results.Add(new BulkLaundryRateResultDto { ItemId = entry.ItemId, Success = false, Error = "Item not found." });
                        continue;
                    }
                    item.LaundryRate = entry.LaundryRate;
                    results.Add(new BulkLaundryRateResultDto { ItemId = entry.ItemId, Success = true });
                }
                else
                {
                    var variant = variants.FirstOrDefault(v => v.Id == entry.VariantId!.Value);
                    if (variant == null)
                    {
                        results.Add(new BulkLaundryRateResultDto { VariantId = entry.VariantId, Success = false, Error = "Variant not found." });
                        continue;
                    }
                    variant.LaundryRate = entry.LaundryRate;
                    results.Add(new BulkLaundryRateResultDto { VariantId = entry.VariantId, Success = true });
                }
            }

            await _context.SaveChangesAsync();
            return results;
        }

        public async Task<AutoBarcodeSetupResultDto> AutoSetupBranchBarcodesAsync(int branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                throw new InvalidOperationException("Store context not found.");

            var branchExists = await _context.Branches
                .AnyAsync(b => b.Id == branchId && b.StoreId == storeId.Value);

            if (!branchExists)
                throw new ArgumentException("Branch not found.", nameof(branchId));

            var setting = await _context.BranchBarcodeSettings
                .FirstOrDefaultAsync(s => s.BranchId == branchId && s.StoreId == storeId.Value);

            if (setting == null)
            {
                setting = new BranchBarcodeSetting
                {
                    BranchId = branchId,
                    StoreId = storeId.Value,
                    BarcodePrefix = "BAR",
                    StartingNumber = 1
                };

                _context.BranchBarcodeSettings.Add(setting);
                await _context.SaveChangesAsync();
            }

            var branchItems = await _context.Items
                .Where(i => i.BranchId == branchId && i.StoreId == storeId.Value)
                .ToListAsync();

            var existingItemBarcodes = await _context.Items
                .Where(i => i.StoreId == storeId.Value && !string.IsNullOrWhiteSpace(i.Barcode))
                .Select(i => i.Barcode!)
                .ToListAsync();

            var existingVariantBarcodes = await _context.ItemVariants
                .Where(v => v.StoreId == storeId.Value && !string.IsNullOrWhiteSpace(v.Barcode))
                .Select(v => v.Barcode!)
                .ToListAsync();

            var usedBarcodes = new HashSet<string>(
                existingItemBarcodes
                    .Concat(existingVariantBarcodes)
                    .Select(b => b.Trim()),
                StringComparer.OrdinalIgnoreCase);

            var updatedItems = 0;

            foreach (var item in branchItems)
            {
                if (!string.IsNullOrWhiteSpace(item.Barcode))
                {
                    usedBarcodes.Add(item.Barcode.Trim());
                    continue;
                }

                string generatedBarcode;
                do
                {
                    generatedBarcode = $"{setting.BarcodePrefix}{setting.StartingNumber}";
                    setting.StartingNumber++;
                }
                while (usedBarcodes.Contains(generatedBarcode));

                item.Barcode = generatedBarcode;
                usedBarcodes.Add(generatedBarcode);
                updatedItems++;
            }

            setting.UpdatedAt = DateTime.Now;
            await _context.SaveChangesAsync();
            _categoryService.InvalidateCache();

            return new AutoBarcodeSetupResultDto
            {
                BranchId = branchId,
                TotalItems = branchItems.Count,
                UpdatedItems = updatedItems,
                SkippedItems = branchItems.Count - updatedItems,
                BarcodePrefix = setting.BarcodePrefix,
                NextStartingNumber = setting.StartingNumber
            };
        }

        // ============================================
        // ADDITIONAL BARCODE METHODS
        // ============================================

        public async Task<List<AdditionalBarcodeDto>> GetAdditionalBarcodesAsync(int itemId)
        {
            var item = await repository.GetByIdAsync(itemId);
            if (item == null) return new List<AdditionalBarcodeDto>();

            var result = new List<AdditionalBarcodeDto>();

            if (!string.IsNullOrEmpty(item.Barcode))
            {
                result.Add(new AdditionalBarcodeDto { Id = 0, ItemId = itemId, Barcode = item.Barcode });
            }

            var additional = await _context.AdditionalBarcodes
                .Where(ab => ab.ItemId == itemId)
                .Select(ab => new AdditionalBarcodeDto { Id = ab.Id, ItemId = ab.ItemId, Barcode = ab.Barcode })
                .ToListAsync();

            result.AddRange(additional);
            return result;
        }

        public async Task<AdditionalBarcodeDto> AddAdditionalBarcodeAsync(int itemId, CreateAdditionalBarcodeDto dto)
        {
            var item = await repository.GetByIdAsync(itemId);
            if (item == null) throw new ArgumentException("Item not found");

            var barcode = dto.Barcode.Trim();
            if (string.IsNullOrEmpty(barcode)) throw new ArgumentException("Barcode cannot be empty");

            var storeId = _tenantService.GetCurrentStoreId();

            // Check against Item.Barcode
            var existsOnItem = await _context.Items
                .Where(i => i.StoreId == storeId && i.Barcode != null && i.Barcode.Trim().ToLower() == barcode.ToLower())
                .AnyAsync();
            if (existsOnItem) throw new InvalidOperationException($"Barcode '{barcode}' already exists on an item.");

            // Check against ItemVariant.Barcode
            var existsOnVariant = await _context.ItemVariants
                .Where(v => v.Item != null && v.Item.StoreId == storeId && v.Barcode != null && v.Barcode.Trim().ToLower() == barcode.ToLower())
                .AnyAsync();
            if (existsOnVariant) throw new InvalidOperationException($"Barcode '{barcode}' already exists on a variant.");

            // Check against AdditionalBarcodes
            var existsAdditional = await _context.AdditionalBarcodes
                .Where(ab => ab.StoreId == storeId && ab.Barcode.Trim().ToLower() == barcode.ToLower())
                .AnyAsync();
            if (existsAdditional) throw new InvalidOperationException($"Barcode '{barcode}' already exists as an additional barcode.");

            var entity = new AdditionalBarcode
            {
                ItemId = itemId,
                Barcode = barcode,
                StoreId = storeId
            };
            _context.AdditionalBarcodes.Add(entity);
            await _context.SaveChangesAsync();

            return new AdditionalBarcodeDto { Id = entity.Id, ItemId = entity.ItemId, Barcode = entity.Barcode };
        }

        public async Task<bool> UpdateAdditionalBarcodeAsync(int id, UpdateAdditionalBarcodeDto dto)
        {
            var entity = await _context.AdditionalBarcodes.FindAsync(id);
            if (entity == null) return false;

            var barcode = dto.Barcode.Trim();
            if (string.IsNullOrEmpty(barcode)) throw new ArgumentException("Barcode cannot be empty");

            var storeId = _tenantService.GetCurrentStoreId();

            var existsOnItem = await _context.Items
                .Where(i => i.StoreId == storeId && i.Barcode != null && i.Barcode.Trim().ToLower() == barcode.ToLower())
                .AnyAsync();
            if (existsOnItem) throw new InvalidOperationException($"Barcode '{barcode}' already exists on an item.");

            var existsOnVariant = await _context.ItemVariants
                .Where(v => v.Item != null && v.Item.StoreId == storeId && v.Barcode != null && v.Barcode.Trim().ToLower() == barcode.ToLower())
                .AnyAsync();
            if (existsOnVariant) throw new InvalidOperationException($"Barcode '{barcode}' already exists on a variant.");

            var existsAdditional = await _context.AdditionalBarcodes
                .Where(ab => ab.StoreId == storeId && ab.Id != id && ab.Barcode.Trim().ToLower() == barcode.ToLower())
                .AnyAsync();
            if (existsAdditional) throw new InvalidOperationException($"Barcode '{barcode}' already exists as an additional barcode.");

            entity.Barcode = barcode;
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAdditionalBarcodeAsync(int id)
        {
            var entity = await _context.AdditionalBarcodes.FindAsync(id);
            if (entity == null) return false;

            _context.AdditionalBarcodes.Remove(entity);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
