using BillingManagementSystem.Application.Dtos.Invoice;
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
    [Route("api/invoice-settings")]
    public class InvoiceSettingsController(ApplicationDbContext db, ITenantService tenantService, ILogger<InvoiceSettingsController> logger) : ControllerBase
    {
        [Authorize]
        [HttpGet]
        public async Task<ActionResult<InvoiceSettingsDto>> Get()
        {
            try
            {
                var storeId = tenantService.GetCurrentStoreId();
                var branchId = tenantService.GetCurrentBranchId();

                var settings = await GetSettingsAsync(storeId, branchId);

                return Ok(new InvoiceSettingsDto
                {
                    Prefix = settings?.Prefix ?? "INV",
                    LastNumber = settings?.LastNumber ?? 0
                });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error retrieving invoice settings");
                return StatusCode(500, new { message = "An error occurred while retrieving invoice settings" });
            }
        }

        [Authorize]
        [HttpPut]
        public async Task<ActionResult<InvoiceSettingsDto>> Update([FromBody] UpdateInvoiceSettingsDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            try
            {
                var storeId = tenantService.GetCurrentStoreId();
                var branchId = tenantService.GetCurrentBranchId();

                var settings = await GetSettingsAsync(storeId, branchId);

                if (settings == null)
                {
                    settings = new InvoiceSettings
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
                    };
                    db.InvoiceSettings.Add(settings);
                }

            settings.Prefix = dto.Prefix;
            settings.LastNumber = dto.LastNumber;
            settings.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await db.SaveChangesAsync();

            return Ok(new InvoiceSettingsDto
            {
                Prefix = settings.Prefix,
                LastNumber = settings.LastNumber
            });
            }
            catch (DbUpdateException ex)
            {
                logger.LogError(ex, "Database error while updating invoice settings");
                return StatusCode(500, new { message = "A database error occurred while updating invoice settings" });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error updating invoice settings");
                return StatusCode(500, new { message = "An error occurred while updating invoice settings" });
            }
        }

        private async Task<InvoiceSettings?> GetSettingsAsync(int? storeId, int? branchId)
        {
            if (storeId == null) return null;

            if (branchId.HasValue)
            {
                var branchSettings = await db.InvoiceSettings
                    .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId);
                if (branchSettings != null) return branchSettings;
            }

            return await db.InvoiceSettings
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == null);
        }
    }
}
