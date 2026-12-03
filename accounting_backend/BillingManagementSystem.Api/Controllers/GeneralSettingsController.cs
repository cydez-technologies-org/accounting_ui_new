using BillingManagementSystem.Application.Dtos.GeneralSettings;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class GeneralSettingsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;
        private readonly IMemoryCache _cache;
        private readonly ICategoryService _categoryService;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
        private const string CacheKeyPrefix = "GeneralSettings_";

        public GeneralSettingsController(ApplicationDbContext context, ITenantService tenantService, IMemoryCache cache, ICategoryService categoryService)
        {
            _context = context;
            _tenantService = tenantService;
            _cache = cache;
            _categoryService = categoryService;
        }

        // GET: api/GeneralSettings - Returns all branches with their settings
        [HttpGet]
        public async Task<ActionResult<List<GeneralSettingsDto>>> Get()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var branchId = _tenantService.GetCurrentBranchId();

            var cacheKey = $"{CacheKeyPrefix}{storeId}_{branchId}";
            if (_cache.TryGetValue(cacheKey, out List<GeneralSettingsDto>? cached) && cached != null)
                return Ok(cached);

            // If branchId is set, show only that branch; otherwise show all active branches
            var branchQuery = _context.Branches
                .Where(b => b.StoreId == storeId && b.Status == "Active");

            if (branchId.HasValue)
                branchQuery = branchQuery.Where(b => b.Id == branchId.Value);

            var branches = await branchQuery.ToListAsync();

            // Get settings for the relevant branches
            var branchIds = branches.Select(b => b.Id).ToList();
            var allSettings = await _context.GeneralSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId))
                .ToListAsync();

            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);

            // Get order types for this store
            var orderTypes = await _context.OrderTypes
                .Where(o => o.StoreId == storeId)
                .OrderBy(o => o.SortOrder)
                .ThenBy(o => o.Name)
                .Select(o => new OrderTypeSettingDto
                {
                    Id = o.Id,
                    Name = o.Name,
                    IsActive = o.IsActive,
                    SortOrder = o.SortOrder
                })
                .ToListAsync();

            var result = branches.Select(branch =>
            {
                var settings = settingsDict.ContainsKey(branch.Id) ? settingsDict[branch.Id] : null;
                return new GeneralSettingsDto
                {
                    BranchId = branch.Id,
                    BranchName = branch.BranchName,
                    RegionalLanguage = branch.RegionalLanguage,
                    SwitchToRegionalLanguage = settings?.SwitchToRegionalLanguage ?? false,
                    NegativeStockEntry = settings?.NegativeStockEntry ?? true,
                    ShowCashReceived = settings?.ShowCashReceived ?? false,
                    ShowCashBalance = settings?.ShowCashBalance ?? false,
                    ReceiptPreview = settings?.ReceiptPreview ?? false,
                    PrintPreviewScreen = settings?.PrintPreviewScreen ?? false,
                    ShowVariantType = settings?.ShowVariantType ?? false,
                    KotReceiptPrintCount = settings?.KotReceiptPrintCount ?? 1,
                    CashReceiptPrintCount = settings?.CashReceiptPrintCount ?? 1,
                    DineinReceiptPrintCount = settings?.DineinReceiptPrintCount ?? 1,
                    DineinAcReceiptPrintCount = settings?.DineinAcReceiptPrintCount ?? 1,
                    TakeawayReceiptPrintCount = settings?.TakeawayReceiptPrintCount ?? 1,
                    DeliveryReceiptPrintCount = settings?.DeliveryReceiptPrintCount ?? 1,
                    QuickBillReceiptPrintCount = settings?.QuickBillReceiptPrintCount ?? 1,
                    SendKotToKitchen = settings?.SendKotToKitchen ?? true,
                    TakeawayKotToKitchen = settings?.TakeawayKotToKitchen ?? true,
                    DeliveryKotToKitchen = settings?.DeliveryKotToKitchen ?? true,
                    QuickBillKotToKitchen = settings?.QuickBillKotToKitchen ?? true,
                    SendCashReceipt = settings?.SendCashReceipt ?? true,
                    EnableTakeawayUpdate = settings?.EnableTakeawayUpdate ?? true,
                    TableOrderWaitTime = settings?.TableOrderWaitTime ?? 30,
                    ShopOpeningTime = settings?.ShopOpeningTime?.ToString(@"hh\:mm"),
                    KotSettleBillPrint = settings?.KotSettleBillPrint ?? false,
                    RentalMode = settings?.RentalMode ?? false,
                    RentalItemShowSale = settings?.RentalItemShowSale ?? false,
                    CashDiscount = settings?.CashDiscount ?? false,
                    InvoiceDiscount = settings?.InvoiceDiscount ?? false,
                    PurchaseInvoiceDiscount = settings?.PurchaseInvoiceDiscount ?? false,
                    InvoiceLanguage = settings?.InvoiceLanguage ?? "English",
                    OrderTypeSettings = orderTypes
                };
            }).ToList();

            _cache.Set(cacheKey, result, CacheDuration);
            return Ok(result);
        }

        // POST: api/GeneralSettings - Bulk create or update settings for multiple branches
        [HttpPost]
        public async Task<ActionResult<List<GeneralSettingsDto>>> Save([FromBody] List<CreateUpdateGeneralSettingsDto> dtoList)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var branchIds = dtoList.Select(d => d.BranchId).ToList();

            // Get existing settings for these branches
            var existingSettings = await _context.GeneralSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId))
                .ToListAsync();

            var existingDict = existingSettings.ToDictionary(s => s.BranchId, s => s);

            foreach (var dto in dtoList)
            {
                if (existingDict.ContainsKey(dto.BranchId))
                {
                    // Update existing
                    var settings = existingDict[dto.BranchId];
                    settings.SwitchToRegionalLanguage = dto.SwitchToRegionalLanguage;
                    settings.NegativeStockEntry = dto.NegativeStockEntry;
                    settings.ShowCashReceived = dto.ShowCashReceived;
                    settings.ShowCashBalance = dto.ShowCashBalance;
                    settings.ReceiptPreview = dto.ReceiptPreview;
                    settings.PrintPreviewScreen = dto.PrintPreviewScreen;
                    settings.ShowVariantType = dto.ShowVariantType;
                    settings.KotReceiptPrintCount = dto.KotReceiptPrintCount;
                    settings.CashReceiptPrintCount = dto.CashReceiptPrintCount;
                    settings.DineinReceiptPrintCount = dto.DineinReceiptPrintCount;
                    settings.DineinAcReceiptPrintCount = dto.DineinAcReceiptPrintCount;
                    settings.TakeawayReceiptPrintCount = dto.TakeawayReceiptPrintCount;
                    settings.DeliveryReceiptPrintCount = dto.DeliveryReceiptPrintCount;
                    settings.QuickBillReceiptPrintCount = dto.QuickBillReceiptPrintCount;
                    settings.SendKotToKitchen = dto.SendKotToKitchen;
                    settings.TakeawayKotToKitchen = dto.TakeawayKotToKitchen;
                    settings.DeliveryKotToKitchen = dto.DeliveryKotToKitchen;
                    settings.QuickBillKotToKitchen = dto.QuickBillKotToKitchen;
                    settings.SendCashReceipt = dto.SendCashReceipt;
                    settings.EnableTakeawayUpdate = dto.EnableTakeawayUpdate;
                    settings.TableOrderWaitTime = dto.TableOrderWaitTime;
                    settings.ShopOpeningTime = !string.IsNullOrEmpty(dto.ShopOpeningTime) ? TimeSpan.Parse(dto.ShopOpeningTime) : null;
                    settings.KotSettleBillPrint = dto.KotSettleBillPrint;
                    settings.RentalMode = dto.RentalMode;
                    settings.RentalItemShowSale = dto.RentalItemShowSale;
                    settings.CashDiscount = dto.CashDiscount;
                    settings.InvoiceDiscount = dto.InvoiceDiscount;
                    settings.PurchaseInvoiceDiscount = dto.PurchaseInvoiceDiscount;
                    settings.InvoiceLanguage = dto.InvoiceLanguage;
                    settings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }
                else
                {
                    // Create new
                    var settings = new GeneralSettings
                    {
                        StoreId = storeId.Value,
                        BranchId = dto.BranchId,
                        SwitchToRegionalLanguage = dto.SwitchToRegionalLanguage,
                        NegativeStockEntry = dto.NegativeStockEntry,
                        ShowCashReceived = dto.ShowCashReceived,
                        ShowCashBalance = dto.ShowCashBalance,
                        ReceiptPreview = dto.ReceiptPreview,
                        PrintPreviewScreen = dto.PrintPreviewScreen,
                        ShowVariantType = dto.ShowVariantType,
                        KotReceiptPrintCount = dto.KotReceiptPrintCount,
                        CashReceiptPrintCount = dto.CashReceiptPrintCount,
                        DineinReceiptPrintCount = dto.DineinReceiptPrintCount,
                        DineinAcReceiptPrintCount = dto.DineinAcReceiptPrintCount,
                        TakeawayReceiptPrintCount = dto.TakeawayReceiptPrintCount,
                        DeliveryReceiptPrintCount = dto.DeliveryReceiptPrintCount,
                        QuickBillReceiptPrintCount = dto.QuickBillReceiptPrintCount,
                        SendKotToKitchen = dto.SendKotToKitchen,
                        TakeawayKotToKitchen = dto.TakeawayKotToKitchen,
                        DeliveryKotToKitchen = dto.DeliveryKotToKitchen,
                        QuickBillKotToKitchen = dto.QuickBillKotToKitchen,
                        SendCashReceipt = dto.SendCashReceipt,
                        EnableTakeawayUpdate = dto.EnableTakeawayUpdate,
                        TableOrderWaitTime = dto.TableOrderWaitTime,
                        ShopOpeningTime = !string.IsNullOrEmpty(dto.ShopOpeningTime) ? TimeSpan.Parse(dto.ShopOpeningTime) : null,
                        KotSettleBillPrint = dto.KotSettleBillPrint,
                        RentalMode = dto.RentalMode,
                        RentalItemShowSale = dto.RentalItemShowSale,
                        CashDiscount = dto.CashDiscount,
                        InvoiceDiscount = dto.InvoiceDiscount,
                        PurchaseInvoiceDiscount = dto.PurchaseInvoiceDiscount,
                        InvoiceLanguage = dto.InvoiceLanguage,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _context.GeneralSettings.Add(settings);
                }
            }

            await _context.SaveChangesAsync();

            // Update order type active/inactive status
            var firstDto = dtoList.FirstOrDefault();
            if (firstDto?.OrderTypeSettings != null && firstDto.OrderTypeSettings.Any())
            {
                var orderTypeIds = firstDto.OrderTypeSettings.Select(o => o.Id).ToList();
                var orderTypes = await _context.OrderTypes
                    .Where(o => o.StoreId == storeId && orderTypeIds.Contains(o.Id))
                    .ToListAsync();

                foreach (var ot in orderTypes)
                {
                    var update = firstDto.OrderTypeSettings.FirstOrDefault(u => u.Id == ot.Id);
                    if (update != null)
                        ot.IsActive = update.IsActive;
                }

                await _context.SaveChangesAsync();
            }

            // Invalidate cache for this store (all branch combinations)
            var allBranchIds = dtoList.Select(d => d.BranchId).ToList();
            foreach (var bid in allBranchIds)
                _cache.Remove($"{CacheKeyPrefix}{storeId}_{bid}");
            _cache.Remove($"{CacheKeyPrefix}{storeId}_");

            // Invalidate category cache so negativeStockEntry/switchToRegionalLanguage are refreshed
            _categoryService.InvalidateCache();

            // Get branches for response
            var branches = await _context.Branches
                .Where(b => branchIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => new { b.BranchName, b.RegionalLanguage });

            // Refresh settings
            var updatedSettings = await _context.GeneralSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId))
                .ToListAsync();

            // Get current order types for response
            var currentOrderTypes = await _context.OrderTypes
                .Where(o => o.StoreId == storeId)
                .OrderBy(o => o.SortOrder)
                .ThenBy(o => o.Name)
                .Select(o => new OrderTypeSettingDto
                {
                    Id = o.Id,
                    Name = o.Name,
                    IsActive = o.IsActive,
                    SortOrder = o.SortOrder
                })
                .ToListAsync();

            var result = updatedSettings.Select(s => new GeneralSettingsDto
            {
                BranchId = s.BranchId,
                BranchName = branches.ContainsKey(s.BranchId) ? branches[s.BranchId].BranchName : null,
                RegionalLanguage = branches.ContainsKey(s.BranchId) ? branches[s.BranchId].RegionalLanguage : null,
                SwitchToRegionalLanguage = s.SwitchToRegionalLanguage,
                NegativeStockEntry = s.NegativeStockEntry,
                ShowCashReceived = s.ShowCashReceived,
                ShowCashBalance = s.ShowCashBalance,
                ReceiptPreview = s.ReceiptPreview,
                PrintPreviewScreen = s.PrintPreviewScreen,
                ShowVariantType = s.ShowVariantType,
                KotReceiptPrintCount = s.KotReceiptPrintCount,
                CashReceiptPrintCount = s.CashReceiptPrintCount,
                DineinReceiptPrintCount = s.DineinReceiptPrintCount,
                DineinAcReceiptPrintCount = s.DineinAcReceiptPrintCount,
                TakeawayReceiptPrintCount = s.TakeawayReceiptPrintCount,
                DeliveryReceiptPrintCount = s.DeliveryReceiptPrintCount,
                QuickBillReceiptPrintCount = s.QuickBillReceiptPrintCount,
                SendKotToKitchen = s.SendKotToKitchen,
                TakeawayKotToKitchen = s.TakeawayKotToKitchen,
                DeliveryKotToKitchen = s.DeliveryKotToKitchen,
                QuickBillKotToKitchen = s.QuickBillKotToKitchen,
                SendCashReceipt = s.SendCashReceipt,
                EnableTakeawayUpdate = s.EnableTakeawayUpdate,
                TableOrderWaitTime = s.TableOrderWaitTime,
                ShopOpeningTime = s.ShopOpeningTime?.ToString(@"hh\:mm"),
                KotSettleBillPrint = s.KotSettleBillPrint,
                RentalMode = s.RentalMode,
                RentalItemShowSale = s.RentalItemShowSale,
                CashDiscount = s.CashDiscount,
                InvoiceDiscount = s.InvoiceDiscount,
                PurchaseInvoiceDiscount = s.PurchaseInvoiceDiscount,
                InvoiceLanguage = s.InvoiceLanguage,
                OrderTypeSettings = currentOrderTypes
            }).ToList();

            return Ok(result);
        }
    }
}
