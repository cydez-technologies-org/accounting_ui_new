using BillingManagementSystem.Application.Dtos.Ledger;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class LedgerController(ILedgerService service, ApplicationDbContext db, ITenantService tenantService) : ControllerBase
    {
        [HttpGet("search")]
        public async Task<ActionResult<IEnumerable<LedgerSearchDto>>> Search([FromQuery] string? query, [FromQuery] int? branchId)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var tenantBranchId = tenantService.GetCurrentBranchId();
            var effectiveBranchId = (branchId.HasValue && branchId.Value > 0) ? branchId : tenantBranchId;

            var q = db.Ledgers.AsQueryable();

            if (storeId.HasValue)
                q = q.Where(l => l.StoreId == storeId.Value);
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                q = q.Where(l => l.BranchId == effectiveBranchId.Value || l.BranchId == null);

            if (!string.IsNullOrWhiteSpace(query))
                q = q.Where(l => l.Title.Contains(query));

            var results = await q
                .OrderBy(l => l.Title)
                .Take(50)
                .Select(l => new LedgerSearchDto
                {
                    Id = l.Id,
                    Title = l.Title,
                    LedgerCode = l.LedgerCode,
                    AccountGroupName = l.AccountGroup != null ? l.AccountGroup.GroupName : null
                })
                .ToListAsync();

            return Ok(results);
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<LedgerDto>>> GetAll([FromQuery] int? branchId, [FromQuery] string? search)
        {
            var items = await service.GetAllAsync(branchId, search);
            return Ok(items);
        }

        [HttpGet("branch/{branchId}")]
        public async Task<ActionResult<IEnumerable<LedgerDto>>> GetByBranchId(int branchId)
        {
            var items = await service.GetByBranchIdAsync(branchId);
            return Ok(items);
        }

        [HttpGet("filter")]
        public async Task<ActionResult<IEnumerable<LedgerDto>>> Filter([FromQuery] int branchId, [FromQuery] string? type)
        {
            var items = await service.FilterAsync(branchId, type);
            return Ok(items);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<LedgerDto>> GetById(int id)
        {
            var item = await service.GetByIdAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        [HttpGet("{id}/transactions")]
        public async Task<ActionResult<LedgerTransactionResponse>> GetTransactions(int id, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate, [FromQuery] string? saleType, [FromQuery] string? userId)
        {
            try
            {
                var transactions = await service.GetTransactionsAsync(id, fromDate, toDate, saleType, userId);
                return Ok(transactions);
            }
            catch (ArgumentException ex)
            {
                return NotFound(ex.Message);
            }
        }

        // Backfills the default per-branch "Employee" ledger for every existing branch.
        [HttpPost("ensure-employee-ledgers")]
        public async Task<ActionResult> EnsureEmployeeLedgers()
        {
            await service.EnsureAllEmployeeLedgersAsync();
            return Ok(new { success = true, message = "Employee ledgers ensured for all branches." });
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateLedgerDto dto)
        {
            try
            {
                var created = await service.CreateAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = created.Id }, new { success = true, message = "Ledger created successfully", data = created });
            }
            catch (InvalidOperationException ex)
            {
                return Conflict(new { success = false, message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateLedgerDto dto)
        {
            var updated = await service.UpdateAsync(id, dto);
            if (!updated) return NotFound();
            return NoContent();
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var deleted = await service.DeleteAsync(id);
            if (!deleted) return NotFound();
            return NoContent();
        }
    }
}
