using BillingManagementSystem.Application.Dtos.DealerDashboard;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class DealerDashboardService : IDealerDashboardService
    {
        private readonly ApplicationDbContext _db;

        public DealerDashboardService(ApplicationDbContext db)
        {
            _db = db;
        }

        public async Task<DealerDashboardTilesDto> GetTilesAsync(int dealerId)
        {
            var now = DateTimeHelper.IndianNow;
            var firstOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var firstOfLastMonth = firstOfMonth.AddMonths(-1);

            // All assignments for this dealer
            var assignments = await _db.DealerUserAssignments
                .AsNoTracking()
                .Where(a => a.DealerId == dealerId)
                .Select(a => new
                {
                    a.UserId,
                    a.SubscriptionStatus,
                    a.TrialEndDate,
                    a.SubscriptionEndDate,
                    a.CreatedAt
                })
                .ToListAsync();

            int totalCustomers = assignments.Count;
            int activeCustomers = assignments.Count(a => a.SubscriptionStatus == "Active");
            int trialCustomers = assignments.Count(a => a.SubscriptionStatus == "Trial");
            int newThisMonth = assignments.Count(a => a.CreatedAt >= firstOfMonth);

            // Expiring soon: active subscriptions ending within 7 days, or trials ending within 3 days
            int expiringSoon = assignments.Count(a =>
                (a.SubscriptionStatus == "Active" && a.SubscriptionEndDate.HasValue &&
                 a.SubscriptionEndDate.Value <= now.AddDays(7) && a.SubscriptionEndDate.Value > now) ||
                (a.SubscriptionStatus == "Trial" &&
                 a.TrialEndDate <= now.AddDays(3) && a.TrialEndDate > now));

            // Collect all userIds to find their stores for sales
            var userIds = assignments.Select(a => a.UserId).Distinct().ToList();

            // Get storeIds belonging to these users (Administrator creates the store)
            var storeIds = await _db.StoreUsers
                .AsNoTracking()
                .Where(su => userIds.Contains(su.UserId))
                .Select(su => su.StoreId)
                .Distinct()
                .ToListAsync();

            // Sales MTD: sum of SalesHeaders.Total this month for those stores
            decimal salesMtd = 0;
            decimal salesLastMonth = 0;

            if (storeIds.Any())
            {
                salesMtd = await _db.SalesHeaders
                    .AsNoTracking()
                    .Where(s => storeIds.Contains(s.StoreId ?? 0)
                             && s.InvoiceDate >= firstOfMonth
                             && s.Status == Domain.Enums.InvoiceStatus.Active)
                    .SumAsync(s => s.Total ?? 0);

                salesLastMonth = await _db.SalesHeaders
                    .AsNoTracking()
                    .Where(s => storeIds.Contains(s.StoreId ?? 0)
                             && s.InvoiceDate >= firstOfLastMonth
                             && s.InvoiceDate < firstOfMonth
                             && s.Status == Domain.Enums.InvoiceStatus.Active)
                    .SumAsync(s => s.Total ?? 0);
            }

            decimal changePercent = salesLastMonth > 0
                ? Math.Round((salesMtd - salesLastMonth) / salesLastMonth * 100, 1)
                : 0;

            return new DealerDashboardTilesDto
            {
                TotalCustomers = totalCustomers,
                ActiveCustomers = activeCustomers,
                TrialCustomers = trialCustomers,
                ExpiringSoon = expiringSoon,
                SalesMtd = salesMtd,
                NewThisMonth = newThisMonth,
                SalesMtdChangePercent = changePercent
            };
        }

        public async Task<DealerDashboardGraphDto> GetGraphDataAsync(int dealerId, string period = "daily", int days = 30)
        {
            var now = DateTimeHelper.IndianNow;
            var startDate = now.AddDays(-days).Date;

            // Get all userIds for this dealer
            var userIds = await _db.DealerUserAssignments
                .AsNoTracking()
                .Where(a => a.DealerId == dealerId)
                .Select(a => a.UserId)
                .Distinct()
                .ToListAsync();

            // Get storeIds
            var storeIds = await _db.StoreUsers
                .AsNoTracking()
                .Where(su => userIds.Contains(su.UserId))
                .Select(su => su.StoreId)
                .Distinct()
                .ToListAsync();

            // ── Sales Trend ──
            var salesTrend = new List<SalesTrendPoint>();

            if (storeIds.Any())
            {
                var salesData = await _db.SalesHeaders
                    .AsNoTracking()
                    .Where(s => storeIds.Contains(s.StoreId ?? 0)
                             && s.InvoiceDate >= startDate
                             && s.Status == Domain.Enums.InvoiceStatus.Active)
                    .Select(s => new { s.InvoiceDate, s.Total })
                    .ToListAsync();

                if (period.Equals("monthly", StringComparison.OrdinalIgnoreCase))
                {
                    salesTrend = salesData
                        .Where(s => s.InvoiceDate.HasValue)
                        .GroupBy(s => new { s.InvoiceDate!.Value.Year, s.InvoiceDate!.Value.Month })
                        .OrderBy(g => g.Key.Year).ThenBy(g => g.Key.Month)
                        .Select(g => new SalesTrendPoint
                        {
                            Date = $"{g.Key.Year}-{g.Key.Month:D2}",
                            Sales = g.Sum(x => x.Total ?? 0)
                        })
                        .ToList();
                }
                else
                {
                    salesTrend = salesData
                        .Where(s => s.InvoiceDate.HasValue)
                        .GroupBy(s => s.InvoiceDate!.Value.Date)
                        .OrderBy(g => g.Key)
                        .Select(g => new SalesTrendPoint
                        {
                            Date = g.Key.ToString("yyyy-MM-dd"),
                            Sales = g.Sum(x => x.Total ?? 0)
                        })
                        .ToList();

                    // Fill in missing days with 0 sales
                    var allDays = Enumerable.Range(0, days + 1)
                        .Select(d => startDate.AddDays(d).ToString("yyyy-MM-dd"))
                        .ToHashSet();

                    var existingDates = salesTrend.Select(p => p.Date).ToHashSet();
                    foreach (var day in allDays.Where(d => !existingDates.Contains(d)))
                    {
                        salesTrend.Add(new SalesTrendPoint { Date = day, Sales = 0 });
                    }
                    salesTrend = salesTrend.OrderBy(p => p.Date).ToList();
                }
            }

            // ── Subscription Status Breakdown ──
            var statuses = await _db.DealerUserAssignments
                .AsNoTracking()
                .Where(a => a.DealerId == dealerId)
                .Select(a => a.SubscriptionStatus)
                .ToListAsync();

            var breakdown = new SubscriptionStatusBreakdown
            {
                Active = statuses.Count(s => s == "Active"),
                Trial = statuses.Count(s => s == "Trial"),
                Expired = statuses.Count(s => s == "Expired"),
                Suspended = statuses.Count(s => s == "Suspended"),
                Pending = statuses.Count(s => s == "Pending")
            };

            return new DealerDashboardGraphDto
            {
                SalesTrend = salesTrend,
                SubscriptionStatus = breakdown
            };
        }

        public async Task<ExecutivePerformanceDto> GetExecutivePerformanceAsync(int dealerId)
        {
            var now = DateTimeHelper.IndianNow;
            var firstOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            // Get all executives for this dealer
            var executives = await _db.Executives
                .AsNoTracking()
                .Where(e => e.DealerId == dealerId && e.Status == "Active")
                .Select(e => new { e.Id, e.Name, e.City })
                .ToListAsync();

            if (!executives.Any())
            {
                return new ExecutivePerformanceDto();
            }

            var execIds = executives.Select(e => e.Id).ToList();

            // Get all assignments for these executives
            var assignments = await _db.DealerUserAssignments
                .AsNoTracking()
                .Where(a => a.DealerId == dealerId && a.ExecutiveId.HasValue && execIds.Contains(a.ExecutiveId.Value))
                .Select(a => new
                {
                    a.ExecutiveId,
                    a.UserId,
                    a.SubscriptionStatus,
                    a.ActivatedAt
                })
                .ToListAsync();

            // Get store IDs for sales calculation
            var allUserIds = assignments.Select(a => a.UserId).Distinct().ToList();
            var storeUserMap = await _db.StoreUsers
                .AsNoTracking()
                .Where(su => allUserIds.Contains(su.UserId))
                .Select(su => new { su.UserId, su.StoreId })
                .ToListAsync();

            // Get sales MTD per store
            var allStoreIds = storeUserMap.Select(su => su.StoreId).Distinct().ToList();
            var salesByStore = new Dictionary<int, decimal>();
            if (allStoreIds.Any())
            {
                salesByStore = await _db.SalesHeaders
                    .AsNoTracking()
                    .Where(s => allStoreIds.Contains(s.StoreId ?? 0)
                             && s.InvoiceDate >= firstOfMonth
                             && s.Status == Domain.Enums.InvoiceStatus.Active)
                    .GroupBy(s => s.StoreId ?? 0)
                    .Select(g => new { StoreId = g.Key, Total = g.Sum(s => s.Total ?? 0) })
                    .ToDictionaryAsync(x => x.StoreId, x => x.Total);
            }

            // Build user → storeIds lookup
            var userStoreIds = storeUserMap
                .GroupBy(su => su.UserId)
                .ToDictionary(g => g.Key, g => g.Select(su => su.StoreId).ToList());

            var rows = new List<ExecutivePerformanceRow>();

            foreach (var exec in executives)
            {
                var execAssignments = assignments.Where(a => a.ExecutiveId == exec.Id).ToList();
                int customers = execAssignments.Count;
                int active = execAssignments.Count(a => a.SubscriptionStatus == "Active");
                int conversions = execAssignments.Count(a =>
                    a.SubscriptionStatus == "Active" && a.ActivatedAt.HasValue);

                // Sum sales MTD for all stores of this executive's customers
                decimal salesMtd = 0;
                foreach (var assignment in execAssignments)
                {
                    if (userStoreIds.TryGetValue(assignment.UserId, out var sids))
                    {
                        foreach (var sid in sids)
                        {
                            if (salesByStore.TryGetValue(sid, out var s))
                                salesMtd += s;
                        }
                    }
                }

                // Build initials from name
                var parts = exec.Name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                string initials;
                if (parts.Length >= 2)
                    initials = $"{parts[0][0]}{parts[^1][0]}".ToUpper();
                else if (exec.Name.Length >= 2)
                    initials = exec.Name[..2].ToUpper();
                else
                    initials = exec.Name.ToUpper();

                rows.Add(new ExecutivePerformanceRow
                {
                    ExecutiveId = exec.Id,
                    Name = exec.Name,
                    Initials = initials,
                    City = exec.City,
                    Customers = customers,
                    Active = active,
                    SalesMtd = salesMtd,
                    Conversions = conversions
                });
            }

            // Top executive by sales MTD
            var top = rows.OrderByDescending(r => r.SalesMtd).FirstOrDefault();
            TopExecutiveDto? topExec = top != null && top.SalesMtd > 0
                ? new TopExecutiveDto { Name = top.Name, SalesMtd = top.SalesMtd }
                : null;

            return new ExecutivePerformanceDto
            {
                Executives = rows.OrderByDescending(r => r.SalesMtd).ToList(),
                TopExecutive = topExec
            };
        }

        public async Task<RecentActivityDto> GetRecentActivityAsync(int dealerId, int count = 10)
        {
            // Derive recent activity from DealerUserAssignments + related data
            var assignments = await _db.DealerUserAssignments
                .AsNoTracking()
                .Where(a => a.DealerId == dealerId)
                .Include(a => a.User)
                .Include(a => a.Executive)
                .OrderByDescending(a => a.CreatedAt)
                .Take(100) // take a reasonable pool
                .ToListAsync();

            var activities = new List<ActivityItem>();

            // Get store names for user IDs
            var userIds = assignments.Select(a => a.UserId).Distinct().ToList();
            var userStoreNames = await _db.StoreUsers
                .AsNoTracking()
                .Where(su => userIds.Contains(su.UserId))
                .Join(_db.Stores, su => su.StoreId, s => s.Id, (su, s) => new { su.UserId, s.StoreName })
                .GroupBy(x => x.UserId)
                .Select(g => new { UserId = g.Key, StoreName = g.First().StoreName })
                .ToDictionaryAsync(x => x.UserId, x => x.StoreName);

            foreach (var a in assignments)
            {
                var customerName = userStoreNames.TryGetValue(a.UserId, out var sn) ? sn
                    : a.User?.FullName ?? "Unknown";
                var execName = a.Executive?.Name;

                // New customer added
                activities.Add(new ActivityItem
                {
                    Type = "new_customer",
                    Message = $"New customer \"{customerName}\" added",
                    Timestamp = a.CreatedAt,
                    ExecutiveName = execName
                });

                // Subscription activated (trial → paid)
                if (a.ActivatedAt.HasValue)
                {
                    activities.Add(new ActivityItem
                    {
                        Type = "subscription_activated",
                        Message = $"Subscription renewed for \"{customerName}\"",
                        Timestamp = a.ActivatedAt.Value,
                        ExecutiveName = execName
                    });
                }

                // Subscription expired
                if (a.SubscriptionStatus == "Expired" && a.SubscriptionEndDate.HasValue)
                {
                    activities.Add(new ActivityItem
                    {
                        Type = "subscription_expired",
                        Message = $"Subscription expired for \"{customerName}\"",
                        Timestamp = a.SubscriptionEndDate.Value,
                        ExecutiveName = execName
                    });
                }

                // Trial started (if different from createdAt by design, still capture)
                if (a.SubscriptionStatus == "Trial" && a.TrialEndDate > DateTimeHelper.IndianNow)
                {
                    activities.Add(new ActivityItem
                    {
                        Type = "trial_started",
                        Message = $"Trial started for \"{customerName}\"",
                        Timestamp = a.TrialStartDate,
                        ExecutiveName = execName
                    });
                }
            }

            return new RecentActivityDto
            {
                Activities = activities
                    .OrderByDescending(a => a.Timestamp)
                    .DistinctBy(a => new { a.Type, a.Message })
                    .Take(count)
                    .ToList()
            };
        }
    }
}
