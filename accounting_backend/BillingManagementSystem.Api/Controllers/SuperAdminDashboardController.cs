using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "SuperAdmin")]
    public class SuperAdminDashboardController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public SuperAdminDashboardController(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        [HttpGet("stats")]
        public async Task<IActionResult> GetStats()
        {
            var totalDistributors = await _context.Distributors.CountAsync();
            var totalDealers = await _context.Dealers.CountAsync();

            // Count all customers: dealer-assigned + referred-only (not in assignments) + direct self-registered
            var assignedUserIds = await _context.DealerUserAssignments
                .Select(dua => dua.UserId)
                .ToListAsync();
            var assignedUserIdSet = assignedUserIds.ToHashSet();

            var assignedCount = assignedUserIdSet.Count; // distinct users, not rows

            var referredOrDirectCount = await _context.Users
                .Where(u => _context.Stores.Any(s => s.AdminId == u.Id))
                .Where(u => !assignedUserIdSet.Contains(u.Id))
                .CountAsync();

            var totalCustomers = assignedCount + referredOrDirectCount;

            // All customer user IDs (assigned + direct/referred)
            var allCustomerUserIds = assignedUserIdSet
                .Union(
                    await _context.Users
                        .Where(u => _context.Stores.Any(s => s.AdminId == u.Id))
                        .Where(u => !assignedUserIdSet.Contains(u.Id))
                        .Select(u => u.Id)
                        .ToListAsync()
                )
                .ToHashSet();

            var allCustomerUserIdList = allCustomerUserIds.ToList();

            // Get latest subscription status from Subscriptions table per user
            var subStatusMap = await _context.Subscriptions
                .Where(s => allCustomerUserIdList.Contains(s.UserId))
                .GroupBy(s => s.UserId)
                .ToDictionaryAsync(
                    g => g.Key,
                    g => g.OrderByDescending(s => s.CreatedAt).Select(s => s.Status).FirstOrDefault() ?? "");

            // Get best DealerUserAssignment status per user (fallback)
            var duaStatusMap = await _context.DealerUserAssignments
                .Where(dua => allCustomerUserIdList.Contains(dua.UserId))
                .GroupBy(dua => dua.UserId)
                .ToDictionaryAsync(
                    g => g.Key,
                    g => g.Select(a => a.SubscriptionStatus ?? "trial").FirstOrDefault() ?? "trial");

            // Normalize: Subscriptions table wins if it has "active" or "expired"
            // Otherwise use DealerUserAssignment status
            // Anything not "active" or "expired" → "trial"
            // This guarantees Active + Trial + Expired == totalCustomers
            static string EffectiveStatus(string subStatus, string duaStatus)
            {
                var sub = subStatus.ToLower();
                if (sub == "active" || sub == "expired") return sub;
                var dua = duaStatus.ToLower();
                if (dua == "active" || dua == "expired") return dua;
                return "trial";
            }

            var customerStatuses = allCustomerUserIdList.Select(uid =>
            {
                var subStatus = subStatusMap.TryGetValue(uid, out var s) ? s : "";
                var duaStatus = duaStatusMap.TryGetValue(uid, out var d) ? d : "trial";
                return EffectiveStatus(subStatus, duaStatus);
            }).ToList();

            var activeSubscriptions  = customerStatuses.Count(s => s == "active");
            var trialSubscriptions   = customerStatuses.Count(s => s == "trial");
            var expiredSubscriptions = customerStatuses.Count(s => s == "expired");

            // Distributors created per month (last 6 months)
            var sixMonthsAgo = DateTime.UtcNow.AddMonths(-6);
            var distributorGrowth = await _context.Distributors
                .Where(d => d.CreatedDate >= sixMonthsAgo)
                .GroupBy(d => new { d.CreatedDate.Year, d.CreatedDate.Month })
                .Select(g => new
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    Count = g.Count()
                })
                .OrderBy(g => g.Year).ThenBy(g => g.Month)
                .ToListAsync();

            // Dealers created per month (last 6 months)
            var dealerGrowth = await _context.Dealers
                .Where(d => d.CreatedAt >= sixMonthsAgo)
                .GroupBy(d => new { d.CreatedAt.Year, d.CreatedAt.Month })
                .Select(g => new
                {
                    Year = g.Key.Year,
                    Month = g.Key.Month,
                    Count = g.Count()
                })
                .OrderBy(g => g.Year).ThenBy(g => g.Month)
                .ToListAsync();

            // Top distributors by dealer count
            var topDistributors = await _context.Distributors
                .Select(d => new
                {
                    d.Id,
                    d.CompanyName,
                    DealerCount = _context.Dealers.Count(dl => dl.DistributorId == d.Id),
                    CustomerCount = _context.DealerUserAssignments
                        .Count(dua => _context.Dealers
                            .Any(dl => dl.Id == dua.DealerId && dl.DistributorId == d.Id))
                })
                .OrderByDescending(d => d.DealerCount)
                .Take(5)
                .ToListAsync();

            return Ok(new
            {
                totalDistributors,
                totalDealers,
                totalCustomers,
                activeSubscriptions,
                trialSubscriptions,
                expiredSubscriptions,
                distributorGrowth = distributorGrowth.Select(g => new
                {
                    label = $"{g.Year}-{g.Month:D2}",
                    count = g.Count
                }),
                dealerGrowth = dealerGrowth.Select(g => new
                {
                    label = $"{g.Year}-{g.Month:D2}",
                    count = g.Count
                }),
                topDistributors
            });
        }

        [HttpGet("analytics")]
        public async Task<IActionResult> GetAnalytics([FromQuery] int days = 30, [FromQuery] string? dateFrom = null, [FromQuery] string? dateTo = null)
        {
            var todayStart = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var todayEnd = todayStart.AddDays(1).AddTicks(-1);

            DateTime rangeStart;
            DateTime rangeEnd;

            if (!string.IsNullOrWhiteSpace(dateFrom) && DateTime.TryParse(dateFrom, out var parsedFrom)
                && !string.IsNullOrWhiteSpace(dateTo) && DateTime.TryParse(dateTo, out var parsedTo))
            {
                rangeStart = parsedFrom.Date;
                rangeEnd = parsedTo.Date.AddDays(1).AddTicks(-1);
            }
            else
            {
                rangeStart = todayStart.AddDays(-(days - 1));
                rangeEnd = todayEnd;
            }

            // Today's tiles
            var todayInvoices = await _context.SalesHeaders
                .Where(s => s.Status != InvoiceStatus.Cancelled)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= todayStart
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= todayEnd)
                .CountAsync();

            var todayActiveCustomers = await _context.SalesHeaders
                .Where(s => s.Status != InvoiceStatus.Cancelled)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= todayStart
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= todayEnd
                         && s.CreatedByUserId != null)
                .Select(s => s.CreatedByUserId)
                .Distinct()
                .CountAsync();

            // Historical data
            var historicalRaw = await _context.SalesHeaders
                .Where(s => s.Status != InvoiceStatus.Cancelled)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= rangeStart
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= rangeEnd
                         && s.CreatedByUserId != null)
                .Select(s => new
                {
                    Date = (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt).Date,
                    ActiveId = s.CreatedByUserId
                })
                .ToListAsync();

            var historicalData = historicalRaw
                .GroupBy(s => s.Date)
                .Select(g => new
                {
                    date = g.Key.ToString("yyyy-MM-dd"),
                    activeCustomers = g.Where(x => x.ActiveId != null).Select(x => x.ActiveId).Distinct().Count(),
                    totalInvoices = g.Count()
                })
                .OrderBy(g => g.date)
                .ToList();

            // Activation data within the date range
            var activationRaw = await _context.Subscriptions
                .Where(s => s.ActivatedAt >= rangeStart && s.ActivatedAt <= rangeEnd && s.Status == "active")
                .Include(s => s.Plan)
                .Include(s => s.User)
                .Include(s => s.Branch)
                .OrderByDescending(s => s.ActivatedAt)
                .ToListAsync();

            // Resolve activation type: check DealerUserAssignments for key-based activations
            var activatedUserIds = activationRaw.Select(s => s.UserId).Distinct().ToList();
            var assignmentsWithKeys = await _context.DealerUserAssignments
                .Where(a => activatedUserIds.Contains(a.UserId) && a.ActivationKeyCode != null)
                .Select(a => new { a.UserId, a.ActivationKeyCode })
                .ToListAsync();
            var keyActivatedUserIds = new HashSet<string>(assignmentsWithKeys.Select(a => a.UserId));

            var activations = activationRaw.Select(s => new
            {
                activatedAt = s.ActivatedAt,
                customerName = s.User != null ? (s.User.FullName ?? s.User.Email) : s.UserId,
                branchName = s.Branch != null ? s.Branch.BranchName : null,
                planName = s.Plan != null ? s.Plan.PlanName : null,
                planType = s.Plan != null ? s.Plan.PlanType : null,
                endDate = (DateTime?)s.EndDate,
                activationType = !string.IsNullOrEmpty(s.RazorpayOrderId) ? "Online Payment"
                               : keyActivatedUserIds.Contains(s.UserId) ? "Key Activation"
                               : "SuperAdmin Activation"
            }).ToList();

            return Ok(new
            {
                today = new
                {
                    activeCustomers = todayActiveCustomers,
                    totalInvoices = todayInvoices,
                    date = todayStart.ToString("yyyy-MM-dd")
                },
                history = historicalData,
                activations
            });
        }

        [HttpGet("active-customers")]
        public async Task<IActionResult> GetActiveCustomersForDate([FromQuery] string date)
        {
            if (!DateTime.TryParse(date, out var parsedDate))
                return BadRequest(new { message = "Invalid date format. Use yyyy-MM-dd." });

            var dayStart = parsedDate.Date;
            var dayEnd = dayStart.AddDays(1).AddTicks(-1);

            // Get all sales on that date with the user who made them
            var sales = await _context.SalesHeaders
                .Where(s => s.Status != InvoiceStatus.Cancelled)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= dayStart
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= dayEnd
                         && s.CreatedByUserId != null)
                .Select(s => new
                {
                    userId = s.CreatedByUserId,
                    invoiceNumber = s.InvoiceNumber ?? s.BillNo
                })
                .ToListAsync();

            var userIds = sales
                .Select(s => s.userId!)
                .Distinct()
                .ToList();

            if (userIds.Count == 0)
                return Ok(new { date, customers = new List<object>() });

            // Load user details
            var users = await _context.Users
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new
                {
                    u.Id,
                    fullName = u.FullName ?? u.UserName,
                    u.PhoneNumber
                })
                .ToListAsync();

            // Load store names
            var storeMap = await _context.Stores
                .Where(s => userIds.Contains(s.AdminId))
                .ToDictionaryAsync(s => s.AdminId, s => s.StoreName);

            // Load dealer assignments
            var assignments = await _context.DealerUserAssignments
                .Where(a => userIds.Contains(a.UserId))
                .Select(a => new { a.UserId, a.DealerId })
                .ToListAsync();

            var dealerIds = assignments.Select(a => a.DealerId).Distinct().ToList();
            var dealers = await _context.Dealers
                .Where(d => dealerIds.Contains(d.Id))
                .Select(d => new { d.Id, d.DealerCompanyName, d.DistributorId })
                .ToListAsync();

            var distributorIds = dealers
                .Where(d => d.DistributorId.HasValue)
                .Select(d => d.DistributorId!.Value)
                .Distinct().ToList();
            var distributors = await _context.Distributors
                .Where(d => distributorIds.Contains(d.Id))
                .Select(d => new { d.Id, d.CompanyName })
                .ToDictionaryAsync(d => d.Id, d => d.CompanyName);

            var dealerMap = dealers.ToDictionary(d => d.Id);
            var assignmentMap = assignments
                .GroupBy(a => a.UserId)
                .ToDictionary(g => g.Key, g => g.First().DealerId);

            var invoiceCountMap = sales
                .Where(s => s.userId != null)
                .GroupBy(s => s.userId!)
                .ToDictionary(g => g.Key, g => g.Count());

            var customers = users.Select(u =>
            {
                var dealerId = assignmentMap.TryGetValue(u.Id, out var did) ? did : (int?)null;
                var dealer = dealerId.HasValue && dealerMap.TryGetValue(dealerId.Value, out var d) ? d : null;
                var distributorName = dealer?.DistributorId.HasValue == true
                    && distributors.TryGetValue(dealer.DistributorId!.Value, out var dist)
                    ? dist : null;
                return new
                {
                    fullName = u.fullName,
                    phoneNumber = u.PhoneNumber,
                    storeName = storeMap.TryGetValue(u.Id, out var s) ? s : null,
                    dealerName = dealer?.DealerCompanyName,
                    distributorName,
                    invoiceCount = invoiceCountMap.TryGetValue(u.Id, out var c) ? c : 0
                };
            }).ToList();

            return Ok(new { date, customers });
        }

        /// <summary>
        /// Get issued key summary per distributor → dealer (overview table)
        /// </summary>
        [HttpGet("issued-keys")]
        public async Task<IActionResult> GetIssuedKeys()
        {
            var transactions = await _context.KeyTransactions
                .AsNoTracking()
                .Include(t => t.DealerKeys)
                .OrderByDescending(t => t.TransactionDate)
                .ToListAsync();

            var dealerIds = transactions.Select(t => t.DealerId).Distinct().ToList();
            var distributorIds = transactions.Select(t => t.DistributorId).Distinct().ToList();

            var dealers = await _context.Dealers
                .Where(d => dealerIds.Contains(d.Id))
                .Select(d => new { d.Id, d.DealerCompanyName })
                .ToDictionaryAsync(d => d.Id, d => d.DealerCompanyName);

            var distributors = await _context.Distributors
                .Where(d => distributorIds.Contains(d.Id))
                .Select(d => new { d.Id, d.CompanyName })
                .ToDictionaryAsync(d => d.Id, d => d.CompanyName);

            var result = transactions.Select(t => new
            {
                transactionId = t.Id,
                transactionDisplayId = t.TransactionId,
                distributorId = t.DistributorId,
                distributorName = distributors.TryGetValue(t.DistributorId, out var dName) ? dName : "Unknown",
                dealerId = t.DealerId,
                dealerName = dealers.TryGetValue(t.DealerId, out var dlName) ? dlName : "Unknown",
                keysIssued = t.KeysPurchased,
                keysUsed = t.DealerKeys?.Count(k => k.IsUsed) ?? 0,
                keysAvailable = t.DealerKeys?.Count(k => !k.IsUsed) ?? 0,
                keyType = t.KeyType,
                amountPaid = t.AmountPaid,
                transactionDate = t.TransactionDate
            }).ToList();

            return Ok(result);
        }

        /// <summary>
        /// Get individual key codes for a specific transaction (drill-down)
        /// </summary>
        [HttpGet("issued-keys/{transactionId}/keys")]
        public async Task<IActionResult> GetKeysByTransaction(int transactionId)
        {
            var keys = await _context.DealerKeys
                .AsNoTracking()
                .Where(k => k.KeyTransactionId == transactionId)
                .OrderBy(k => k.KeyCode)
                .Select(k => new
                {
                    keyCode = k.KeyCode,
                    isUsed = k.IsUsed,
                    keyType = k.KeyType,
                    createdAt = k.CreatedAt,
                    usedAt = k.UsedAt,
                    planName = k.Plan != null ? k.Plan.PlanName : null,
                    usedBy = k.KeyUsage != null
                        ? _context.DealerUserAssignments
                            .Where(dua => dua.Id == k.KeyUsage.DealerUserAssignmentId)
                            .Join(_context.Users, dua => dua.UserId, u => u.Id, (dua, u) => u.FullName ?? u.Email)
                            .FirstOrDefault()
                        : null
                })
                .ToListAsync();

            return Ok(keys);
        }
    }
}
