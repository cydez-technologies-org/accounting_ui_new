using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PurchaseSettingsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public PurchaseSettingsController(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        [HttpGet]
        public async Task<ActionResult> Get()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var branchId = _tenantService.GetCurrentBranchId();

            var branchQuery = _context.Branches
                .Where(b => b.StoreId == storeId && b.Status == "Active");

            if (branchId.HasValue)
                branchQuery = branchQuery.Where(b => b.Id == branchId.Value);

            var branches = await branchQuery.ToListAsync();
            var branchIds = branches.Select(b => b.Id).ToList();

            var allSettings = await _context.GeneralSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId))
                .ToListAsync();

            var settingsDict = allSettings.ToDictionary(s => s.BranchId, s => s);

            var invoiceSettings = await _context.InvoiceSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId ?? 0))
                .ToListAsync();

            var invoiceDict = invoiceSettings.ToDictionary(s => s.BranchId ?? 0, s => s);

            var result = branches.Select(branch =>
            {
                var settings = settingsDict.ContainsKey(branch.Id) ? settingsDict[branch.Id] : null;
                var inv = invoiceDict.ContainsKey(branch.Id) ? invoiceDict[branch.Id] : null;
                return new
                {
                    branchId = branch.Id,
                    branchName = branch.BranchName,
                    purchaseInvoiceDiscount = settings?.PurchaseInvoiceDiscount ?? false,
                    purchasePrefix = inv?.PurchasePrefix ?? "",
                    purchaseLastNumber = inv?.PurchaseLastNumber ?? 0,
                    localpurchaseInvoicePrefix = inv?.LocalPurchaseInvoicePrefix ?? "",
                    localpurchaseLastNumber = inv?.LocalPurchaseLastNumber ?? 0,
                    textilepurchaseBarcodePrefix = inv?.TextilePurchaseBarcodePrefix ?? "",
                    textilepurchaseBarcodeLastNumber = inv?.TextilePurchaseBarcodeLastNumber ?? 0
                };
            }).ToList();

            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult> Save([FromBody] List<PurchaseSettingsDto> dtoList)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var branchIds = dtoList.Select(d => d.BranchId).ToList();

            var existingSettings = await _context.GeneralSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId))
                .ToListAsync();

            var existingDict = existingSettings.ToDictionary(s => s.BranchId, s => s);

            foreach (var dto in dtoList)
            {
                if (existingDict.ContainsKey(dto.BranchId))
                {
                    var settings = existingDict[dto.BranchId];
                    settings.PurchaseInvoiceDiscount = dto.PurchaseInvoiceDiscount;
                    settings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }
                else
                {
                    var settings = new GeneralSettings
                    {
                        StoreId = storeId.Value,
                        BranchId = dto.BranchId,
                        PurchaseInvoiceDiscount = dto.PurchaseInvoiceDiscount,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _context.GeneralSettings.Add(settings);
                }

                // Update purchase prefix/lastNumber in InvoiceSettings
                var invSettings = await _context.InvoiceSettings
                    .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == dto.BranchId);
                if (invSettings != null)
                {
                    invSettings.PurchasePrefix = dto.PurchasePrefix;
                    invSettings.PurchaseLastNumber = dto.PurchaseLastNumber;
                    invSettings.LocalPurchaseInvoicePrefix = dto.LocalPurchaseInvoicePrefix;
                    invSettings.LocalPurchaseLastNumber = dto.LocalPurchaseLastNumber;
                    invSettings.TextilePurchaseBarcodePrefix = dto.TextilePurchaseBarcodePrefix;
                    invSettings.TextilePurchaseBarcodeLastNumber = dto.TextilePurchaseBarcodeLastNumber;
                    invSettings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }
                else
                {
                    _context.InvoiceSettings.Add(new InvoiceSettings
                    {
                        StoreId = storeId,
                        BranchId = dto.BranchId,
                        PurchasePrefix = dto.PurchasePrefix,
                        PurchaseLastNumber = dto.PurchaseLastNumber,
                        LocalPurchaseInvoicePrefix = dto.LocalPurchaseInvoicePrefix,
                        LocalPurchaseLastNumber = dto.LocalPurchaseLastNumber,
                        TextilePurchaseBarcodePrefix = dto.TextilePurchaseBarcodePrefix,
                        TextilePurchaseBarcodeLastNumber = dto.TextilePurchaseBarcodeLastNumber,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    });
                }
            }

            await _context.SaveChangesAsync();

            var branches = await _context.Branches
                .Where(b => branchIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            var updatedSettings = await _context.GeneralSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId))
                .ToListAsync();

            var invoiceSettingsDict = await _context.InvoiceSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId ?? 0))
                .ToDictionaryAsync(s => s.BranchId ?? 0, s => s);

            var result = updatedSettings.Select(s => new
            {
                branchId = s.BranchId,
                branchName = branches.ContainsKey(s.BranchId) ? branches[s.BranchId] : null,
                purchaseInvoiceDiscount = s.PurchaseInvoiceDiscount,
                purchasePrefix = invoiceSettingsDict.GetValueOrDefault(s.BranchId)?.PurchasePrefix ?? "",
                purchaseLastNumber = invoiceSettingsDict.GetValueOrDefault(s.BranchId)?.PurchaseLastNumber ?? 0,
                localpurchaseInvoicePrefix = invoiceSettingsDict.GetValueOrDefault(s.BranchId)?.LocalPurchaseInvoicePrefix ?? "",
                localpurchaseLastNumber = invoiceSettingsDict.GetValueOrDefault(s.BranchId)?.LocalPurchaseLastNumber ?? 0,
                textilepurchaseBarcodePrefix = invoiceSettingsDict.GetValueOrDefault(s.BranchId)?.TextilePurchaseBarcodePrefix ?? "",
                textilepurchaseBarcodeLastNumber = invoiceSettingsDict.GetValueOrDefault(s.BranchId)?.TextilePurchaseBarcodeLastNumber ?? 0
            }).ToList();

            return Ok(new { message = "Purchase settings updated successfully", data = result });
        }
    }

    public class PurchaseSettingsDto
    {
        public int BranchId { get; set; }
        public bool PurchaseInvoiceDiscount { get; set; }
        public string? PurchasePrefix { get; set; }
        public int PurchaseLastNumber { get; set; }
        public string? LocalPurchaseInvoicePrefix { get; set; }
        public int LocalPurchaseLastNumber { get; set; }
        public string? TextilePurchaseBarcodePrefix { get; set; }
        public int TextilePurchaseBarcodeLastNumber { get; set; }
    }
}
