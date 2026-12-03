using BillingManagementSystem.Application.Dtos.DealerSalesReport;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class DealerSalesReportService : IDealerSalesReportService
    {
        private readonly ApplicationDbContext _db;

        private static readonly string[] ShortMonths =
            { "Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec" };

        public DealerSalesReportService(ApplicationDbContext db)
        {
            _db = db;
        }

        // ─── helpers ───────────────────────────────────────────────────
        /// <summary>
        /// Resolve all StoreIds that belong to a dealer (dealer → assigned users → stores).
        /// </summary>
        private async Task<List<int>> GetStoreIdsForDealer(int dealerId)
        {
            var userIds = await _db.DealerUserAssignments
                .AsNoTracking()
                .Where(a => a.DealerId == dealerId)
                .Select(a => a.UserId)
                .Distinct()
                .ToListAsync();

            if (!userIds.Any()) return new List<int>();

            return await _db.StoreUsers
                .AsNoTracking()
                .Where(su => userIds.Contains(su.UserId))
                .Select(su => su.StoreId)
                .Distinct()
                .ToListAsync();
        }

        /// <summary>
        /// Sum active-invoice totals for a set of stores within a date range.
        /// </summary>
        private async Task<decimal> SumSales(List<int> storeIds, DateTime from, DateTime to)
        {
            if (!storeIds.Any()) return 0;

            return await _db.SalesHeaders
                .AsNoTracking()
                .Where(s => storeIds.Contains(s.StoreId ?? 0)
                         && s.InvoiceDate >= from
                         && s.InvoiceDate < to
                         && s.Status == Domain.Enums.InvoiceStatus.Active)
                .SumAsync(s => s.Total ?? 0);
        }

        /// <summary>
        /// Returns the start of an Indian financial year (1 Apr).
        /// If the date is before April, the FY started last calendar year.
        /// </summary>
        private static DateTime FyStart(DateTime d) =>
            d.Month >= 4
                ? new DateTime(d.Year, 4, 1, 0, 0, 0, DateTimeKind.Utc)
                : new DateTime(d.Year - 1, 4, 1, 0, 0, 0, DateTimeKind.Utc);

        private static string FyLabel(DateTime d)
        {
            var start = FyStart(d);
            return $"FY {start.Year % 100}-{(start.Year + 1) % 100}";
        }

        // ─── KPI ───────────────────────────────────────────────────────
        public async Task<DealerSalesKpiDto> GetKpiAsync(int dealerId)
        {
            var now = DateTimeHelper.IndianNow;
            var todayStart = now.Date;
            var todayEnd = todayStart.AddDays(1);
            var yesterdayStart = todayStart.AddDays(-1);

            var firstOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var firstOfLastMonth = firstOfMonth.AddMonths(-1);
            var firstOfTwoMonthsAgo = firstOfMonth.AddMonths(-2);

            var dealer = await _db.Dealers.AsNoTracking().FirstOrDefaultAsync(d => d.Id == dealerId);
            var storeIds = await GetStoreIdsForDealer(dealerId);

            // Today & yesterday
            var todaySales = await SumSales(storeIds, todayStart, todayEnd);
            var yesterdaySales = await SumSales(storeIds, yesterdayStart, todayStart);
            var todayChange = yesterdaySales > 0
                ? Math.Round((todaySales - yesterdaySales) / yesterdaySales * 100, 1)
                : 0;

            // This month & last month
            var thisMonthSales = await SumSales(storeIds, firstOfMonth, todayEnd);
            var lastMonthSales = await SumSales(storeIds, firstOfLastMonth, firstOfMonth);
            var twoMonthsAgoSales = await SumSales(storeIds, firstOfTwoMonthsAgo, firstOfLastMonth);
            var thisMonthChange = lastMonthSales > 0
                ? Math.Round((thisMonthSales - lastMonthSales) / lastMonthSales * 100, 1)
                : 0;

            // Financial year
            var fyStart = FyStart(now);
            var prevFyStart = FyStart(fyStart.AddMonths(-1)); // previous FY start
            var prevFyEnd = fyStart;
            var fyEnd = todayEnd;

            var thisYearSales = await SumSales(storeIds, fyStart, fyEnd);

            // For previous FY comparison, calculate same elapsed period
            var elapsedMonths = ((now.Year - fyStart.Year) * 12 + now.Month - fyStart.Month);
            var prevFyComparableEnd = prevFyStart.AddMonths(elapsedMonths).AddDays(now.Day);
            if (prevFyComparableEnd > prevFyEnd) prevFyComparableEnd = prevFyEnd;
            var prevYearSales = await SumSales(storeIds, prevFyStart, prevFyComparableEnd);
            var yearChange = prevYearSales > 0
                ? Math.Round((thisYearSales - prevYearSales) / prevYearSales * 100, 1)
                : 0;

            // Avg daily sales (this month)
            int daysElapsed = Math.Max(now.Day, 1);
            var avgDaily = Math.Round(thisMonthSales / daysElapsed, 0);

            return new DealerSalesKpiDto
            {
                DealerCompanyName = dealer?.DealerCompanyName ?? string.Empty,
                TodaySales = todaySales,
                TodayChangePercent = todayChange,
                ThisMonthSales = thisMonthSales,
                ThisMonthLabel = ShortMonths[now.Month - 1],
                ThisMonthChangePercent = thisMonthChange,
                LastMonthSales = lastMonthSales,
                LastMonthLabel = ShortMonths[firstOfLastMonth.Month - 1],
                ThisYearSales = thisYearSales,
                ThisYearLabel = FyLabel(now),
                ThisYearChangePercent = yearChange,
                AvgDailySales = avgDaily
            };
        }

        // ─── Revenue chart + Month-on-Month ────────────────────────────
        public async Task<DealerSalesRevenueDto> GetRevenueAsync(int dealerId)
        {
            var now = DateTimeHelper.IndianNow;
            var fyStart = FyStart(now);

            var storeIds = await GetStoreIdsForDealer(dealerId);

            // Monthly revenue for the current FY (Apr → current month)
            var monthlySales = new List<MonthlyRevenuePoint>();

            if (storeIds.Any())
            {
                var rawSales = await _db.SalesHeaders
                    .AsNoTracking()
                    .Where(s => storeIds.Contains(s.StoreId ?? 0)
                             && s.InvoiceDate >= fyStart
                             && s.Status == Domain.Enums.InvoiceStatus.Active)
                    .Select(s => new { s.InvoiceDate, s.Total })
                    .ToListAsync();

                var grouped = rawSales
                    .Where(s => s.InvoiceDate.HasValue)
                    .GroupBy(s => new { s.InvoiceDate!.Value.Year, s.InvoiceDate!.Value.Month })
                    .ToDictionary(
                        g => new { g.Key.Year, g.Key.Month },
                        g => new { Revenue = g.Sum(x => x.Total ?? 0), Count = g.Count() });

                // Fill all months from FY start to current month
                var cursor = fyStart;
                while (cursor <= now)
                {
                    var key = new { cursor.Year, cursor.Month };
                    var shortYear = cursor.Year % 100;
                    var label = $"{ShortMonths[cursor.Month - 1]} '{shortYear}";

                    if (grouped.TryGetValue(key, out var data))
                    {
                        monthlySales.Add(new MonthlyRevenuePoint
                        {
                            Label = label,
                            Revenue = data.Revenue,
                            InvoiceCount = data.Count
                        });
                    }
                    else
                    {
                        monthlySales.Add(new MonthlyRevenuePoint
                        {
                            Label = label,
                            Revenue = 0,
                            InvoiceCount = 0
                        });
                    }

                    cursor = cursor.AddMonths(1);
                }
            }

            // Month-on-month comparison (last 5 completed months)
            var mom = new List<MonthOnMonthItem>();
            var monthCursor = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc).AddMonths(-1);

            for (int i = 0; i < 5; i++)
            {
                var mStart = monthCursor.AddMonths(-i);
                var mEnd = mStart.AddMonths(1);
                var prevStart = mStart.AddMonths(-1);

                var current = await SumSales(storeIds, mStart, mEnd);
                var previous = await SumSales(storeIds, prevStart, mStart);

                var change = previous > 0
                    ? Math.Round((current - previous) / previous * 100, 1)
                    : 0;

                mom.Add(new MonthOnMonthItem
                {
                    Month = $"{ShortMonths[mStart.Month - 1]} {mStart.Year}",
                    Amount = current,
                    ChangePercent = change,
                    Trend = change >= 0 ? "up" : "down"
                });
            }

            mom.Reverse(); // oldest first

            return new DealerSalesRevenueDto
            {
                MonthlyRevenue = monthlySales,
                MonthOnMonth = mom
            };
        }

        // ─── Daily Breakdown ───────────────────────────────────────────
        public async Task<DealerDailyBreakdownDto> GetDailyBreakdownAsync(int dealerId, int? year = null, int? month = null)
        {
            var now = DateTimeHelper.IndianNow;
            var targetYear = year ?? now.Year;
            var targetMonth = month ?? now.Month;

            var monthStart = new DateTime(targetYear, targetMonth, 1, 0, 0, 0, DateTimeKind.Utc);
            var monthEnd = monthStart.AddMonths(1);

            // If the target month is the current month, limit to today
            var effectiveEnd = (targetYear == now.Year && targetMonth == now.Month)
                ? now.Date.AddDays(1)
                : monthEnd;

            var storeIds = await GetStoreIdsForDealer(dealerId);

            var days = new List<DailySalesItem>();
            decimal monthTotal = 0;

            if (storeIds.Any())
            {
                var rawSales = await _db.SalesHeaders
                    .AsNoTracking()
                    .Where(s => storeIds.Contains(s.StoreId ?? 0)
                             && s.InvoiceDate >= monthStart
                             && s.InvoiceDate < effectiveEnd
                             && s.Status == Domain.Enums.InvoiceStatus.Active)
                    .Select(s => new { s.InvoiceDate, s.Total })
                    .ToListAsync();

                var grouped = rawSales
                    .Where(s => s.InvoiceDate.HasValue)
                    .GroupBy(s => s.InvoiceDate!.Value.Date)
                    .ToDictionary(g => g.Key, g => g.Sum(x => x.Total ?? 0));

                // Determine the last day to show
                int lastDay = (targetYear == now.Year && targetMonth == now.Month)
                    ? now.Day
                    : DateTime.DaysInMonth(targetYear, targetMonth);

                decimal previousDaySales = 0;

                for (int day = 1; day <= lastDay; day++)
                {
                    var date = new DateTime(targetYear, targetMonth, day, 0, 0, 0, DateTimeKind.Utc);
                    var sales = grouped.TryGetValue(date, out var val) ? val : 0;
                    monthTotal += sales;

                    var change = previousDaySales > 0
                        ? Math.Round((sales - previousDaySales) / previousDaySales * 100, 1)
                        : 0;

                    days.Add(new DailySalesItem
                    {
                        DateLabel = date.ToString("MMM d, yyyy"),
                        Date = date,
                        Sales = sales,
                        ChangePercent = day == 1 ? 0 : change,
                        Trend = change >= 0 ? "up" : "down"
                    });

                    previousDaySales = sales;
                }
            }

            var monthLabel = $"{ShortMonths[targetMonth - 1]} {targetYear}";
            // Use full month name for the label
            var fullMonthLabel = new DateTime(targetYear, targetMonth, 1).ToString("MMMM yyyy");

            return new DealerDailyBreakdownDto
            {
                MonthLabel = fullMonthLabel,
                MonthTotal = monthTotal,
                Days = days
            };
        }

        // ─── Customer Sales ────────────────────────────────────────────
        public async Task<DealerCustomerSalesDto> GetCustomerSalesAsync(int dealerId, int? executiveId = null)
        {
            var now = DateTimeHelper.IndianNow;
            const int monthCount = 6;

            // Build the 6-month window (current month + 5 previous)
            var months = new List<(DateTime Start, DateTime End, string Label)>();
            for (int i = monthCount - 1; i >= 0; i--)
            {
                var d = now.AddMonths(-i);
                var start = new DateTime(d.Year, d.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                var end = start.AddMonths(1);
                var label = $"{ShortMonths[start.Month - 1].ToUpper()} '{start.Year % 100}";
                months.Add((start, end, label));
            }

            var rangeStart = months.First().Start;
            var rangeEnd = months.Last().End;

            // Get executives for this dealer (for the filter dropdown)
            var executives = await _db.Executives
                .AsNoTracking()
                .Where(e => e.DealerId == dealerId && e.Status == "Active")
                .Select(e => new ExecutiveOption { Id = e.Id, Name = e.Name })
                .OrderBy(e => e.Name)
                .ToListAsync();

            // Get assignments (optionally filtered by executive)
            var assignmentsQuery = _db.DealerUserAssignments
                .AsNoTracking()
                .Where(a => a.DealerId == dealerId);

            if (executiveId.HasValue)
                assignmentsQuery = assignmentsQuery.Where(a => a.ExecutiveId == executiveId.Value);

            var assignments = await assignmentsQuery.ToListAsync();
            var userIds = assignments.Select(a => a.UserId).Distinct().ToList();

            if (!userIds.Any())
                return BuildEmptyCustomerSales(months.Select(m => m.Label).ToList(), executives);

            // Map users → stores
            var storeUsers = await _db.StoreUsers
                .AsNoTracking()
                .Where(su => userIds.Contains(su.UserId))
                .ToListAsync();

            var storeIds = storeUsers.Select(su => su.StoreId).Distinct().ToList();

            if (!storeIds.Any())
                return BuildEmptyCustomerSales(months.Select(m => m.Label).ToList(), executives);

            // Build executive lookup: StoreId → Executive Name
            var execLookup = new Dictionary<int, string>();
            foreach (var assignment in assignments.Where(a => a.ExecutiveId.HasValue))
            {
                var execName = executives.FirstOrDefault(e => e.Id == assignment.ExecutiveId!.Value)?.Name ?? "";
                var userStoreIds = storeUsers
                    .Where(su => su.UserId == assignment.UserId)
                    .Select(su => su.StoreId);
                foreach (var sid in userStoreIds)
                {
                    if (!execLookup.ContainsKey(sid))
                        execLookup[sid] = execName;
                }
            }

            // Get all customers in these stores
            var customers = await _db.Customers
                .AsNoTracking()
                .Where(c => storeIds.Contains(c.StoreId ?? 0))
                .Select(c => new { c.Id, c.Name, c.Location, c.StoreId })
                .ToListAsync();

            if (!customers.Any())
                return BuildEmptyCustomerSales(months.Select(m => m.Label).ToList(), executives);

            var customerIds = customers.Select(c => c.Id).ToList();

            // Get all relevant sales
            var rawSales = await _db.SalesHeaders
                .AsNoTracking()
                .Where(s => storeIds.Contains(s.StoreId ?? 0)
                         && customerIds.Contains(s.CustomerId ?? 0)
                         && s.InvoiceDate >= rangeStart
                         && s.InvoiceDate < rangeEnd
                         && s.Status == Domain.Enums.InvoiceStatus.Active)
                .Select(s => new { s.CustomerId, s.InvoiceDate, s.Total })
                .ToListAsync();

            // Group by customer + month
            var salesByCustomerMonth = rawSales
                .Where(s => s.InvoiceDate.HasValue && s.CustomerId.HasValue)
                .GroupBy(s => new { s.CustomerId!.Value, Year = s.InvoiceDate!.Value.Year, Month = s.InvoiceDate!.Value.Month })
                .ToDictionary(
                    g => (CustomerId: g.Key.Value, Year: g.Key.Year, Month: g.Key.Month),
                    g => g.Sum(x => x.Total ?? 0));

            // Build rows
            var rows = new List<CustomerSalesRow>();
            foreach (var cust in customers)
            {
                var monthlySales = new List<decimal?>();
                decimal total = 0;
                bool hasSales = false;

                foreach (var m in months)
                {
                    var key = (CustomerId: cust.Id, Year: m.Start.Year, Month: m.Start.Month);
                    if (salesByCustomerMonth.TryGetValue(key, out var amount) && amount > 0)
                    {
                        monthlySales.Add(amount);
                        total += amount;
                        hasSales = true;
                    }
                    else
                    {
                        monthlySales.Add(null);
                    }
                }

                if (!hasSales) continue; // skip customers with zero sales in the range

                var execName = cust.StoreId.HasValue && execLookup.TryGetValue(cust.StoreId.Value, out var en) ? en : "";

                rows.Add(new CustomerSalesRow
                {
                    CustomerId = cust.Id,
                    CustomerName = cust.Name,
                    Location = cust.Location ?? "",
                    ExecutiveName = execName,
                    MonthlySales = monthlySales,
                    Total = total
                });
            }

            // Sort by total descending
            rows = rows.OrderByDescending(r => r.Total).ToList();

            // Compute column totals
            var monthTotals = new List<decimal>();
            for (int i = 0; i < monthCount; i++)
            {
                monthTotals.Add(rows.Sum(r => r.MonthlySales[i] ?? 0));
            }

            return new DealerCustomerSalesDto
            {
                MonthColumns = months.Select(m => m.Label).ToList(),
                Customers = rows,
                MonthTotals = monthTotals,
                GrandTotal = rows.Sum(r => r.Total),
                Executives = executives
            };
        }

        private static DealerCustomerSalesDto BuildEmptyCustomerSales(List<string> monthLabels, List<ExecutiveOption> executives)
        {
            return new DealerCustomerSalesDto
            {
                MonthColumns = monthLabels,
                Customers = new(),
                MonthTotals = monthLabels.Select(_ => 0m).ToList(),
                GrandTotal = 0,
                Executives = executives
            };
        }

        // ─── Executive Sales ───────────────────────────────────────────
        public async Task<DealerExecutiveSalesDto> GetExecutiveSalesAsync(int dealerId)
        {
            var now = DateTimeHelper.IndianNow;
            const int monthCount = 6;

            // Build the 6-month window (current month + 5 previous)
            var months = new List<(DateTime Start, DateTime End, string Label)>();
            for (int i = monthCount - 1; i >= 0; i--)
            {
                var d = now.AddMonths(-i);
                var start = new DateTime(d.Year, d.Month, 1, 0, 0, 0, DateTimeKind.Utc);
                var end = start.AddMonths(1);
                var label = $"{ShortMonths[start.Month - 1].ToUpper()} '{start.Year % 100}";
                months.Add((start, end, label));
            }

            var rangeStart = months.First().Start;
            var rangeEnd = months.Last().End;

            // Get all executives for this dealer
            var executives = await _db.Executives
                .AsNoTracking()
                .Where(e => e.DealerId == dealerId && e.Status == "Active")
                .ToListAsync();

            if (!executives.Any())
            {
                return new DealerExecutiveSalesDto
                {
                    MonthColumns = months.Select(m => m.Label).ToList(),
                    Executives = new(),
                    MonthTotals = months.Select(_ => 0m).ToList(),
                    GrandTotal = 0
                };
            }

            var execIds = executives.Select(e => e.Id).ToList();

            // Get assignments for these executives
            var assignments = await _db.DealerUserAssignments
                .AsNoTracking()
                .Where(a => a.DealerId == dealerId && a.ExecutiveId.HasValue && execIds.Contains(a.ExecutiveId.Value))
                .ToListAsync();

            var allUserIds = assignments.Select(a => a.UserId).Distinct().ToList();

            // Map users → stores
            var storeUsers = await _db.StoreUsers
                .AsNoTracking()
                .Where(su => allUserIds.Contains(su.UserId))
                .ToListAsync();

            var allStoreIds = storeUsers.Select(su => su.StoreId).Distinct().ToList();

            // Build exec → storeIds mapping
            var execStoreMap = new Dictionary<int, List<int>>();
            foreach (var exec in executives)
            {
                var execUserIds = assignments
                    .Where(a => a.ExecutiveId == exec.Id)
                    .Select(a => a.UserId)
                    .Distinct()
                    .ToList();

                var execStoreIds = storeUsers
                    .Where(su => execUserIds.Contains(su.UserId))
                    .Select(su => su.StoreId)
                    .Distinct()
                    .ToList();

                execStoreMap[exec.Id] = execStoreIds;
            }

            // Count customers per exec (based on store)
            var customerCounts = new Dictionary<int, int>();
            if (allStoreIds.Any())
            {
                var customersByStore = await _db.Customers
                    .AsNoTracking()
                    .Where(c => allStoreIds.Contains(c.StoreId ?? 0))
                    .GroupBy(c => c.StoreId ?? 0)
                    .Select(g => new { StoreId = g.Key, Count = g.Count() })
                    .ToListAsync();

                var storeCustMap = customersByStore.ToDictionary(x => x.StoreId, x => x.Count);

                foreach (var exec in executives)
                {
                    customerCounts[exec.Id] = execStoreMap[exec.Id]
                        .Sum(sid => storeCustMap.TryGetValue(sid, out var c) ? c : 0);
                }
            }

            // Get all relevant sales grouped by store + month
            var rawSales = allStoreIds.Any()
                ? await _db.SalesHeaders
                    .AsNoTracking()
                    .Where(s => allStoreIds.Contains(s.StoreId ?? 0)
                             && s.InvoiceDate >= rangeStart
                             && s.InvoiceDate < rangeEnd
                             && s.Status == Domain.Enums.InvoiceStatus.Active)
                    .Select(s => new { s.StoreId, s.InvoiceDate, s.Total })
                    .ToListAsync()
                : new();

            var salesByStoreMonth = rawSales
                .Where(s => s.InvoiceDate.HasValue && s.StoreId.HasValue)
                .GroupBy(s => new { StoreId = s.StoreId!.Value, Year = s.InvoiceDate!.Value.Year, Month = s.InvoiceDate!.Value.Month })
                .ToDictionary(
                    g => (StoreId: g.Key.StoreId, Year: g.Key.Year, Month: g.Key.Month),
                    g => g.Sum(x => x.Total ?? 0));

            // Build rows
            var rows = new List<ExecutiveSalesRow>();
            foreach (var exec in executives)
            {
                var execStoreIds = execStoreMap[exec.Id];
                var monthlySales = new List<decimal?>();
                decimal total = 0;

                foreach (var m in months)
                {
                    decimal monthSum = 0;
                    bool hasData = false;

                    foreach (var sid in execStoreIds)
                    {
                        var key = (StoreId: sid, Year: m.Start.Year, Month: m.Start.Month);
                        if (salesByStoreMonth.TryGetValue(key, out var amount) && amount > 0)
                        {
                            monthSum += amount;
                            hasData = true;
                        }
                    }

                    monthlySales.Add(hasData ? monthSum : null);
                    total += monthSum;
                }

                rows.Add(new ExecutiveSalesRow
                {
                    ExecutiveId = exec.Id,
                    ExecutiveName = exec.Name,
                    City = exec.City ?? "",
                    CustomerCount = customerCounts.TryGetValue(exec.Id, out var cc) ? cc : 0,
                    MonthlySales = monthlySales,
                    Total = total
                });
            }

            // Sort by total descending
            rows = rows.OrderByDescending(r => r.Total).ToList();

            // Compute column totals
            var monthTotals = new List<decimal>();
            for (int i = 0; i < monthCount; i++)
            {
                monthTotals.Add(rows.Sum(r => r.MonthlySales[i] ?? 0));
            }

            return new DealerExecutiveSalesDto
            {
                MonthColumns = months.Select(m => m.Label).ToList(),
                Executives = rows,
                MonthTotals = monthTotals,
                GrandTotal = rows.Sum(r => r.Total)
            };
        }
    }
}
