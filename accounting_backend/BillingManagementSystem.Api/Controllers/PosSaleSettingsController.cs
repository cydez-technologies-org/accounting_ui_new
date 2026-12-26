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
    public class PosSaleSettingsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public PosSaleSettingsController(ApplicationDbContext context, ITenantService tenantService)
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

            var result = branches.Select(branch =>
            {
                var settings = settingsDict.ContainsKey(branch.Id) ? settingsDict[branch.Id] : null;
                return new
                {
                    branchId = branch.Id,
                    branchName = branch.BranchName,
                    cashDiscount = settings?.CashDiscount ?? false,
                    invoiceDiscount = settings?.InvoiceDiscount ?? false,
                    salesmanSelection = settings?.SalesmanSelection ?? false,
                    weighingScaleReading = settings?.WeighingScaleReading ?? false,
                    waiterAllowSettleBill = settings?.WaiterAllowSettleBill ?? false,
                    gridSalesValueInclusive = settings?.GridSalesValueInclusive ?? true,
                    transportDetailsMode = settings?.TransportDetailsMode ?? false,
                    billAmountRoundOff = settings?.BillAmountRoundOff ?? false,
                    iceProductionMode = settings?.IceProductionMode ?? false,
                    serviceCharge = settings?.ServiceCharge ?? false,
                    cashDiscountInGenerateBill = settings?.CashDiscountInGenerateBill ?? false
                };
            }).ToList();

            return Ok(result);
        }

        [HttpPost]
        public async Task<ActionResult> Save([FromBody] List<PosSaleSettingsDto> dtoList)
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
                    settings.CashDiscount = dto.CashDiscount;
                    settings.InvoiceDiscount = dto.InvoiceDiscount;
                    settings.SalesmanSelection = dto.SalesmanSelection;
                    settings.WeighingScaleReading = dto.WeighingScaleReading;
                    settings.WaiterAllowSettleBill = dto.WaiterAllowSettleBill;
                    settings.GridSalesValueInclusive = dto.GridSalesValueInclusive;
                    settings.TransportDetailsMode = dto.TransportDetailsMode;
                    settings.BillAmountRoundOff = dto.BillAmountRoundOff;
                    settings.IceProductionMode = dto.IceProductionMode;
                    settings.ServiceCharge = dto.ServiceCharge ?? settings.ServiceCharge;
                    settings.CashDiscountInGenerateBill = dto.CashDiscountInGenerateBill ?? settings.CashDiscountInGenerateBill;
                    settings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }
                else
                {
                    var settings = new GeneralSettings
                    {
                        StoreId = storeId.Value,
                        BranchId = dto.BranchId,
                        CashDiscount = dto.CashDiscount,
                        InvoiceDiscount = dto.InvoiceDiscount,
                        SalesmanSelection = dto.SalesmanSelection,
                        WeighingScaleReading = dto.WeighingScaleReading,
                        WaiterAllowSettleBill = dto.WaiterAllowSettleBill,
                        GridSalesValueInclusive = dto.GridSalesValueInclusive,
                        TransportDetailsMode = dto.TransportDetailsMode,
                        BillAmountRoundOff = dto.BillAmountRoundOff,
                        IceProductionMode = dto.IceProductionMode,
                        ServiceCharge = dto.ServiceCharge ?? false,
                        CashDiscountInGenerateBill = dto.CashDiscountInGenerateBill ?? false,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _context.GeneralSettings.Add(settings);
                }
            }

            await _context.SaveChangesAsync();

            var branches = await _context.Branches
                .Where(b => branchIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            var updatedSettings = await _context.GeneralSettings
                .Where(s => s.StoreId == storeId && branchIds.Contains(s.BranchId))
                .ToListAsync();

            var result = updatedSettings.Select(s => new
            {
                branchId = s.BranchId,
                branchName = branches.ContainsKey(s.BranchId) ? branches[s.BranchId] : null,
                cashDiscount = s.CashDiscount,
                invoiceDiscount = s.InvoiceDiscount,
                salesmanSelection = s.SalesmanSelection,
                weighingScaleReading = s.WeighingScaleReading,
                waiterAllowSettleBill = s.WaiterAllowSettleBill,
                gridSalesValueInclusive = s.GridSalesValueInclusive,
                transportDetailsMode = s.TransportDetailsMode,
                billAmountRoundOff = s.BillAmountRoundOff,
                iceProductionMode = s.IceProductionMode,
                serviceCharge = s.ServiceCharge,
                cashDiscountInGenerateBill = s.CashDiscountInGenerateBill
            }).ToList();

            return Ok(new { message = "POS sale settings updated successfully", data = result });
        }
    }

    public class PosSaleSettingsDto
    {
        public int BranchId { get; set; }
        public bool CashDiscount { get; set; }
        public bool InvoiceDiscount { get; set; }
        public bool SalesmanSelection { get; set; }
        public bool WeighingScaleReading { get; set; }
        public bool WaiterAllowSettleBill { get; set; }
        public bool GridSalesValueInclusive { get; set; } = true;
        public bool TransportDetailsMode { get; set; } = false;
        public bool BillAmountRoundOff { get; set; } = false;
        public bool IceProductionMode { get; set; } = false;
        // Nullable so older clients that don't send it don't reset the saved value
        public bool? ServiceCharge { get; set; }
        public bool? CashDiscountInGenerateBill { get; set; }
    }
}
