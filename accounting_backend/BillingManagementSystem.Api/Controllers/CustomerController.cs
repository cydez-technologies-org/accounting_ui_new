using BillingManagementSystem.Application.Dtos.Customer;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Serilog;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class CustomerController(ICustomerService service, ApplicationDbContext db, ITenantService tenantService, ILogger<CustomerController> logger) : ControllerBase
    {
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CustomerDto>>> GetAll()
        {
            logger.LogInformation("Getting all customers");
            var items = await service.GetAllAsync();
            logger.LogInformation("Retrieved {Count} customers", items.Count());
            return Ok(items);
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<CustomerDto>> GetById(int id)
        {
            logger.LogInformation("Getting customer by ID: {Id}", id);
            var item = await service.GetByIdAsync(id);
            if (item == null)
            {
                logger.LogWarning("Customer with ID {Id} not found", id);
                return NotFound();
            }

            return Ok(item);
        }

        [HttpPost]
        public async Task<ActionResult> Create(CreateCustomerDto dto)
        {
            logger.LogInformation("Creating new customer: {Name}", dto.Name);
            try
            {
                var created = await service.CreateAsync(dto);
                logger.LogInformation("Customer created with ID: {Id}", created.Id);
                return CreatedAtAction(
                    nameof(GetById),
                    new { id = created.Id },
                    new { success = true, message = "Customer created successfully", data = created }
                );
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Failed to create customer due to validation error");
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateCustomerDto dto)
        {
            logger.LogInformation("Updating customer ID: {Id}", id);
            try
            {
                var updated = await service.UpdateAsync(id, dto);
                if (!updated)
                {
                    logger.LogWarning("Customer with ID {Id} not found for update", id);
                    return NotFound(new { success = false, message = $"Customer with ID {id} not found" });
                }

                logger.LogInformation("Customer ID {Id} updated successfully", id);
                return Ok(new { success = true, message = "Customer updated successfully" });
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Failed to update customer due to validation error");
                return BadRequest(new { success = false, message = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            logger.LogInformation("Deleting customer ID: {Id}", id);
            try
            {
                var deleted = await service.DeleteAsync(id);
                if (!deleted)
                {
                    logger.LogWarning("Customer with ID {Id} not found for deletion", id);
                    return NotFound(new { success = false, message = $"Customer with ID {id} not found" });
                }
                logger.LogInformation("Customer ID {Id} deleted successfully", id);
                return Ok(new { success = true, message = "Customer deleted successfully" });
            }
            catch (InvalidOperationException ex)
            {
                logger.LogWarning(ex, "Customer ID {Id} cannot be deleted due to existing references", id);
                return Conflict(new { success = false, message = ex.Message });
            }
        }

        // POST: api/Customer/{id}/SetOpeningBalance
        [HttpPost("{id}/SetOpeningBalance")]
        public async Task<ActionResult> SetOpeningBalance(int id, [FromBody] SetOpeningBalanceDto dto)
        {
            using var transaction = await db.Database.BeginTransactionAsync();
            try
            {
                var customer = await db.Customers
                    .FilterByTenant(tenantService)
                    .Include(c => c.Ledger)
                    .FirstOrDefaultAsync(c => c.Id == id);

                if (customer == null)
                    return NotFound($"Customer with ID {id} not found");

                // Ensure customer has a ledger
                if (!customer.LedgerId.HasValue)
                {
                    // Create customer ledger if not exists
                    var customerGroup = await db.AccountGroups
                        .FirstOrDefaultAsync(ag => ag.GroupName == "Sundry Debtors" || ag.GroupName == "Customer");

                    if (customerGroup == null)
                        return BadRequest("Customer account group not found. Please set up account groups first.");

                    // Generate LedgerCode
                    var storeIdForCode = tenantService.GetCurrentStoreId();
                    var allCodes = await db.Ledgers
                        .Where(l => l.StoreId == storeIdForCode && l.LedgerCode != null && l.LedgerCode.StartsWith("LEDG"))
                        .Select(l => l.LedgerCode)
                        .ToListAsync();
                    int maxNumber = 0;
                    foreach (var code in allCodes)
                    {
                        if (code != null && code.Length > 4 && int.TryParse(code.Substring(4), out int num) && num > maxNumber)
                            maxNumber = num;
                    }
                    var customerLedgerCode = $"LEDG{maxNumber + 1:D4}";

                    var ledger = new Ledger
                    {
                        LedgerCode = customerLedgerCode,
                        StoreId = tenantService.GetCurrentStoreId(),
                        BranchId = tenantService.GetCurrentBranchId(),
                        Title = customer.Name,
                        AccountGroupId = customerGroup.Id
                    };

                    db.Ledgers.Add(ledger);
                    await db.SaveChangesAsync();

                    customer.LedgerId = ledger.Id;
                }

                // Store opening balance on customer record
                customer.OpeningBalance = dto.Amount;
                await db.SaveChangesAsync();

                // Create opening balance journal entry
                var voucherNo = $"OB-{id:D6}";
                var storeId = tenantService.GetCurrentStoreId();
                
                // Check if opening balance entry already exists
                var existingEntry = await db.JournalEntries
                    .Where(j => j.StoreId == storeId && j.VoucherNo == voucherNo && j.ReferenceType == "OpeningBalance")
                    .FirstOrDefaultAsync();

                if (existingEntry != null)
                {
                    // Update existing entry
                    var existingDetail = await db.JournalEntryDetails
                        .FirstOrDefaultAsync(d => d.JournalEntryId == existingEntry.Id && d.LedgerId == customer.LedgerId);
                    
                    if (existingDetail != null)
                    {
                        existingDetail.DebitAmount = dto.Amount;
                    }
                }
                else
                {
                    // Get Opening Balance Equity ledger
                    var equityLedger = await db.Ledgers
                        .FilterByTenant(tenantService)
                        .FirstOrDefaultAsync(l => l.Title == "Opening Balance Equity");

                    if (equityLedger == null)
                    {
                        var equityGroup = await db.AccountGroups.FirstOrDefaultAsync(ag => ag.GroupName == "Capital" || ag.GroupName == "Equity");
                        // Generate LedgerCode
                        var lastLedger = await db.Ledgers
                            .Where(l => l.StoreId == storeId && l.LedgerCode != null && l.LedgerCode.StartsWith("LEDG"))
                            .OrderByDescending(l => l.LedgerCode)
                            .FirstOrDefaultAsync();
                        int nextNumber = 1;
                        if (lastLedger?.LedgerCode != null && lastLedger.LedgerCode.Length > 4)
                        {
                            if (int.TryParse(lastLedger.LedgerCode.Substring(4), out int lastNumber))
                                nextNumber = lastNumber + 1;
                        }
                        var ledgerCode = $"LEDG{nextNumber:D4}";
                        
                        equityLedger = new Ledger
                        {
                            LedgerCode = ledgerCode,
                            StoreId = tenantService.GetCurrentStoreId(),
                            BranchId = tenantService.GetCurrentBranchId(),
                            Title = "Opening Balance Equity",
                            AccountGroupId = equityGroup?.Id ?? 1
                        };
                        db.Ledgers.Add(equityLedger);
                        await db.SaveChangesAsync();
                    }

                    // Create journal entry: Debit Customer, Credit Opening Balance Equity
                    var journalEntry = new JournalEntry
                    {
                        StoreId = tenantService.GetCurrentStoreId(),
                        BranchId = tenantService.GetCurrentBranchId(),
                        VoucherNo = voucherNo,
                        VoucherDate = dto.AsOfDate ?? DateTimeHelper.Now(tenantService.GetCountryCode()),
                        Description = $"Opening balance for customer: {customer.Name}",
                        ReferenceType = "OpeningBalance",
                        CreatedDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                        Details = new List<JournalEntryDetail>
                        {
                            new JournalEntryDetail
                            {
                                LedgerId = customer.LedgerId.Value,
                                DebitAmount = dto.Amount,
                                CreditAmount = 0,
                                Narration = "Opening balance"
                            },
                            new JournalEntryDetail
                            {
                                LedgerId = equityLedger.Id,
                                DebitAmount = 0,
                                CreditAmount = dto.Amount,
                                Narration = "Opening balance"
                            }
                        },
                        CreatedByUserId = tenantService.GetCurrentUserId()
                    };

                    db.JournalEntries.Add(journalEntry);
                }

                await db.SaveChangesAsync();
                await transaction.CommitAsync();

                return Ok(new { message = $"Opening balance of {dto.Amount:F2} set for customer {customer.Name}" });
            }
            catch (Exception ex)
            {
                logger.LogError(ex, "Error setting opening balance for customer ID: {Id}", id);
                await transaction.RollbackAsync();
                return StatusCode(500, new { message = ex.Message });
            }
        }

        // PUT: api/Customer/{id}/CreditLimit
        [HttpPut("{id}/CreditLimit")]
        public async Task<ActionResult> SetCreditLimit(int id, [FromBody] SetCreditLimitDto dto)
        {
            var customer = await db.Customers
                .FilterByTenant(tenantService)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (customer == null)
                return NotFound($"Customer with ID {id} not found");

            customer.CreditLimit = dto.CreditLimit;
            await db.SaveChangesAsync();

            return Ok(new { message = $"Credit limit of {dto.CreditLimit:F2} set for customer {customer.Name}" });
        }
    }

    public class SetOpeningBalanceDto
    {
        public decimal Amount { get; set; }
        public DateTime? AsOfDate { get; set; }
    }

    public class SetCreditLimitDto
    {
        public decimal CreditLimit { get; set; }
    }
}