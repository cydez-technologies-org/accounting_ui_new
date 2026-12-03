using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class ActivityLogController(
        IActivityLogService activityLogService,
        ITenantService tenantService,
        ApplicationDbContext db) : ControllerBase
    {
        /// <summary>
        /// Track a frontend action (print, discount, price override, etc.)
        /// Accessible by any authenticated user.
        /// </summary>
        [HttpPost("track")]
        public async Task<IActionResult> TrackAction([FromBody] TrackActionDto dto)
        {
            try
            {
                await activityLogService.LogAsync(dto.Action, dto.Description, dto.EntityType, dto.EntityId);
                return Ok();
            }
            catch
            {
                return Ok(); // Never fail the caller
            }
        }

        /// <summary>
        /// Get activity logs for the current store. Only accessible by Administrator.
        /// </summary>
        [Authorize(Roles = "Administrator")]
        [HttpGet]
        public async Task<IActionResult> GetLogs(
            [FromQuery] string? userId,
            [FromQuery] string? action,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] string? search,
            [FromQuery] int? branchId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return BadRequest(new { Message = "Store context not found." });

            var filter = new ActivityLogFilter
            {
                StoreId = storeId.Value,
                BranchId = branchId,
                UserId = userId,
                Action = action,
                FromDate = fromDate,
                ToDate = toDate,
                Search = search,
                Page = page,
                PageSize = Math.Min(pageSize, 100)
            };

            var result = await activityLogService.GetLogsAsync(filter);
            return Ok(result);
        }

        /// <summary>
        /// Get distinct action types for filter dropdown.
        /// </summary>
        [Authorize(Roles = "Administrator")]
        [HttpGet("actions")]
        public IActionResult GetActionTypes()
        {
            var actions = new[]
            {
                "Login", "Logout", "FailedLogin",
                "CreateSale", "UpdateSale", "DeleteSale", "QuickBill",
                "CreateInvoice", "UpdateInvoice", "DeleteInvoice", "BulkDeleteInvoice",
                "CreatePurchase", "UpdatePurchase", "DeletePurchase",
                "CreatePurchaseOrder", "UpdatePurchaseOrder", "DeletePurchaseOrder",
                "CreatePurchaseReturn", "UpdatePurchaseReturn", "DeletePurchaseReturn",
                "CreateItem", "UpdateItem", "DeleteItem",
                "CreateCustomer", "UpdateCustomer", "DeleteCustomer",
                "CreateVendor", "UpdateVendor", "DeleteVendor",
                "CreateUser", "UpdateUser", "DeleteUser",
                "ChangePassword",
                "CreateLedger", "UpdateLedger", "DeleteLedger",
                "CreateCategory", "UpdateCategory", "DeleteCategory",
                "CreateManufacturer", "UpdateManufacturer", "DeleteManufacturer",
                "CreateSalesReturn", "UpdateSalesReturn", "DeleteSalesReturn", "SalesReturn",
                "CreateQuotation", "UpdateQuotation", "DeleteQuotation",
                "CreateOpeningStock", "StockAdjustment",
                "CreateReceiptNote", "UpdateReceiptNote", "DeleteReceiptNote",
                "CreateDeliveryNote", "UpdateDeliveryNote", "DeleteDeliveryNote",
                "CreatePaymentVoucher", "UpdatePaymentVoucher", "DeletePaymentVoucher",
                "CreateReceiptVoucher", "UpdateReceiptVoucher", "DeleteReceiptVoucher",
                "UpdateSettings", "CreateBranch",
                "GenerateKOT", "SettleKOT",
                "PrintReceipt", "PrintInvoice", "PrintKOT",
                "ApplyDiscount", "PriceOverride",
                "CancelKOTItem", "CancelKOT",
                "CashDrawerOpen",
                // CRM - masters
                "CreateCrmLeadStage", "UpdateCrmLeadStage", "DeleteCrmLeadStage",
                "CreateCrmLeadPriority", "UpdateCrmLeadPriority", "DeleteCrmLeadPriority",
                "CreateCrmLeadStatus", "UpdateCrmLeadStatus", "DeleteCrmLeadStatus",
                "CreateCrmProposalStage", "UpdateCrmProposalStage", "DeleteCrmProposalStage",
                "CreateCrmProduct", "UpdateCrmProduct",
                "CreateCrmProductCategory", "UpdateCrmProductCategory", "DeleteCrmProductCategory",
                // CRM - leads, tasks, proposals, interactions
                "CreateCrmLead", "UpdateCrmLead", "DeleteCrmLead", "ImportCrmLeads",
                "CloseCrmLead", "OpenCrmLead", "ConvertCrmLead",
                "CreateCrmInteraction", "UpdateCrmInteraction",
                "CreateCrmTask", "UpdateCrmTask", "CompleteCrmTask", "DeleteCrmTask",
                "CreateCrmProposal", "UpdateCrmProposal", "DeleteCrmProposal", "ReviseCrmProposal",
                "UpsertCrmProposalSetting"
            };
            return Ok(actions);
        }

        /// <summary>
        /// Get staff users for filter dropdown.
        /// </summary>
        [Authorize(Roles = "Administrator")]
        [HttpGet("users")]
        public async Task<IActionResult> GetStoreUsers()
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return BadRequest(new { Message = "Store context not found." });

            var users = await db.StoreUsers
                .AsNoTracking()
                .Where(su => su.StoreId == storeId.Value)
                .Include(su => su.User)
                .Select(su => new
                {
                    su.UserId,
                    FullName = su.User != null ? su.User.FullName : "",
                    Email = su.User != null ? su.User.Email : ""
                })
                .ToListAsync();

            return Ok(users);
        }
    }

    public class TrackActionDto
    {
        public string Action { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? EntityType { get; set; }
        public string? EntityId { get; set; }
    }
}
