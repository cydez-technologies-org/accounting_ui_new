using BillingManagementSystem.Application.Dtos.KeyManagement;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class KeyManagementController : ControllerBase
    {
        private readonly IKeyManagementService _service;
        private readonly ApplicationDbContext _db;

        public KeyManagementController(IKeyManagementService service, ApplicationDbContext db)
        {
            _service = service;
            _db = db;
        }

        [HttpGet]
        public async Task<ActionResult<IEnumerable<KeyTransactionDto>>> GetAll()
        {
            try
            {
                var transactions = await _service.GetAllAsync();
                return Ok(transactions);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving key transactions", error = ex.Message });
            }
        }

        [HttpGet("{id}")]
        public async Task<ActionResult<KeyTransactionDto>> GetById(int id)
        {
            try
            {
                var transaction = await _service.GetByIdAsync(id);
                if (transaction == null)
                    return NotFound(new { message = $"Key transaction with ID {id} not found" });

                return Ok(transaction);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving key transaction", error = ex.Message });
            }
        }

        [HttpGet("dealer/{dealerId}")]
        public async Task<ActionResult<IEnumerable<KeyTransactionDto>>> GetByDealerId(int dealerId)
        {
            try
            {
                var transactions = await _service.GetByDealerIdAsync(dealerId);
                return Ok(transactions);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving key transactions for dealer", error = ex.Message });
            }
        }

        [HttpGet("distributor/{distributorId}")]
        public async Task<ActionResult<IEnumerable<KeyTransactionDto>>> GetByDistributorId(int distributorId)
        {
            try
            {
                var transactions = await _service.GetByDistributorIdAsync(distributorId);
                return Ok(transactions);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving key transactions for distributor", error = ex.Message });
            }
        }

        [HttpGet("dealer/{dealerId}/summary")]
        public async Task<ActionResult<DealerKeySummaryDto>> GetDealerKeySummary(int dealerId)
        {
            try
            {
                var summary = await _service.GetDealerKeySummaryAsync(dealerId);
                return Ok(summary);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving dealer key summary", error = ex.Message });
            }
        }

        [HttpGet("dealer/{dealerId}/balance")]
        public async Task<ActionResult<DealerKeySummaryDto>> GetDealerKeyBalance(int dealerId)
        {
            try
            {
                var balance = await _service.GetDealerKeyBalanceAsync(dealerId);
                return Ok(balance);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving dealer key balance", error = ex.Message });
            }
        }

        [HttpGet("dealer/{dealerId}/ledger")]
        public async Task<ActionResult<IEnumerable<KeyLedgerEntryDto>>> GetDealerLedger(int dealerId)
        {
            try
            {
                var ledger = await _service.GetDealerLedgerAsync(dealerId);
                return Ok(ledger);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving dealer key ledger", error = ex.Message });
            }
        }

        [HttpGet("dealer/{dealerId}/available-keys")]
        public async Task<ActionResult<IEnumerable<object>>> GetAvailableKeysByDealer(int dealerId)
        {
            try
            {
                var keys = await _service.GetAvailableKeysByDealerAsync(dealerId);
                return Ok(keys);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving available keys", error = ex.Message });
            }
        }

        [HttpGet("distributor/{distributorId}/ledger")]
        public async Task<ActionResult<IEnumerable<DistributorKeyLedgerEntryDto>>> GetDistributorLedger(int distributorId)
        {
            try
            {
                var ledger = await _service.GetDistributorLedgerAsync(distributorId);
                return Ok(ledger);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving distributor key ledger", error = ex.Message });
            }
        }

        [HttpPost("buy")]
        public async Task<ActionResult<KeyTransactionDto>> BuyKeys([FromBody] CreateKeyTransactionDto dto)
        {
            try
            {
                var result = await _service.BuyKeysAsync(dto);
                return CreatedAtAction(nameof(GetById), new { id = result.Id }, result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error processing key purchase", error = ex.Message });
            }
        }

        [HttpPut("{id}")]
        public async Task<ActionResult<KeyTransactionDto>> Update(int id, [FromBody] UpdateKeyTransactionDto dto)
        {
            try
            {
                var updated = await _service.UpdateAsync(id, dto);
                return Ok(updated);
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error updating key transaction", error = ex.Message });
            }
        }

        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            try
            {
                await _service.DeleteAsync(id);
                return Ok(new { success = true, message = "Key transaction deleted successfully" });
            }
            catch (KeyNotFoundException ex)
            {
                return NotFound(new { message = ex.Message });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error deleting key transaction", error = ex.Message });
            }
        }

        /// <summary>
        /// Get consumption tracking overview for a distributor.
        /// Shows customers who activated/used keys, split by key type.
        /// Only billable after actual activation with a Commercial key.
        /// </summary>
        [HttpGet("distributor/{distributorId}/consumption")]
        public async Task<ActionResult> GetConsumptionTracking(int distributorId)
        {
            try
            {
                // Get all dealers under this distributor
                var dealers = await _db.Dealers
                    .AsNoTracking()
                    .Where(d => d.DistributorId == distributorId)
                    .Select(d => new { d.Id, d.DealerCompanyName })
                    .ToListAsync();

                var dealerIds = dealers.Select(d => d.Id).ToList();

                // Get all key transactions (issued)
                var transactions = await _db.KeyTransactions
                    .AsNoTracking()
                    .Where(t => t.DistributorId == distributorId)
                    .ToListAsync();

                // Get all dealer keys
                var dealerKeys = await _db.DealerKeys
                    .AsNoTracking()
                    .Where(k => dealerIds.Contains(k.DealerId))
                    .ToListAsync();

                // Get all assignments for these dealers (customers who have activated keys)
                var assignments = await _db.DealerUserAssignments
                    .AsNoTracking()
                    .Include(dua => dua.User)
                    .Where(dua => dealerIds.Contains(dua.DealerId) && dua.ActivationKeyCode != null)
                    .ToListAsync();

                // Map ActivationKeyCode → DealerKey for key type lookup
                var activationKeyCodes = assignments
                    .Where(a => a.ActivationKeyCode != null)
                    .Select(a => a.ActivationKeyCode!)
                    .Distinct()
                    .ToList();
                var activatedKeyMap = await _db.DealerKeys
                    .AsNoTracking()
                    .Where(k => activationKeyCodes.Contains(k.KeyCode))
                    .ToDictionaryAsync(k => k.KeyCode, k => k);

                // Summary KPIs
                int totalKeysIssued = transactions.Sum(t => t.KeysPurchased);
                int commercialIssued = transactions.Where(t => (t.KeyType ?? "Commercial") == "Commercial").Sum(t => t.KeysPurchased);
                int promotionalIssued = transactions.Where(t => t.KeyType == "Promotional").Sum(t => t.KeysPurchased);

                int totalConsumed = assignments.Count;
                int commercialConsumed = assignments.Count(a =>
                    a.ActivationKeyCode != null &&
                    activatedKeyMap.TryGetValue(a.ActivationKeyCode, out var dk) &&
                    (dk.KeyType ?? "Commercial") == "Commercial");
                int promotionalConsumed = assignments.Count(a =>
                    a.ActivationKeyCode != null &&
                    activatedKeyMap.TryGetValue(a.ActivationKeyCode, out var dk) &&
                    dk.KeyType == "Promotional");

                int totalAvailable = dealerKeys.Count(k => !k.IsUsed);
                decimal totalBillableAmount = assignments
                    .Where(a =>
                        a.SubscriptionStatus == "Active" &&
                        a.ActivationKeyCode != null &&
                        activatedKeyMap.TryGetValue(a.ActivationKeyCode, out var dk) &&
                        (dk.KeyType ?? "Commercial") == "Commercial")
                    .Sum(a => a.TotalCost);

                // Per-dealer breakdown
                var dealerBreakdown = dealers.Select(d =>
                {
                    var dKeys = dealerKeys.Where(k => k.DealerId == d.Id).ToList();
                    var dAssignments = assignments.Where(a => a.DealerId == d.Id).ToList();

                    return new
                    {
                        dealerId = d.Id,
                        dealerName = d.DealerCompanyName,
                        totalIssued = dKeys.Count,
                        commercialIssued = dKeys.Count(k => (k.KeyType ?? "Commercial") == "Commercial"),
                        promotionalIssued = dKeys.Count(k => k.KeyType == "Promotional"),
                        totalConsumed = dAssignments.Count,
                        commercialConsumed = dAssignments.Count(a =>
                            a.ActivationKeyCode != null &&
                            activatedKeyMap.TryGetValue(a.ActivationKeyCode, out var dk) &&
                            (dk.KeyType ?? "Commercial") == "Commercial"),
                        promotionalConsumed = dAssignments.Count(a =>
                            a.ActivationKeyCode != null &&
                            activatedKeyMap.TryGetValue(a.ActivationKeyCode, out var dk) &&
                            dk.KeyType == "Promotional"),
                        available = dKeys.Count(k => !k.IsUsed),
                        billableAmount = dAssignments
                            .Where(a =>
                                a.SubscriptionStatus == "Active" &&
                                a.ActivationKeyCode != null &&
                                activatedKeyMap.TryGetValue(a.ActivationKeyCode, out var dk) &&
                                (dk.KeyType ?? "Commercial") == "Commercial")
                            .Sum(a => a.TotalCost)
                    };
                }).ToList();

                // Per-customer consumption detail — only customers who activated a key
                var customerConsumption = assignments.Select(a =>
                {
                    var keyType = "Commercial";
                    if (a.ActivationKeyCode != null && activatedKeyMap.TryGetValue(a.ActivationKeyCode, out var dk))
                        keyType = dk.KeyType ?? "Commercial";

                    var isActivated = a.SubscriptionStatus == "Active";
                    var isBillable = isActivated && keyType == "Commercial";

                    return new
                    {
                        assignmentId = a.Id,
                        dealerId = a.DealerId,
                        dealerName = dealers.FirstOrDefault(d => d.Id == a.DealerId)?.DealerCompanyName ?? "",
                        customerName = a.User?.FullName ?? a.User?.Email ?? "Customer",
                        keyCode = a.ActivationKeyCode ?? "",
                        keyType,
                        status = a.SubscriptionStatus,
                        totalCost = a.TotalCost,
                        isBillable,
                        activatedAt = a.ActivatedAt,
                        subscriptionEndDate = a.SubscriptionEndDate
                    };
                })
                .OrderByDescending(c => c.activatedAt)
                .ToList();

                return Ok(new
                {
                    summary = new
                    {
                        totalKeysIssued,
                        commercialIssued,
                        promotionalIssued,
                        totalConsumed,
                        commercialConsumed,
                        promotionalConsumed,
                        totalAvailable,
                        totalBillableAmount
                    },
                    dealerBreakdown,
                    customerConsumption
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { message = "Error retrieving consumption data", error = ex.Message });
            }
        }
    }
}
