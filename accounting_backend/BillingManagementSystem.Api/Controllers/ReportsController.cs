using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Application.Dtos.Reports;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using System.Text.Json.Serialization;
namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class ReportsController : ControllerBase
    {
        // Sale dates at or before this are treated as unset placeholders (e.g. 0001-01-01) and fall back to CreatedAt
        private static readonly DateTime MinValidSaleDate = new DateTime(2000, 1, 1);

        // Constants for magic strings
        private const string PaymentMethodCredit = "Credit";
        private const string PaymentMethodOther = "Other";
        private const string PaymentMethodSplitPayment = "Split Payment";

        /// <summary>
        /// Check if payment method is a split payment ("Other" or "Split Payment")
        /// </summary>
        private static bool IsSplitPayment(string? paymentMethod)
        {
            if (string.IsNullOrEmpty(paymentMethod)) return false;
            return paymentMethod.Equals(PaymentMethodOther, StringComparison.OrdinalIgnoreCase) ||
                   paymentMethod.Equals(PaymentMethodSplitPayment, StringComparison.OrdinalIgnoreCase);
        }
        private const string PaymentMethodCash = "Cash";
        private const string InvoiceTypeSales = "Sales";
        private const string InvoiceTypeSalesReturn = "Sales Return";
        private const string InvoiceTypeLocalPurch = "LocalPurch";
        private const string GstTypeExclusive = "Exclusive";
        private const string GstTypeInclusive = "Inclusive";

        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;
        private readonly IPermissionService _permissionService;

        public ReportsController(ApplicationDbContext db, ITenantService tenantService, IPermissionService permissionService)
        {
            _db = db;
            _tenantService = tenantService;
            _permissionService = permissionService;
        }

        // ── Vendor party lookup (POS sales made to a vendor store SalesHeader.VendorId instead of CustomerId) ──
        private sealed record VendorParty(string Name, string? MobileNumber, string? GstNumber);

        private async Task<Dictionary<int, VendorParty>> GetVendorPartiesAsync(IEnumerable<int?> vendorIds)
        {
            var ids = vendorIds.Where(id => id.HasValue).Select(id => id!.Value).Distinct().ToList();
            if (ids.Count == 0) return new Dictionary<int, VendorParty>();

            return await _db.Vendors
                .AsNoTracking()
                .Where(v => ids.Contains(v.Id))
                .Select(v => new { v.Id, v.VendorName, v.MobileNumber, v.GstNumber })
                .ToDictionaryAsync(v => v.Id, v => new VendorParty(v.VendorName, v.MobileNumber, v.GstNumber));
        }

        private static VendorParty? VendorOf(Dictionary<int, VendorParty> vendors, int? vendorId) =>
            vendorId.HasValue && vendors.TryGetValue(vendorId.Value, out var v) ? v : null;

        /// <summary>
        /// Get list of categories for filtering reports
        /// </summary>
        [HttpGet("Categories")]
        public async Task<ActionResult<List<ReportCategoryDto>>> GetCategories()
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var categories = await _db.Categories
                .Where(c => c.StoreId == storeId)
                .OrderBy(c => c.CategoryName)
                .Select(c => new ReportCategoryDto
                {
                    Id = c.Id,
                    CategoryCode = c.CategoryCode,
                    CategoryName = c.CategoryName
                })
                .ToListAsync();

            return Ok(categories);
        }

        /// <summary>
        /// Get day-wise analysis report with sales, profit margin, and monthly performance
        /// </summary>
        /// <param name="date">The date for analysis (defaults to today)</param>
        [HttpGet("DayWiseAnalysis")]
        public async Task<ActionResult<BillingManagementSystem.Application.Dtos.Reports.DayWiseAnalysisDto>> GetDayWiseAnalysis(
            [FromQuery] DateTime? date,
            [FromQuery] int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var analysisDate = date ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var analysisDayEnd = analysisDate.Date.AddDays(1).AddTicks(-1);

            // Helper function to calculate base cost considering PurchaseInclusive
            decimal CalculateBaseCost(decimal costRate, decimal quantity, decimal taxPercent, bool purchaseInclusive)
            {
                var grossCost = costRate * quantity;
                if (purchaseInclusive && taxPercent > 0)
                {
                    return grossCost / (1 + taxPercent / 100m);
                }
                return grossCost;
            }

            // Base query helper with optional branchId filter
            IQueryable<SalesHeader> SalesQuery() 
            {
                var q = _db.SalesHeaders.FilterByTenant(_tenantService)
                    .Where(s => s.Status != InvoiceStatus.Cancelled);
                if (branchId.HasValue)
                    q = q.Where(s => s.BranchId == branchId.Value);
                return q;
            }

            // Get selected day's sales
            var selectedDaySales = await SalesQuery()
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= analysisDate.Date
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= analysisDayEnd)
                .SumAsync(s => s.Total ?? 0m);

            // Get selected day's cost (with PurchaseInclusive consideration)
            var selectedDayCostItems = await SalesQuery()
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= analysisDate.Date
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= analysisDayEnd)
                .SelectMany(s => s.SalesItems!)
                .Select(si => new { si.CostRate, si.Quantity, Tax = si.Item != null ? si.Item.Tax : 0m, PurchaseInclusive = si.Item != null && si.Item.PurchaseInclusive })
                .ToListAsync();
            var selectedDayCost = selectedDayCostItems.Sum(x => CalculateBaseCost(x.CostRate, x.Quantity, x.Tax, x.PurchaseInclusive));

            // Selected day's profit
            var selectedDayProfit = selectedDaySales - selectedDayCost;

            // Calculate last 3 months period (current period)
            var currentPeriodEnd = analysisDate.Date;
            var currentPeriodStart = analysisDate.AddMonths(-3).Date;

            // Calculate previous 3 months period (for comparison)
            var previousPeriodEnd = currentPeriodStart.AddDays(-1);
            var previousPeriodStart = previousPeriodEnd.AddMonths(-3).Date;

            // Get current 3-month sales
            var current3MonthSales = await SalesQuery()
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= currentPeriodStart
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= currentPeriodEnd)
                .SumAsync(s => s.Total ?? 0m);

            // Get previous 3-month sales
            var previous3MonthSales = await SalesQuery()
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= previousPeriodStart
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= previousPeriodEnd)
                .SumAsync(s => s.Total ?? 0m);

            // Calculate sales percentage change
            var salesPercentChange = previous3MonthSales > 0 
                ? Math.Round(((current3MonthSales - previous3MonthSales) / previous3MonthSales) * 100, 0) 
                : 0;

            // Get current 3-month cost (with PurchaseInclusive consideration)
            var current3MonthCostItems = await SalesQuery()
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= currentPeriodStart
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= currentPeriodEnd)
                .SelectMany(s => s.SalesItems!)
                .Select(si => new { si.CostRate, si.Quantity, Tax = si.Item != null ? si.Item.Tax : 0m, PurchaseInclusive = si.Item != null && si.Item.PurchaseInclusive })
                .ToListAsync();
            var current3MonthCost = current3MonthCostItems.Sum(x => CalculateBaseCost(x.CostRate, x.Quantity, x.Tax, x.PurchaseInclusive));

            // Get previous 3-month cost (with PurchaseInclusive consideration)
            var previous3MonthCostItems = await SalesQuery()
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= previousPeriodStart
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= previousPeriodEnd)
                .SelectMany(s => s.SalesItems!)
                .Select(si => new { si.CostRate, si.Quantity, Tax = si.Item != null ? si.Item.Tax : 0m, PurchaseInclusive = si.Item != null && si.Item.PurchaseInclusive })
                .ToListAsync();
            var previous3MonthCost = previous3MonthCostItems.Sum(x => CalculateBaseCost(x.CostRate, x.Quantity, x.Tax, x.PurchaseInclusive));

            // Calculate profit margins for 3-month periods
            var current3MonthProfit = current3MonthSales - current3MonthCost;
            var previous3MonthProfit = previous3MonthSales - previous3MonthCost;

            // Calculate profit percentage change
            var profitPercentChange = previous3MonthProfit > 0 
                ? Math.Round(((current3MonthProfit - previous3MonthProfit) / previous3MonthProfit) * 100, 0) 
                : 0;

            // Get graph data for last 7 days (Sales and Profit)
            var salesGraphData = new List<BillingManagementSystem.Application.Dtos.Reports.GraphPointDto>();
            var profitGraphData = new List<BillingManagementSystem.Application.Dtos.Reports.GraphPointDto>();

            // Pre-fetch all data for the 7-day period to avoid N+1 queries
            var graphStartDate = analysisDate.AddDays(-6).Date;
            var graphEndDate = analysisDayEnd;

            var salesByDay = await SalesQuery()
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= graphStartDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= graphEndDate)
                .GroupBy(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt).Date)
                .Select(g => new { Date = g.Key, Sales = g.Sum(s => s.Total ?? 0m) })
                .ToDictionaryAsync(x => x.Date, x => x.Sales);

            var costItemsByDay = await SalesQuery()
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= graphStartDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= graphEndDate)
                .SelectMany(s => s.SalesItems!.Select(si => new 
                { 
                    Date = (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt).Date,
                    si.CostRate, 
                    si.Quantity, 
                    Tax = si.Item != null ? si.Item.Tax : 0m, 
                    PurchaseInclusive = si.Item != null && si.Item.PurchaseInclusive 
                }))
                .ToListAsync();

            var costByDay = costItemsByDay
                .GroupBy(x => x.Date)
                .ToDictionary(
                    g => g.Key, 
                    g => g.Sum(x => CalculateBaseCost(x.CostRate, x.Quantity, x.Tax, x.PurchaseInclusive))
                );

            for (int i = 6; i >= 0; i--)
            {
                var dayDate = analysisDate.AddDays(-i).Date;

                var daySales = salesByDay.GetValueOrDefault(dayDate, 0m);
                var dayCost = costByDay.GetValueOrDefault(dayDate, 0m);
                var dayProfit = daySales - dayCost;

                salesGraphData.Add(new BillingManagementSystem.Application.Dtos.Reports.GraphPointDto
                {
                    Date = dayDate,
                    DayName = dayDate.ToString("ddd"),
                    Value = daySales
                });

                profitGraphData.Add(new BillingManagementSystem.Application.Dtos.Reports.GraphPointDto
                {
                    Date = dayDate,
                    DayName = dayDate.ToString("ddd"),
                    Value = dayProfit
                });
            }

            // Get monthly performance for last 3 months
            var monthlyPerformance = new List<BillingManagementSystem.Application.Dtos.Reports.MonthlyPerformanceDto>();
            
            for (int i = 0; i < 3; i++)
            {
                var monthDate = analysisDate.AddMonths(-i);
                var monthStart = new DateTime(monthDate.Year, monthDate.Month, 1);
                var monthEnd = monthStart.AddMonths(1).AddDays(-1);

                var monthSales = await SalesQuery()
                    .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= monthStart
                             && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= monthEnd)
                    .SumAsync(s => s.Total ?? 0m);

                monthlyPerformance.Add(new BillingManagementSystem.Application.Dtos.Reports.MonthlyPerformanceDto
                {
                    MonthName = monthDate.ToString("MMMM"),
                    Month = monthDate.Month,
                    Year = monthDate.Year,
                    Amount = monthSales
                });
            }

            var result = new BillingManagementSystem.Application.Dtos.Reports.DayWiseAnalysisDto
            {
                Date = analysisDate,
                TotalSales = new BillingManagementSystem.Application.Dtos.Reports.SalesAnalysisDto
                {
                    Amount = selectedDaySales,
                    PercentageVsLastQuarter = salesPercentChange,
                    ComparisonText = $"{(salesPercentChange >= 0 ? "+" : "")}{salesPercentChange}% vs last quarter",
                    GraphData = salesGraphData
                },
                ProfitMargin = new BillingManagementSystem.Application.Dtos.Reports.ProfitMarginAnalysisDto
                {
                    Amount = selectedDayProfit,
                    PercentageVsLastQuarter = profitPercentChange,
                    ComparisonText = $"{(profitPercentChange >= 0 ? "+" : "")}{profitPercentChange}% vs last quarter",
                    GraphData = profitGraphData
                },
                MonthlyPerformance = monthlyPerformance
            };

            return Ok(result);
        }

        /// <summary>
        /// Gets the start date of the quarter for a given date
        /// </summary>
        private static DateTime GetQuarterStartDate(DateTime date)
        {
            var quarter = (date.Month - 1) / 3;
            return new DateTime(date.Year, quarter * 3 + 1, 1);
        }

        // GET: api/Reports/OutstandingCustomers
        [HttpGet("OutstandingCustomers")]
        public async Task<ActionResult<OutstandingCustomerReportResponse>> GetOutstandingCustomers(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? customerId)
        {
            // Adjust toDate to end of day if time is 00:00:00 (date-only)
            DateTime? adjustedToDate = toDate;
            if (toDate.HasValue && toDate.Value.TimeOfDay == TimeSpan.Zero)
            {
                adjustedToDate = toDate.Value.Date.AddDays(1).AddTicks(-1);
            }

            // Query all sales with outstanding balance (Credit or Split Payment with credit portion)
            IQueryable<BillingManagementSystem.Domain.Models.SalesHeader> salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => s.Status != InvoiceStatus.Cancelled)
                .Where(s => s.CustomerId.HasValue && s.BalanceAmount > 0);

            // Filter by specific customer if provided
            if (customerId.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.CustomerId == customerId.Value);
            }

            // Apply date filters
            if (fromDate.HasValue)
            {
                salesQuery = salesQuery.Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= fromDate.Value);
            }
            if (adjustedToDate.HasValue)
            {
                salesQuery = salesQuery.Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= adjustedToDate.Value);
            }

            var creditSales = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .Select(s => new
                {
                    s.Id,
                    s.CustomerId,
                    InvoiceDate = s.BillDates ?? s.InvoiceDate ?? s.CreatedAt,
                    InvoiceNo = s.BillNo ?? s.InvoiceNumber ?? "",
                    Amount = s.BalanceAmount // Use BalanceAmount for outstanding (works for both Credit and Split Payment)
                })
                .ToListAsync();

            // Get customer names
            var storeId = _tenantService.GetCurrentStoreId();

            // Candidate customers matching the optional filter. A customer is "outstanding" if they have an
            // open credit sale, an opening balance, or any receipt/payment voucher activity — not credit sales alone.
            var candidateQuery = _db.Customers.FilterByTenant(_tenantService);
            if (customerId.HasValue)
                candidateQuery = candidateQuery.Where(c => c.Id == customerId.Value);

            var candidates = await candidateQuery
                .Select(c => new { c.Id, c.Name, c.OpeningBalance, c.LedgerId })
                .ToListAsync();

            var candidateLedgerIds = candidates
                .Where(c => c.LedgerId.HasValue)
                .Select(c => c.LedgerId!.Value)
                .ToList();

            // Receipt voucher entries (payments received from customers → credit)
            var rvQuery = _db.ReceiptVoucherEntries
                .Where(e => candidateLedgerIds.Contains(e.LedgerId))
                .Where(e => storeId == null || e.ReceiptVoucher.StoreId == storeId);
            if (fromDate.HasValue)
                rvQuery = rvQuery.Where(e => e.ReceiptVoucher.VoucherDate >= fromDate.Value);
            if (adjustedToDate.HasValue)
                rvQuery = rvQuery.Where(e => e.ReceiptVoucher.VoucherDate <= adjustedToDate.Value);
            var receiptVoucherTxns = candidateLedgerIds.Any()
                ? await rvQuery.Select(e => new { e.LedgerId, e.Amount, e.ReceiptVoucher.VoucherDate, e.ReceiptVoucher.VoucherNo }).ToListAsync()
                : new();

            // Payment voucher entries (payments/adjustments to customers → debit)
            var pvQuery = _db.PaymentVoucherEntries
                .Where(e => candidateLedgerIds.Contains(e.LedgerId))
                .Where(e => storeId == null || e.PaymentVoucher.StoreId == storeId);
            if (fromDate.HasValue)
                pvQuery = pvQuery.Where(e => e.PaymentVoucher.VoucherDate >= fromDate.Value);
            if (adjustedToDate.HasValue)
                pvQuery = pvQuery.Where(e => e.PaymentVoucher.VoucherDate <= adjustedToDate.Value);
            var paymentVoucherTxns = candidateLedgerIds.Any()
                ? await pvQuery.Select(e => new { e.LedgerId, e.Amount, e.PaymentVoucher.VoucherDate, e.PaymentVoucher.VoucherNo }).ToListAsync()
                : new();

            // Keep only customers that actually have outstanding activity.
            var creditSaleCustomerIds = creditSales.Select(s => s.CustomerId!.Value).Distinct().ToHashSet();
            var ledgersWithVouchers = receiptVoucherTxns.Select(r => r.LedgerId)
                .Concat(paymentVoucherTxns.Select(p => p.LedgerId))
                .ToHashSet();

            var includedCustomers = candidates
                .Where(c => creditSaleCustomerIds.Contains(c.Id)
                    || c.OpeningBalance > 0
                    || (c.LedgerId.HasValue && ledgersWithVouchers.Contains(c.LedgerId.Value)))
                .ToList();

            var customerIds = includedCustomers.Select(c => c.Id).ToList();
            var customers = includedCustomers.ToDictionary(c => c.Id, c => c.Name);

            var customerLedgerMap = includedCustomers
                .Where(c => c.LedgerId.HasValue)
                .Select(c => new { c.Id, c.Name, LedgerId = c.LedgerId!.Value })
                .ToList();
            var ledgerToCustomer = customerLedgerMap.ToDictionary(c => c.LedgerId, c => new { c.Id, c.Name });
            var customerLedgerIds = customerLedgerMap.Select(c => c.LedgerId).ToList();

            var transactions = new List<OutstandingCustomerTransactionDto>();
            int rowNumber = 1;
            decimal runningBalance = 0;

            // Opening balance entries first
            if (customerIds.Any())
            {
                var customersWithOpeningBalance = await _db.Customers
                    .Where(c => customerIds.Contains(c.Id) && c.OpeningBalance > 0)
                    .Select(c => new { c.Id, c.Name, c.OpeningBalance })
                    .ToListAsync();

                foreach (var cust in customersWithOpeningBalance)
                {
                    runningBalance += cust.OpeningBalance;
                    transactions.Add(new OutstandingCustomerTransactionDto
                    {
                        No = rowNumber++,
                        InvoiceDate = DateTime.MinValue,
                        InvoiceType = "Opening Balance",
                        InvoiceNo = $"OB-{cust.Id:D6}",
                        CustomerName = cust.Name,
                        DebitAmount = cust.OpeningBalance,
                        CreditAmount = 0,
                        BalanceAmount = runningBalance
                    });
                }
            }

            // Merge sales + vouchers sorted by date
            var datedEntries = new List<(DateTime Date, string Type, string No, string CustomerName, decimal Debit, decimal Credit)>();

            foreach (var sale in creditSales)
                datedEntries.Add((sale.InvoiceDate, InvoiceTypeSales, sale.InvoiceNo,
                    customers.GetValueOrDefault(sale.CustomerId!.Value, "Unknown"), sale.Amount, 0));

            foreach (var rv in receiptVoucherTxns)
                datedEntries.Add((rv.VoucherDate, "Receipt Voucher", rv.VoucherNo,
                    ledgerToCustomer.GetValueOrDefault(rv.LedgerId)?.Name ?? "Unknown", 0, rv.Amount));

            foreach (var pv in paymentVoucherTxns)
                datedEntries.Add((pv.VoucherDate, "Payment Voucher", pv.VoucherNo,
                    ledgerToCustomer.GetValueOrDefault(pv.LedgerId)?.Name ?? "Unknown", pv.Amount, 0));

            foreach (var entry in datedEntries.OrderBy(e => e.Date))
            {
                runningBalance += entry.Debit - entry.Credit;
                transactions.Add(new OutstandingCustomerTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = entry.Date,
                    InvoiceType = entry.Type,
                    InvoiceNo = entry.No,
                    CustomerName = entry.CustomerName,
                    DebitAmount = entry.Debit,
                    CreditAmount = entry.Credit,
                    BalanceAmount = runningBalance
                });
            }

            var totalCreditAmount = creditSales.Sum(s => s.Amount);
            var totalCustomers = customerIds.Count;

            // Calculate actual outstanding from ledger (Debit - Credit)
            decimal totalOutstandingAmount = 0;
            if (customerLedgerIds.Any())
            {
                totalOutstandingAmount = await _db.JournalEntryDetails
                    .Where(jed => customerLedgerIds.Contains(jed.LedgerId)
                        && (storeId == null || jed.JournalEntry != null && jed.JournalEntry.StoreId == storeId))
                    .Select(jed => (decimal?)(jed.DebitAmount - jed.CreditAmount))
                    .SumAsync() ?? 0m;
            }

            return Ok(new OutstandingCustomerReportResponse
            {
                TotalCreditAmount = totalCreditAmount,
                TotalOutstandingAmount = totalOutstandingAmount,
                TotalCustomers = totalCustomers,
                Transactions = transactions
            });
        }

        // GET: api/Reports/OutstandingCustomersList
        [HttpGet("OutstandingCustomersList")]
        public async Task<ActionResult<OutstandingCustomersListResponse>> GetOutstandingCustomersList()
        {
            // Get all customers with ledgers
            var customers = await _db.Customers
                .FilterByTenant(_tenantService)
                .Where(c => c.LedgerId.HasValue)
                .Select(c => new { c.Id, c.Name, c.CustomersId, c.MobileNumber, c.LedgerId })
                .ToListAsync();

            var customerList = new List<OutstandingCustomerListDto>();
            int index = 1;

            foreach (var customer in customers)
            {
                // Calculate outstanding from ledger (Debit - Credit)
                var ledgerBalance = await _db.JournalEntryDetails
                    .Include(jed => jed.JournalEntry)
                    .Where(jed => jed.LedgerId == customer.LedgerId && jed.JournalEntry!.StoreId == _tenantService.GetCurrentStoreId())
                    .SumAsync(jed => jed.DebitAmount - jed.CreditAmount);

                if (ledgerBalance > 0)
                {
                    // Calculate total credit amount from Credit sales + Credit portions of Split Payments
                    var totalCreditFromCreditSales = await _db.SalesHeaders
                        .FilterByTenant(_tenantService)
                        .Where(s => s.Status != InvoiceStatus.Cancelled)
                        .Where(s => s.PaymentMethod == PaymentMethodCredit && s.CustomerId == customer.Id)
                        .SumAsync(s => s.Total ?? 0m);

                    var totalCreditFromSplitPayments = await _db.PaymentDetails
                        .Include(pd => pd.SalesHeader)
                        .Where(pd => pd.SalesHeader!.CustomerId == customer.Id 
                            && pd.SalesHeader.StoreId == _tenantService.GetCurrentStoreId()
                            && pd.PaymentMethod == PaymentMethodCredit)
                        .SumAsync(pd => pd.Amount);

                    var totalCreditAmount = totalCreditFromCreditSales + totalCreditFromSplitPayments;

                    customerList.Add(new OutstandingCustomerListDto
                    {
                        Id = index++,
                        CustomerId = customer.Id,
                        CustomerName = customer.Name,
                        CustomerCode = customer.CustomersId ?? "",
                        CustomerNumber = customer.MobileNumber ?? "",
                        TotalCreditAmount = totalCreditAmount,
                        TotalOutstandingAmount = ledgerBalance
                    });
                }
            }

            customerList = customerList.OrderByDescending(c => c.TotalOutstandingAmount).ToList();

            return Ok(new OutstandingCustomersListResponse
            {
                TotalCreditAmount = customerList.Sum(c => c.TotalCreditAmount),
                TotalOutstandingAmount = customerList.Sum(c => c.TotalOutstandingAmount),
                Customers = customerList
            });
        }

        // GET: api/Reports/AgingReport
        [HttpGet("AgingReport")]
        public async Task<ActionResult<AgingReportResponse>> GetAgingReport()
        {
            var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            
            // Get all unpaid/partial invoices (Credit or Split Payment with credit portion)
            var invoices = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => s.Status != InvoiceStatus.Cancelled)
                .Where(s => s.CustomerId.HasValue 
                    && s.BalanceAmount > 0)
                .Include(s => s.SalesItems)
                .ToListAsync();

            // Get customer names
            var customerIds = invoices.Select(i => i.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.CustomersId })
                .ToDictionaryAsync(c => c.Id);

            var agingDetails = new List<AgingDetailDto>();
            var summary = new AgingSummaryDto();
            int no = 1;

            foreach (var invoice in invoices)
            {
                var invoiceDate = (invoice.BillDates ?? invoice.InvoiceDate ?? invoice.CreatedAt).Date;
                var daysOld = (today - invoiceDate).Days;
                var balanceAmount = invoice.BalanceAmount;
                var customerInfo = customers.GetValueOrDefault(invoice.CustomerId!.Value);

                // Categorize by aging bucket
                string agingBucket;
                if (daysOld <= 30)
                {
                    agingBucket = "0-30 Days";
                    summary.Days0To30 += balanceAmount;
                }
                else if (daysOld <= 60)
                {
                    agingBucket = "31-60 Days";
                    summary.Days31To60 += balanceAmount;
                }
                else if (daysOld <= 90)
                {
                    agingBucket = "61-90 Days";
                    summary.Days61To90 += balanceAmount;
                }
                else
                {
                    agingBucket = "90+ Days";
                    summary.Days90Plus += balanceAmount;
                }

                agingDetails.Add(new AgingDetailDto
                {
                    No = no++,
                    CustomerId = invoice.CustomerId!.Value,
                    CustomerName = customerInfo?.Name ?? "Unknown",
                    CustomerCode = customerInfo?.CustomersId ?? "",
                    InvoiceNo = invoice.BillNo ?? invoice.InvoiceNumber ?? "",
                    InvoiceDate = invoiceDate,
                    InvoiceAmount = invoice.Total ?? 0,
                    PaidAmount = invoice.PaidAmount,
                    BalanceAmount = balanceAmount,
                    DaysOutstanding = daysOld,
                    AgingBucket = agingBucket
                });
            }

            summary.TotalOutstanding = summary.Days0To30 + summary.Days31To60 + summary.Days61To90 + summary.Days90Plus;

            return Ok(new AgingReportResponse
            {
                Summary = summary,
                Details = agingDetails.OrderByDescending(d => d.DaysOutstanding).ThenBy(d => d.CustomerName).ToList()
            });
        }

        // GET: api/Reports/CustomerUnpaidInvoices/{customerId}
        [HttpGet("CustomerUnpaidInvoices/{customerId}")]
        public async Task<ActionResult<CustomerUnpaidInvoicesResponse>> GetCustomerUnpaidInvoices(int customerId)
        {
            var customer = await _db.Customers
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(c => c.Id == customerId);

            if (customer == null)
                return NotFound($"Customer with ID {customerId} not found");

            var unpaidInvoices = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => s.CustomerId == customerId 
                    && s.BalanceAmount > 0)
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .Select(s => new CustomerUnpaidInvoiceDto
                {
                    InvoiceId = s.Id,
                    InvoiceNo = s.BillNo ?? s.InvoiceNumber ?? "",
                    InvoiceDate = s.BillDates ?? s.InvoiceDate ?? s.CreatedAt,
                    InvoiceAmount = s.Total ?? 0,
                    PaidAmount = s.PaidAmount,
                    BalanceAmount = s.BalanceAmount
                })
                .ToListAsync();

            return Ok(new CustomerUnpaidInvoicesResponse
            {
                CustomerId = customer.Id,
                CustomerName = customer.Name,
                CustomerCode = customer.CustomersId ?? "",
                TotalOutstanding = unpaidInvoices.Sum(i => i.BalanceAmount),
                Invoices = unpaidInvoices
            });
        }

        /// <summary>
        /// Bill FIFO Settlement Report — shows bill-wise outstanding with FIFO payment allocation,
        /// ageing, credit days, delay days and running ledger balance.
        /// </summary>
        [HttpGet("BillFifoSettlement")]
        public async Task<ActionResult<BillFifoSettlementResponse>> GetBillFifoSettlement(
            [FromQuery] int? customerId,
            [FromQuery] int? branchId,
            [FromQuery] string? saleType,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var asOfDate = (toDate ?? today).Date;

            // ── Build base query ───────────────────────────────────────────────
            IQueryable<BillingManagementSystem.Domain.Models.SalesHeader> query = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => s.CustomerId.HasValue
                    && (s.Total ?? 0) > 0
                    && (s.PaymentMethod == PaymentMethodCredit || s.PaymentMethod == "Split Payment"));

            if (customerId.HasValue)
                query = query.Where(s => s.CustomerId == customerId.Value);

            if (branchId.HasValue)
                query = query.Where(s => s.BranchId == branchId.Value);

            // saleType filter: "sale" or "localsale"; null/empty = all
            if (!string.IsNullOrWhiteSpace(saleType) && saleType.ToLower() != "all")
                query = query.Where(s => s.SaleType != null && s.SaleType.ToLower() == saleType.ToLower());

            if (fromDate.HasValue)
                query = query.Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= asOfDate.AddDays(1).AddTicks(-1));

            var bills = await query
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .Select(s => new
                {
                    s.Id,
                    s.CustomerId,
                    s.BranchId,
                    SaleType = s.SaleType ?? "sale",
                    BillDate = s.BillDates ?? s.InvoiceDate ?? s.CreatedAt,
                    BillNo = s.BillNo ?? s.InvoiceNumber ?? s.Id.ToString(),
                    Total = s.Total ?? 0,
                    s.PaidAmount,
                    s.BalanceAmount
                })
                .ToListAsync();

            if (!bills.Any())
                return Ok(new BillFifoSettlementResponse());

            // ── Fetch customer info ────────────────────────────────────────────
            var customerIds = bills.Select(b => b.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.MobileNumber })
                .ToDictionaryAsync(c => c.Id);

            // ── Fetch branch names ─────────────────────────────────────────────
            var branchIds = bills.Where(b => b.BranchId.HasValue).Select(b => b.BranchId!.Value).Distinct().ToList();
            var branches = branchIds.Any()
                ? await _db.Branches
                    .Where(b => branchIds.Contains(b.Id))
                    .Select(b => new { b.Id, b.BranchName })
                    .ToDictionaryAsync(b => b.Id, b => b.BranchName)
                : new Dictionary<int, string>();

            // ── Fetch receipt voucher credits per customer (from journal entries) ──
            var customerLedgerMap = await _db.Customers
                .Where(c => customerIds.Contains(c.Id) && c.LedgerId.HasValue)
                .Select(c => new { c.Id, LedgerId = c.LedgerId!.Value, c.CreditDuedate })
                .ToDictionaryAsync(c => c.Id);

            var ledgerIds = customerLedgerMap.Values.Select(c => c.LedgerId).Distinct().ToList();

            // Sum all credit entries on customer ledgers from receipt vouchers
            var receiptCreditsByLedger = ledgerIds.Any()
                ? await _db.JournalEntryDetails
                    .Where(d => ledgerIds.Contains(d.LedgerId) && d.CreditAmount > 0
                        && d.JournalEntry.ReferenceType == "Receipt")
                    .GroupBy(d => d.LedgerId)
                    .Select(g => new { LedgerId = g.Key, Total = g.Sum(d => d.CreditAmount) })
                    .ToDictionaryAsync(g => g.LedgerId, g => g.Total)
                : new Dictionary<int, decimal>();

            // Map receipt credits to customer ID
            var receiptCreditsByCustomer = customerLedgerMap
                .ToDictionary(kv => kv.Key, kv => receiptCreditsByLedger.GetValueOrDefault(kv.Value.LedgerId, 0m));

            // ── FIFO settlement — apply receipt credits oldest bill first ──
            var rows = new List<BillFifoRowDto>();
            decimal runningBalance = 0;
            var remainingCredits = new Dictionary<int, decimal>(receiptCreditsByCustomer);

            foreach (var bill in bills)
            {
                var custId = bill.CustomerId!.Value;
                var customer = customers.GetValueOrDefault(custId);
                var branchName = bill.BranchId.HasValue ? (branches.GetValueOrDefault(bill.BranchId.Value) ?? "") : "";
                var billDate = bill.BillDate.Date;
                var billAgeing = (asOfDate - billDate).Days;

                // Credit days from customer's CreditDuedate (number of days)
                var creditDays = customerLedgerMap.TryGetValue(custId, out var cl) && cl.CreditDuedate.HasValue
                    ? cl.CreditDuedate.Value : 0;
                var delayDays = Math.Max(0, billAgeing - creditDays);

                // Initial settlement from split payment at time of sale
                var initialSettled = bill.PaidAmount;
                var billBalance = bill.BalanceAmount; // Credit portion still on ledger

                // Apply receipt credits FIFO
                var remaining = remainingCredits.GetValueOrDefault(custId, 0m);
                var fifoSettled = Math.Min(remaining, billBalance);
                remainingCredits[custId] = remaining - fifoSettled;

                var totalSettled = initialSettled + fifoSettled;
                var unsettled = billBalance - fifoSettled;

                runningBalance += unsettled;

                rows.Add(new BillFifoRowDto
                {
                    VchType = bill.SaleType,
                    VchDate = bill.BillDate,
                    Party = customer?.Name ?? "Unknown",
                    Area = branchName,
                    BillNo = bill.BillNo,
                    BillAgeing = billAgeing,
                    CreditDays = creditDays,
                    DelayDays = delayDays,
                    AmountD = bill.Total,
                    AmountC = totalSettled,
                    SettledAmount = totalSettled,
                    UnsettledAmount = unsettled,
                    LedgerBalance = runningBalance
                });
            }

            var partyName = customers.Count == 1 ? customers.Values.First().Name : "Multiple Parties";
            var partyNumber = customers.Count == 1 ? customers.Values.First().MobileNumber : null;
            var partyCreditDays = customers.Count == 1 && customerLedgerMap.TryGetValue(customers.Values.First().Id, out var clInfo) && clInfo.CreditDuedate.HasValue
                ? clInfo.CreditDuedate.Value : 0;

            return Ok(new BillFifoSettlementResponse
            {
                PartyName = partyName,
                PartyNumber = partyNumber,
                CreditDays = partyCreditDays,
                TotalDebit = rows.Sum(r => r.AmountD),
                TotalCredit = rows.Sum(r => r.AmountC),
                TotalSettled = rows.Sum(r => r.SettledAmount),
                TotalUnsettled = rows.Sum(r => r.UnsettledAmount),
                DelayBillCount = rows.Count(r => r.DelayDays > 0 && r.UnsettledAmount > 0),
                DelayBillAmount = rows.Where(r => r.DelayDays > 0 && r.UnsettledAmount > 0).Sum(r => r.UnsettledAmount),
                Rows = rows
            });
        }

        /// <summary>
        /// Get Statement of Account for a customer showing all ledger transactions
        /// </summary>
        [HttpGet("StatementOfAccount/{customerId}")]
        public async Task<IActionResult> GetStatementOfAccount(int customerId, [FromQuery] DateTime? fromDate, [FromQuery] DateTime? toDate)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store ID not found");

            var customer = await _db.Customers
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(c => c.Id == customerId);

            if (customer == null)
                return NotFound("Customer not found");

            // Find customer's ledger account (customer has LedgerId reference)
            if (!customer.LedgerId.HasValue)
                return NotFound("Customer does not have an associated ledger account");

            var customerLedgerId = customer.LedgerId.Value;

            // Set date range defaults
            var startDate = fromDate ?? DateTime.MinValue;
            var endDate = toDate ?? DateTime.Now.Date;

            // Get opening balance (sum of all transactions before startDate)
            var openingBalanceQuery = await _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => jed.LedgerId == customerLedgerId)
                .Where(jed => jed.JournalEntry!.VoucherDate < startDate)
                .Where(jed => jed.JournalEntry!.StoreId == storeId)
                .SumAsync(jed => jed.DebitAmount - jed.CreditAmount);

            // Add customer opening balance if exists
            var customerOpeningBalance = customer.OpeningBalance;
            var openingBalance = openingBalanceQuery + customerOpeningBalance;

            // Get all transactions within date range
            var transactions = await _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => jed.LedgerId == customerLedgerId)
                .Where(jed => jed.JournalEntry!.VoucherDate >= startDate && jed.JournalEntry!.VoucherDate <= endDate)
                .Where(jed => jed.JournalEntry!.StoreId == storeId)
                .OrderBy(jed => jed.JournalEntry!.VoucherDate)
                .ThenBy(jed => jed.JournalEntry!.Id)
                .Select(jed => new StatementTransactionDto
                {
                    Date = jed.JournalEntry!.VoucherDate,
                    TransactionType = jed.JournalEntry.ReferenceType ?? "Journal",
                    ReferenceNo = jed.JournalEntry.VoucherNo ?? "",
                    Description = jed.JournalEntry.Description ?? "",
                    DebitAmount = jed.DebitAmount,
                    CreditAmount = jed.CreditAmount
                })
                .ToListAsync();

            // Calculate running balance
            decimal runningBalance = openingBalance;
            foreach (var txn in transactions)
            {
                runningBalance += txn.DebitAmount - txn.CreditAmount;
                txn.Balance = runningBalance;
            }

            var closingBalance = runningBalance;

            return Ok(new StatementOfAccountResponse
            {
                CustomerId = customer.Id,
                CustomerName = customer.Name,
                CustomerCode = customer.CustomersId ?? "",
                FromDate = startDate,
                ToDate = endDate,
                OpeningBalance = openingBalance,
                ClosingBalance = closingBalance,
                TotalDebit = transactions.Sum(t => t.DebitAmount),
                TotalCredit = transactions.Sum(t => t.CreditAmount),
                Transactions = transactions
            });
        }

        /// <summary>
        /// Get Day Book report - all sales and sales return transactions for a date range
        /// </summary>
        [HttpGet("DayBook")]
        public async Task<ActionResult<DayBookResponse>> GetDayBook(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? customerId,
            [FromQuery] int? vendorId,
            [FromQuery] int? branchId,
            [FromQuery] string? saleType,
            [FromQuery] string? orderType,
            [FromQuery] string? mop)
        {
            var isAllMop = string.IsNullOrEmpty(mop) || string.Equals(mop, "All", StringComparison.OrdinalIgnoreCase);
            var userBranchId = _tenantService.GetCurrentBranchId();

            // If user is branch-level, they can only see their branch (ignore branchId parameter)
            // If user is store-level admin (userBranchId is null), they can filter by any branch or see all
            var effectiveBranchId = userBranchId ?? branchId;

            // Use dates as provided (frontend passes shop-opening-time-adjusted range)
            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);

            var storeId = _tenantService.GetCurrentStoreId();
            var isAllOrderType = string.IsNullOrEmpty(orderType) || string.Equals(orderType, "All", StringComparison.OrdinalIgnoreCase);

            // Build order type filter from KotHeaders if orderType is specified
            HashSet<int>? orderTypeSalesIds = null;
            if (!isAllOrderType)
            {
                var kotQuery = from k in _db.KotHeaders
                               where k.StoreId == storeId && k.SalesHeaderId != null
                               join ot in _db.OrderTypes on k.OrderTypeId equals ot.Id into otJoin
                               from ot in otJoin.DefaultIfEmpty()
                               where ot != null && ot.Name == orderType
                               select k.SalesHeaderId!.Value;

                orderTypeSalesIds = (await kotQuery.Distinct().ToListAsync()).ToHashSet();
            }

            // Query sales
            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(s => s.PaymentDetails)
                .Include(s => s.SalesItems)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate)
                .Where(s => effectiveBranchId == null || s.BranchId == effectiveBranchId);

            // Filter by customer if provided
            if (customerId.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.CustomerId == customerId.Value);
            }

            // Filter by vendor (POS sales made to a vendor) if provided
            if (vendorId.HasValue && vendorId.Value > 0)
            {
                salesQuery = salesQuery.Where(s => s.VendorId == vendorId.Value);
            }

            // Filter by saleType if provided
            if (!string.IsNullOrEmpty(saleType))
            {
                var normalizedSaleType = saleType.ToLower();
                if (normalizedSaleType == "all")
                {
                    // "all" = both sale and localsale, no extra filter needed
                }
                else
                {
                    salesQuery = salesQuery.Where(s => s.SaleType == normalizedSaleType);
                }
            }

            // Filter by MOP at query level where possible
            if (!isAllMop)
            {
                if (string.Equals(mop, "Split Payment", StringComparison.OrdinalIgnoreCase))
                {
                    salesQuery = salesQuery.Where(s => s.PaymentMethod == PaymentMethodOther || s.PaymentMethod == PaymentMethodSplitPayment);
                }
                else
                {
                    salesQuery = salesQuery.Where(s => s.PaymentMethod == mop);
                }
            }

            var sales = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .ToListAsync();

            // Filter by orderType if specified
            if (orderTypeSalesIds != null)
            {
                sales = sales.Where(s => orderTypeSalesIds.Contains(s.Id)).ToList();
            }

            // Query sales returns
            var salesReturnsQuery = _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(sr => sr.ReturnDate >= startDate && sr.ReturnDate <= endDate)
                .Where(sr => effectiveBranchId == null || sr.BranchId == effectiveBranchId);

            if (customerId.HasValue)
            {
                salesReturnsQuery = salesReturnsQuery.Where(sr => sr.CustomerId == customerId.Value);
            }

            // Vendor filter: returns don't store the vendor, so match returns of that vendor's invoices
            if (vendorId.HasValue && vendorId.Value > 0)
            {
                salesReturnsQuery = salesReturnsQuery.Where(sr => sr.InvoiceId != null
                    && _db.SalesHeaders.Any(s => s.Id == sr.InvoiceId && s.VendorId == vendorId.Value));
            }

            // Filter sales returns by MOP
            if (!isAllMop)
            {
                if (string.Equals(mop, "Cash", StringComparison.OrdinalIgnoreCase))
                    salesReturnsQuery = salesReturnsQuery.Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.CashRefund);
                else if (string.Equals(mop, "Card", StringComparison.OrdinalIgnoreCase))
                    salesReturnsQuery = salesReturnsQuery.Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.BankTransfer);
                else if (string.Equals(mop, "UPI", StringComparison.OrdinalIgnoreCase))
                    salesReturnsQuery = salesReturnsQuery.Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.UpiRefund);
                else if (string.Equals(mop, "Credit", StringComparison.OrdinalIgnoreCase))
                    salesReturnsQuery = salesReturnsQuery.Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.CreditNote);
                else if (string.Equals(mop, "Split Payment", StringComparison.OrdinalIgnoreCase))
                    salesReturnsQuery = salesReturnsQuery.Where(sr => false);
            }

            var salesReturns = await salesReturnsQuery
                .OrderBy(sr => sr.ReturnDate)
                .ThenBy(sr => sr.Id)
                .ToListAsync();

            // Get customer details
            var customerIdsFromSales = sales.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value);
            var customerIdsFromReturns = salesReturns.Where(sr => sr.CustomerId.HasValue).Select(sr => sr.CustomerId!.Value);
            var allCustomerIds = customerIdsFromSales.Union(customerIdsFromReturns).Distinct().ToList();
            
            var customers = await _db.Customers
                .Where(c => allCustomerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.MobileNumber, c.GSTIN })
                .ToDictionaryAsync(c => c.Id);

            // For KOT-originated sales without a CustomerId, get customer name from KotHeader
            var salesIdsWithoutCustomer = sales.Where(s => !s.CustomerId.HasValue).Select(s => s.Id).ToList();
            var kotCustomerNames = salesIdsWithoutCustomer.Count > 0
                ? await _db.KotHeaders
                    .Where(k => k.SalesHeaderId.HasValue && salesIdsWithoutCustomer.Contains(k.SalesHeaderId.Value))
                    .Select(k => new { k.SalesHeaderId, k.CustomerName })
                    .GroupBy(k => k.SalesHeaderId!.Value)
                    .ToDictionaryAsync(g => g.Key, g => g.First().CustomerName)
                : new Dictionary<int, string>();

            // Vendor details for POS sales made to a vendor
            var saleVendors = await GetVendorPartiesAsync(sales.Select(s => s.VendorId));

            var transactions = new List<DayBookTransactionDto>();
            int rowNumber = 1;

            // Process Sales
            foreach (var sale in sales)
            {
                var customerInfo = sale.CustomerId.HasValue && customers.TryGetValue(sale.CustomerId.Value, out var cust) 
                    ? cust 
                    : null;

                // Fall back to KOT customer name if no customer record
                var vendorInfo = VendorOf(saleVendors, sale.VendorId);
                var partyName = customerInfo?.Name
                    ?? vendorInfo?.Name
                    ?? (kotCustomerNames.TryGetValue(sale.Id, out var kotCustName) && !string.IsNullOrWhiteSpace(kotCustName) ? kotCustName : "Walk-in Customer");

                // Calculate payment method amounts
                decimal cashAmount = 0;
                decimal cardAmount = 0;
                decimal upiAmount = 0;
                decimal creditAmount = 0;

                if (sale.PaymentMethod?.Equals("Cash", StringComparison.OrdinalIgnoreCase) == true)
                {
                    cashAmount = sale.Total ?? 0;
                }
                else if (sale.PaymentMethod?.Equals("Card", StringComparison.OrdinalIgnoreCase) == true)
                {
                    cardAmount = sale.Total ?? 0;
                }
                else if (sale.PaymentMethod?.Equals("UPI", StringComparison.OrdinalIgnoreCase) == true)
                {
                    upiAmount = sale.Total ?? 0;
                }
                else if (sale.PaymentMethod?.Equals("Credit", StringComparison.OrdinalIgnoreCase) == true)
                {
                    creditAmount = sale.Total ?? 0;
                }
                else if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails != null)
                {
                    // Split payment - get amounts from PaymentDetails
                    foreach (var pd in sale.PaymentDetails)
                    {
                        if (pd.PaymentMethod.Equals("Cash", StringComparison.OrdinalIgnoreCase))
                            cashAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase))
                            cardAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("UPI", StringComparison.OrdinalIgnoreCase))
                            upiAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase))
                            creditAmount += pd.Amount;
                    }
                }

                // Calculate item-level discounts from SalesItems
                decimal itemLevelDiscount = 0;
                if (sale.SalesItems != null)
                {
                    foreach (var item in sale.SalesItems)
                    {
                        if (item.DiscountPercent > 0)
                        {
                            var baseAmount = item.Quantity * item.Rate;
                            if (item.GstType == "Inclusive" && item.TaxPercent > 0)
                            {
                                baseAmount = Math.Round(baseAmount / (1 + item.TaxPercent / 100m), 2);
                            }
                            itemLevelDiscount += Math.Round(baseAmount * (item.DiscountPercent / 100m), 2);
                        }
                    }
                }
                var totalDiscount = sale.Discount + itemLevelDiscount;
                var grossAmount = (sale.Subtotal ?? (sale.Total ?? 0)) + itemLevelDiscount;
                var taxAmount = sale.Tax ?? 0;
                var taxableAmount = grossAmount - totalDiscount;

                var saleDate = sale.BillDates ?? sale.InvoiceDate ?? sale.CreatedAt;
                transactions.Add(new DayBookTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = saleDate,
                    InvoiceTime = saleDate.ToString("hh:mm tt"),
                    InvoiceType = sale.SaleType == "localsale" ? "Local Sale" : InvoiceTypeSales,
                    InvoiceNo = sale.BillNo ?? sale.InvoiceNumber ?? "",
                    MOP = sale.PaymentMethod ?? PaymentMethodCash,
                    Party = partyName,
                    GSTIN = customerInfo?.GSTIN ?? vendorInfo?.GstNumber ?? "",
                    TaxType = sale.TaxType ?? "IGST",
                    ContactNo = customerInfo?.MobileNumber ?? vendorInfo?.MobileNumber ?? "",
                    GrossAmount = grossAmount,
                    Discount = totalDiscount,
                    TaxableAmount = taxableAmount,
                    Exempted = 0,
                    TaxAmount = taxAmount,
                    RoundOff = sale.RoundOff,
                    CashDiscount = sale.CashDiscount,
                    CashAmount = cashAmount,
                    CardAmount = cardAmount,
                    UpiAmount = upiAmount,
                    CreditAmount = creditAmount,
                    BillAmount = sale.Total ?? 0
                });
            }

            // Process Sales Returns (negative amounts)
            foreach (var sr in salesReturns)
            {
                var customerInfo = sr.CustomerId.HasValue && customers.TryGetValue(sr.CustomerId.Value, out var cust) 
                    ? cust 
                    : null;

                // Calculate refund method amounts (negative for returns)
                decimal cashAmount = 0;
                decimal cardAmount = 0;
                decimal upiAmount = 0;
                decimal creditAmount = 0;

                var returnAmount = sr.TotalAmount;

                // Based on refund method
                if (sr.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                {
                    cashAmount = -returnAmount;
                }
                else if (sr.RefundMethod == Domain.Enums.RefundMethod.BankTransfer)
                {
                    cardAmount = -returnAmount; // Bank transfer shown as card/bank
                }
                else if (sr.RefundMethod == Domain.Enums.RefundMethod.CreditNote)
                {
                    creditAmount = -returnAmount;
                }
                else if (sr.RefundMethod == Domain.Enums.RefundMethod.UpiRefund)
                {
                    upiAmount = -returnAmount;
                }

                var taxAmount = sr.CgstAmount + sr.SgstAmount + sr.IgstAmount;
                var grossAmount = sr.TaxableAmount + taxAmount + sr.Discount;

                transactions.Add(new DayBookTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = sr.ReturnDate,
                    InvoiceTime = sr.ReturnDate.ToString("hh:mm tt"),
                    InvoiceType = InvoiceTypeSalesReturn,
                    InvoiceNo = sr.ReturnNumber ?? "",
                    MOP = sr.RefundMethod.ToString(),
                    Party = customerInfo?.Name ?? "Walk-in Customer",
                    GSTIN = customerInfo?.GSTIN ?? "",
                    TaxType = sr.TaxType ?? "",
                    ContactNo = customerInfo?.MobileNumber ?? "",
                    GrossAmount = -grossAmount,
                    Discount = -sr.Discount,
                    TaxableAmount = -sr.TaxableAmount,
                    Exempted = 0,
                    TaxAmount = -taxAmount,
                    RoundOff = -sr.RoundOff,
                    CashDiscount = 0,
                    CashAmount = cashAmount,
                    CardAmount = cardAmount,
                    UpiAmount = upiAmount,
                    CreditAmount = creditAmount,
                    BillAmount = -returnAmount
                });
            }

            // Room Payments
            var dayBookStoreId = _tenantService.GetCurrentStoreId();
            var roomPaymentsQuery = _db.GuestCheckInPayments
                .Include(p => p.GuestCheckIn)
                .Where(p => p.GuestCheckIn != null
                    && p.GuestCheckIn.StoreId == dayBookStoreId
                    && (!effectiveBranchId.HasValue || p.GuestCheckIn.BranchId == effectiveBranchId)
                    && p.PaidAt >= startDate
                    && p.PaidAt <= endDate);

            if (!isAllMop)
            {
                if (string.Equals(mop, "Split Payment", StringComparison.OrdinalIgnoreCase))
                    roomPaymentsQuery = roomPaymentsQuery.Where(p => false); // Room payments don't have split payments
                else
                    roomPaymentsQuery = roomPaymentsQuery.Where(p => p.PaymentMethod == mop);
            }

            var roomPayments = await roomPaymentsQuery.ToListAsync();

            foreach (var rp in roomPayments)
            {
                var rpCash = rp.PaymentMethod.Equals("Cash", StringComparison.OrdinalIgnoreCase) ? rp.Amount : 0;
                var rpCard = rp.PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase) ? rp.Amount : 0;
                var rpUpi = rp.PaymentMethod.Equals("UPI", StringComparison.OrdinalIgnoreCase) ? rp.Amount : 0;

                transactions.Add(new DayBookTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = rp.PaidAt,
                    InvoiceTime = rp.PaidAt.ToString("hh:mm tt"),
                    InvoiceType = "RoomPayment",
                    InvoiceNo = rp.GuestCheckIn?.CheckInNo ?? "",
                    MOP = rp.PaymentMethod,
                    Party = rp.GuestCheckIn?.GuestName ?? "",
                    GSTIN = "",
                    TaxType = "",
                    ContactNo = rp.GuestCheckIn?.GuestPhone ?? "",
                    GrossAmount = rp.Amount,
                    Discount = 0,
                    TaxableAmount = rp.Amount,
                    Exempted = 0,
                    TaxAmount = 0,
                    RoundOff = 0,
                    CashDiscount = 0,
                    CashAmount = rpCash,
                    CardAmount = rpCard,
                    UpiAmount = rpUpi,
                    CreditAmount = 0,
                    BillAmount = rp.Amount
                });
            }

            // Sort all transactions by date (latest first)
            transactions = transactions.OrderByDescending(t => t.InvoiceDate).ThenByDescending(t => t.No).ToList();
            
            // Re-number after sorting
            for (int i = 0; i < transactions.Count; i++)
            {
                transactions[i].No = i + 1;
            }

            // Calculate totals
            var summary = new DayBookSummaryDto
            {
                TotalGrossAmount = transactions.Sum(t => t.GrossAmount),
                TotalDiscount = transactions.Sum(t => t.Discount),
                TotalTaxableAmount = transactions.Sum(t => t.TaxableAmount),
                TotalExempted = transactions.Sum(t => t.Exempted),
                TotalTaxAmount = transactions.Sum(t => t.TaxAmount),
                TotalRoundOff = transactions.Sum(t => t.RoundOff),
                TotalCashDiscount = transactions.Sum(t => t.CashDiscount),
                TotalCashAmount = transactions.Sum(t => t.CashAmount),
                TotalCardAmount = transactions.Sum(t => t.CardAmount),
                TotalUpiAmount = transactions.Sum(t => t.UpiAmount),
                TotalCreditAmount = transactions.Sum(t => t.CreditAmount),
                TotalBillAmount = transactions.Sum(t => t.BillAmount),
                TotalSales = transactions.Count(t => t.InvoiceType == InvoiceTypeSales),
                TotalReturns = transactions.Count(t => t.InvoiceType == InvoiceTypeSalesReturn),
                TotalTransactions = transactions.Count,
                TotalRoomPayments = transactions.Count(t => t.InvoiceType == "RoomPayment"),
                TotalRoomAmount = transactions.Where(t => t.InvoiceType == "RoomPayment").Sum(t => t.BillAmount)
            };

            return Ok(new DayBookResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                Summary = summary,
                Transactions = transactions
            });
        }

        /// <summary>
        /// Get Order Type Wise Day Book report - sales filtered by order type (Dine In, Takeaway, etc.)
        /// </summary>
        [HttpGet("OrderTypeWiseDayBook")]
        public async Task<ActionResult<OrderTypeWiseDayBookResponse>> GetOrderTypeWiseDayBook(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] string orderType = "All")
        {
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;
            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);
            var storeId = _tenantService.GetCurrentStoreId();
            var isAll = string.Equals(orderType, "All", StringComparison.OrdinalIgnoreCase);

            // Build mapping of SalesHeaderId -> OrderTypeName from KotHeaders
            var kotQuery = from k in _db.KotHeaders
                           where k.StoreId == storeId && k.SalesHeaderId != null
                           join ot in _db.OrderTypes on k.OrderTypeId equals ot.Id into otJoin
                           from ot in otJoin.DefaultIfEmpty()
                           select new { k.SalesHeaderId, OrderTypeName = ot != null ? ot.Name : "Unknown" };

            if (!isAll)
            {
                kotQuery = kotQuery.Where(x => x.OrderTypeName == orderType);
            }

            var kotOrderTypes = await kotQuery
                .GroupBy(x => x.SalesHeaderId!.Value)
                .Select(g => new { SalesHeaderId = g.Key, OrderTypeName = g.First().OrderTypeName })
                .ToDictionaryAsync(x => x.SalesHeaderId, x => x.OrderTypeName);

            // Query sales
            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(s => s.PaymentDetails)
                .Include(s => s.SalesItems)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate)
                .Where(s => effectiveBranchId == null || s.BranchId == effectiveBranchId);

            var allSales = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .ToListAsync();

            // Filter sales by order type
            var sales = isAll
                ? allSales
                : allSales.Where(s => kotOrderTypes.ContainsKey(s.Id)).ToList();

            // Get customer details
            var customerIdsFromSales = sales.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIdsFromSales.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.MobileNumber, c.GSTIN })
                .ToDictionaryAsync(c => c.Id);

            // KOT customer names for sales without CustomerId
            var salesIdsWithoutCustomer = sales.Where(s => !s.CustomerId.HasValue).Select(s => s.Id).ToList();
            var kotCustomerNames = salesIdsWithoutCustomer.Count > 0
                ? await _db.KotHeaders
                    .Where(k => k.SalesHeaderId.HasValue && salesIdsWithoutCustomer.Contains(k.SalesHeaderId.Value))
                    .Select(k => new { k.SalesHeaderId, k.CustomerName })
                    .GroupBy(k => k.SalesHeaderId!.Value)
                    .ToDictionaryAsync(g => g.Key, g => g.First().CustomerName)
                : new Dictionary<int, string>();

            // Vendor details for POS sales made to a vendor
            var saleVendors = await GetVendorPartiesAsync(sales.Select(s => s.VendorId));

            // If "All", also get order type names for display
            if (isAll)
            {
                var missingSalesIds = sales.Select(s => s.Id).Where(id => !kotOrderTypes.ContainsKey(id)).ToList();
                if (missingSalesIds.Count > 0)
                {
                    var extraKot = await (from k in _db.KotHeaders
                                          where k.StoreId == storeId && k.SalesHeaderId != null
                                                && missingSalesIds.Contains(k.SalesHeaderId!.Value)
                                          join ot in _db.OrderTypes on k.OrderTypeId equals ot.Id into otJoin
                                          from ot in otJoin.DefaultIfEmpty()
                                          select new { k.SalesHeaderId, OrderTypeName = ot != null ? ot.Name : "Unknown" })
                                         .GroupBy(x => x.SalesHeaderId!.Value)
                                         .Select(g => new { SalesHeaderId = g.Key, OrderTypeName = g.First().OrderTypeName })
                                         .ToListAsync();
                    foreach (var item in extraKot)
                        kotOrderTypes.TryAdd(item.SalesHeaderId, item.OrderTypeName);
                }
            }

            var transactions = new List<OrderTypeWiseDayBookTransactionDto>();
            int rowNumber = 1;

            foreach (var sale in sales)
            {
                var customerInfo = sale.CustomerId.HasValue && customers.TryGetValue(sale.CustomerId.Value, out var cust)
                    ? cust
                    : null;

                var vendorInfo = VendorOf(saleVendors, sale.VendorId);
                var partyName = customerInfo?.Name
                    ?? vendorInfo?.Name
                    ?? (kotCustomerNames.TryGetValue(sale.Id, out var kotCustName) && !string.IsNullOrWhiteSpace(kotCustName) ? kotCustName : "Walk-in Customer");

                decimal cashAmount = 0, cardAmount = 0, upiAmount = 0, creditAmount = 0;

                if (sale.PaymentMethod?.Equals("Cash", StringComparison.OrdinalIgnoreCase) == true)
                    cashAmount = sale.Total ?? 0;
                else if (sale.PaymentMethod?.Equals("Card", StringComparison.OrdinalIgnoreCase) == true)
                    cardAmount = sale.Total ?? 0;
                else if (sale.PaymentMethod?.Equals("UPI", StringComparison.OrdinalIgnoreCase) == true)
                    upiAmount = sale.Total ?? 0;
                else if (sale.PaymentMethod?.Equals("Credit", StringComparison.OrdinalIgnoreCase) == true)
                    creditAmount = sale.Total ?? 0;
                else if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails != null)
                {
                    foreach (var pd in sale.PaymentDetails)
                    {
                        if (pd.PaymentMethod.Equals("Cash", StringComparison.OrdinalIgnoreCase))
                            cashAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase))
                            cardAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("UPI", StringComparison.OrdinalIgnoreCase))
                            upiAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase))
                            creditAmount += pd.Amount;
                    }
                }

                decimal itemLevelDiscount = 0;
                if (sale.SalesItems != null)
                {
                    foreach (var item in sale.SalesItems)
                    {
                        if (item.DiscountPercent > 0)
                        {
                            var baseAmount = item.Quantity * item.Rate;
                            if (item.GstType == "Inclusive" && item.TaxPercent > 0)
                                baseAmount = Math.Round(baseAmount / (1 + item.TaxPercent / 100m), 2);
                            itemLevelDiscount += Math.Round(baseAmount * (item.DiscountPercent / 100m), 2);
                        }
                    }
                }
                var totalDiscount = sale.Discount + itemLevelDiscount;
                var grossAmount = (sale.Subtotal ?? (sale.Total ?? 0)) + itemLevelDiscount;
                var taxAmount = sale.Tax ?? 0;
                var taxableAmount = grossAmount - totalDiscount;
                var saleDate = sale.BillDates ?? sale.InvoiceDate ?? sale.CreatedAt;

                kotOrderTypes.TryGetValue(sale.Id, out var saleOrderType);

                transactions.Add(new OrderTypeWiseDayBookTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = saleDate,
                    InvoiceTime = saleDate.ToString("hh:mm tt"),
                    InvoiceType = sale.SaleType == "localsale" ? "Local Sale" : InvoiceTypeSales,
                    InvoiceNo = sale.BillNo ?? sale.InvoiceNumber ?? "",
                    OrderType = saleOrderType ?? "",
                    MOP = sale.PaymentMethod ?? PaymentMethodCash,
                    Party = partyName,
                    GSTIN = customerInfo?.GSTIN ?? vendorInfo?.GstNumber ?? "",
                    TaxType = sale.TaxType ?? "IGST",
                    ContactNo = customerInfo?.MobileNumber ?? vendorInfo?.MobileNumber ?? "",
                    GrossAmount = grossAmount,
                    Discount = totalDiscount,
                    TaxableAmount = taxableAmount,
                    Exempted = 0,
                    TaxAmount = taxAmount,
                    RoundOff = sale.RoundOff,
                    CashDiscount = sale.CashDiscount,
                    CashAmount = cashAmount,
                    CardAmount = cardAmount,
                    UpiAmount = upiAmount,
                    CreditAmount = creditAmount,
                    BillAmount = sale.Total ?? 0
                });
            }

            // Sales Returns
            var salesReturnsQuery = _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(sr => sr.ReturnDate >= startDate && sr.ReturnDate <= endDate)
                .Where(sr => effectiveBranchId == null || sr.BranchId == effectiveBranchId);

            if (!isAll)
            {
                // Only include returns for sales that matched the order type
                var matchedSalesIds = kotOrderTypes.Keys.ToList();
                salesReturnsQuery = salesReturnsQuery.Where(sr => sr.InvoiceId.HasValue && matchedSalesIds.Contains(sr.InvoiceId.Value));
            }

            var salesReturns = await salesReturnsQuery
                .OrderBy(sr => sr.ReturnDate)
                .ThenBy(sr => sr.Id)
                .ToListAsync();

            // Get customer info for returns
            var returnCustomerIds = salesReturns.Where(sr => sr.CustomerId.HasValue).Select(sr => sr.CustomerId!.Value)
                .Where(id => !customers.ContainsKey(id)).Distinct().ToList();
            if (returnCustomerIds.Count > 0)
            {
                var extraCustomers = await _db.Customers
                    .Where(c => returnCustomerIds.Contains(c.Id))
                    .Select(c => new { c.Id, c.Name, c.MobileNumber, c.GSTIN })
                    .ToListAsync();
                foreach (var c in extraCustomers)
                    customers.TryAdd(c.Id, c);
            }

            // Get order type for returns via their original invoice's KOT
            var returnInvoiceIds = salesReturns.Where(sr => sr.InvoiceId.HasValue).Select(sr => sr.InvoiceId!.Value)
                .Where(id => !kotOrderTypes.ContainsKey(id)).Distinct().ToList();
            if (returnInvoiceIds.Count > 0)
            {
                var returnKot = await (from k in _db.KotHeaders
                                       where k.StoreId == storeId && k.SalesHeaderId != null
                                             && returnInvoiceIds.Contains(k.SalesHeaderId!.Value)
                                       join ot in _db.OrderTypes on k.OrderTypeId equals ot.Id into otJoin
                                       from ot in otJoin.DefaultIfEmpty()
                                       select new { k.SalesHeaderId, OrderTypeName = ot != null ? ot.Name : "Unknown" })
                                      .GroupBy(x => x.SalesHeaderId!.Value)
                                      .Select(g => new { SalesHeaderId = g.Key, OrderTypeName = g.First().OrderTypeName })
                                      .ToListAsync();
                foreach (var item in returnKot)
                    kotOrderTypes.TryAdd(item.SalesHeaderId, item.OrderTypeName);
            }

            foreach (var sr in salesReturns)
            {
                var customerInfo = sr.CustomerId.HasValue && customers.TryGetValue(sr.CustomerId.Value, out var cust)
                    ? cust
                    : null;

                decimal cashAmount = 0, cardAmount = 0, upiAmount = 0, creditAmount = 0;
                var returnAmount = sr.TotalAmount;

                if (sr.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                    cashAmount = -returnAmount;
                else if (sr.RefundMethod == Domain.Enums.RefundMethod.BankTransfer)
                    cardAmount = -returnAmount;
                else if (sr.RefundMethod == Domain.Enums.RefundMethod.CreditNote)
                    creditAmount = -returnAmount;
                else if (sr.RefundMethod == Domain.Enums.RefundMethod.UpiRefund)
                    upiAmount = -returnAmount;

                var taxAmount = sr.CgstAmount + sr.SgstAmount + sr.IgstAmount;
                var grossAmount = sr.TaxableAmount + taxAmount + sr.Discount;
                kotOrderTypes.TryGetValue(sr.InvoiceId ?? 0, out var returnOrderType);

                transactions.Add(new OrderTypeWiseDayBookTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = sr.ReturnDate,
                    InvoiceTime = sr.ReturnDate.ToString("hh:mm tt"),
                    InvoiceType = InvoiceTypeSalesReturn,
                    InvoiceNo = sr.ReturnNumber ?? "",
                    OrderType = returnOrderType ?? "",
                    MOP = sr.RefundMethod.ToString(),
                    Party = customerInfo?.Name ?? "Walk-in Customer",
                    GSTIN = customerInfo?.GSTIN ?? "",
                    TaxType = sr.TaxType ?? "",
                    ContactNo = customerInfo?.MobileNumber ?? "",
                    GrossAmount = -grossAmount,
                    Discount = -sr.Discount,
                    TaxableAmount = -sr.TaxableAmount,
                    Exempted = 0,
                    TaxAmount = -taxAmount,
                    RoundOff = -sr.RoundOff,
                    CashDiscount = 0,
                    CashAmount = cashAmount,
                    CardAmount = cardAmount,
                    UpiAmount = upiAmount,
                    CreditAmount = creditAmount,
                    BillAmount = -returnAmount
                });
            }

            // Sort and re-number
            transactions = transactions.OrderByDescending(t => t.InvoiceDate).ThenByDescending(t => t.No).ToList();
            for (int i = 0; i < transactions.Count; i++)
                transactions[i].No = i + 1;

            var summary = new DayBookSummaryDto
            {
                TotalGrossAmount = transactions.Sum(t => t.GrossAmount),
                TotalDiscount = transactions.Sum(t => t.Discount),
                TotalTaxableAmount = transactions.Sum(t => t.TaxableAmount),
                TotalExempted = transactions.Sum(t => t.Exempted),
                TotalTaxAmount = transactions.Sum(t => t.TaxAmount),
                TotalRoundOff = transactions.Sum(t => t.RoundOff),
                TotalCashDiscount = transactions.Sum(t => t.CashDiscount),
                TotalCashAmount = transactions.Sum(t => t.CashAmount),
                TotalCardAmount = transactions.Sum(t => t.CardAmount),
                TotalUpiAmount = transactions.Sum(t => t.UpiAmount),
                TotalCreditAmount = transactions.Sum(t => t.CreditAmount),
                TotalBillAmount = transactions.Sum(t => t.BillAmount),
                TotalSales = transactions.Count(t => t.InvoiceType == InvoiceTypeSales || t.InvoiceType == "Local Sale"),
                TotalReturns = transactions.Count(t => t.InvoiceType == InvoiceTypeSalesReturn),
                TotalTransactions = transactions.Count,
                TotalRoomPayments = 0,
                TotalRoomAmount = 0
            };

            return Ok(new OrderTypeWiseDayBookResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                OrderType = orderType,
                Summary = summary,
                Transactions = transactions
            });
        }

        [HttpGet("StaffActivityReport")]
        public async Task<ActionResult<StaffActivityReportResponse>> GetStaffActivityReport(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId)
        {
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = (fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date).Date;
            var endDate = (toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date).Date.AddDays(1).AddTicks(-1);

            var storeId = _tenantService.GetCurrentStoreId();

            var query = _db.UserActivityLogs
                .Include(l => l.User)
                .AsNoTracking()
                .Where(l => l.Timestamp >= startDate && l.Timestamp <= endDate);

            if (storeId.HasValue)
                query = query.Where(l => l.StoreId == storeId.Value || l.StoreId == null);

            if (effectiveBranchId.HasValue)
                query = query.Where(l => l.BranchId == effectiveBranchId || l.BranchId == null);

            var logs = await query
                .OrderByDescending(l => l.Timestamp)
                .Select(l => new StaffActivityItemDto
                {
                    Id = l.Id,
                    Date = l.Timestamp,
                    UserId = l.UserId,
                    Name = l.User != null ? l.User.FullName ?? l.User.UserName ?? "" : "",
                    Action = l.Action,
                    Description = l.Description ?? "",
                    EntityType = l.EntityType ?? "",
                    EntityId = l.EntityId ?? ""
                })
                .ToListAsync();

            var userIds = logs.Select(l => l.UserId).Distinct().ToList();
            var userRoles = await _db.UserRoles
                .Where(ur => userIds.Contains(ur.UserId))
                .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
                .GroupBy(x => x.UserId)
                .ToDictionaryAsync(g => g.Key, g => g.First().Name ?? "");

            foreach (var log in logs)
            {
                log.Role = userRoles.GetValueOrDefault(log.UserId, "");
            }

            return Ok(new StaffActivityReportResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                TotalActivities = logs.Count,
                Activities = logs
            });
        }

        [HttpGet("InvoiceBasedStaffActivityReport")]
        public async Task<ActionResult<InvoiceBasedStaffActivityReportResponse>> GetInvoiceBasedStaffActivityReport(
            [FromQuery] string invoiceNo)
        {
            if (string.IsNullOrWhiteSpace(invoiceNo))
                return BadRequest("invoiceNo is required.");

            invoiceNo = invoiceNo.Trim();

            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();

            var query = _db.UserActivityLogs
                .Include(l => l.User)
                .AsNoTracking()
                .Where(l => l.EntityId == invoiceNo);

            if (storeId.HasValue)
                query = query.Where(l => l.StoreId == storeId.Value || l.StoreId == null);

            if (branchId.HasValue)
                query = query.Where(l => l.BranchId == branchId.Value || l.BranchId == null);

            var logs = await query
                .OrderBy(l => l.Timestamp)
                .Select(l => new InvoiceBasedStaffActivityItemDto
                {
                    Id = l.Id,
                    Date = l.Timestamp,
                    UserId = l.UserId,
                    Name = l.User != null ? l.User.FullName ?? l.User.UserName ?? "" : "",
                    Action = l.Action,
                    Description = l.Description ?? "",
                    Changes = l.Changes ?? "",
                    InvoiceAmountBefore = l.AmountBefore,
                    InvoiceAmountAfter = l.AmountAfter
                })
                .ToListAsync();

            var userIds = logs.Select(l => l.UserId).Distinct().ToList();
            var userRoles = await _db.UserRoles
                .Where(ur => userIds.Contains(ur.UserId))
                .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
                .GroupBy(x => x.UserId)
                .ToDictionaryAsync(g => g.Key, g => g.First().Name ?? "");

            foreach (var log in logs)
            {
                log.Role = userRoles.GetValueOrDefault(log.UserId, "");
            }

            return Ok(new InvoiceBasedStaffActivityReportResponse
            {
                InvoiceNo = invoiceNo,
                TotalActivities = logs.Count,
                Activities = logs
            });
        }

        [HttpGet("SalesmanSummaryReport")]
        public async Task<ActionResult<SalesmanSummaryReportResponse>> GetSalesmanSummaryReport(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId)
        {
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);

            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(s => s.SalesItems)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate)
                .Where(s => effectiveBranchId == null || s.BranchId == effectiveBranchId)
                .Where(s => s.StaffId != null || s.SalesItems.Any(i => i.StaffId != null));

            var salesList = await salesQuery.ToListAsync();

            // Aggregate per salesman. Salesmen are attributed per-item (current) or per-invoice (legacy).
            var accumulator = new Dictionary<string, (int Count, decimal Amount)>();
            void Accumulate(string staffId, decimal amount)
            {
                var current = accumulator.TryGetValue(staffId, out var existing) ? existing : (0, 0m);
                accumulator[staffId] = (current.Item1 + 1, current.Item2 + amount);
            }

            foreach (var s in salesList)
            {
                var total = s.Total ?? 0;
                var hasItemLevel = s.SalesItems != null && s.SalesItems.Any(i => !string.IsNullOrEmpty(i.StaffId));
                if (hasItemLevel)
                {
                    var allItemsTotal = s.SalesItems!.Sum(i => i.Amount);
                    foreach (var g in s.SalesItems!.Where(i => !string.IsNullOrEmpty(i.StaffId)).GroupBy(i => i.StaffId!))
                    {
                        var matchingItemsTotal = g.Sum(i => i.Amount);
                        var share = allItemsTotal != 0 ? matchingItemsTotal / allItemsTotal : 0m;
                        Accumulate(g.Key, Math.Round(total * share, 2));
                    }
                }
                else if (!string.IsNullOrEmpty(s.StaffId))
                {
                    Accumulate(s.StaffId, total);
                }
            }

            var sales = accumulator
                .Select(kvp => new
                {
                    SalesmanId = kvp.Key,
                    TotalSalesCount = kvp.Value.Count,
                    TotalSalesAmount = kvp.Value.Amount
                })
                .ToList();

            var salesmanIds = sales.Select(s => s.SalesmanId).ToList();
            var users = await _db.Users
                .Where(u => salesmanIds.Contains(u.Id))
                .Select(u => new { u.Id, Name = u.FullName ?? u.UserName, u.IncentivePercentage })
                .ToDictionaryAsync(u => u.Id);

            var items = sales.Select(s =>
            {
                var user = users.GetValueOrDefault(s.SalesmanId);
                var incentivePct = user?.IncentivePercentage ?? 0;
                return new SalesmanSummaryItemDto
                {
                    SalesmanId = s.SalesmanId,
                    SalesmanName = user?.Name ?? "",
                    IncentivePercentage = incentivePct,
                    TotalSalesCount = s.TotalSalesCount,
                    TotalSalesAmount = s.TotalSalesAmount,
                    TotalIncentiveAmount = incentivePct > 0
                        ? Math.Round(s.TotalSalesAmount * incentivePct / 100m, 2)
                        : 0m
                };
            }).OrderBy(x => x.SalesmanName).ToList();

            return Ok(new SalesmanSummaryReportResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                Salesmen = items
            });
        }

        [HttpGet("SalesmanSalesReport")]
        public async Task<ActionResult<SalesmanSalesReportResponse>> GetSalesmanSalesReport(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] string? salesmanId)
        {
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);

            var storeId = _tenantService.GetCurrentStoreId();

            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(s => s.PaymentDetails)
                .Include(s => s.SalesItems)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate)
                .Where(s => effectiveBranchId == null || s.BranchId == effectiveBranchId);

            if (!string.IsNullOrEmpty(salesmanId))
            {
                // Salesman may be attributed at the invoice level (legacy) or per-item (current).
                salesQuery = salesQuery.Where(s => s.StaffId == salesmanId
                                                || s.SalesItems.Any(i => i.StaffId == salesmanId));
            }

            var sales = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .ToListAsync();

            // Get customer details
            var customerIds = sales.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.MobileNumber, c.GSTIN })
                .ToDictionaryAsync(c => c.Id);

            // KOT customer names for sales without CustomerId
            var salesIdsWithoutCustomer = sales.Where(s => !s.CustomerId.HasValue).Select(s => s.Id).ToList();
            var kotCustomerNames = salesIdsWithoutCustomer.Count > 0
                ? await _db.KotHeaders
                    .Where(k => k.SalesHeaderId.HasValue && salesIdsWithoutCustomer.Contains(k.SalesHeaderId.Value))
                    .Select(k => new { k.SalesHeaderId, k.CustomerName })
                    .GroupBy(k => k.SalesHeaderId!.Value)
                    .ToDictionaryAsync(g => g.Key, g => g.First().CustomerName)
                : new Dictionary<int, string>();

            // Vendor details for POS sales made to a vendor
            var saleVendors = await GetVendorPartiesAsync(sales.Select(s => s.VendorId));

            // Get salesman name and incentive percentage
            string salesmanName = "";
            decimal incentivePercentage = 0;
            if (!string.IsNullOrEmpty(salesmanId))
            {
                var user = await _db.Users.Where(u => u.Id == salesmanId).Select(u => new { Name = u.FullName ?? u.UserName, u.IncentivePercentage }).FirstOrDefaultAsync();
                salesmanName = user?.Name ?? "";
                incentivePercentage = user?.IncentivePercentage ?? 0;
            }

            var transactions = new List<DayBookTransactionDto>();
            int rowNumber = 1;

            foreach (var sale in sales)
            {
                var customerInfo = sale.CustomerId.HasValue && customers.TryGetValue(sale.CustomerId.Value, out var cust)
                    ? cust
                    : null;

                var vendorInfo = VendorOf(saleVendors, sale.VendorId);
                var partyName = customerInfo?.Name
                    ?? vendorInfo?.Name
                    ?? (kotCustomerNames.TryGetValue(sale.Id, out var kotCustName) && !string.IsNullOrWhiteSpace(kotCustName) ? kotCustName : "Walk-in Customer");

                decimal cashAmount = 0, cardAmount = 0, upiAmount = 0, creditAmount = 0;

                if (sale.PaymentMethod?.Equals("Cash", StringComparison.OrdinalIgnoreCase) == true)
                    cashAmount = sale.Total ?? 0;
                else if (sale.PaymentMethod?.Equals("Card", StringComparison.OrdinalIgnoreCase) == true)
                    cardAmount = sale.Total ?? 0;
                else if (sale.PaymentMethod?.Equals("UPI", StringComparison.OrdinalIgnoreCase) == true)
                    upiAmount = sale.Total ?? 0;
                else if (sale.PaymentMethod?.Equals("Credit", StringComparison.OrdinalIgnoreCase) == true)
                    creditAmount = sale.Total ?? 0;
                else if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails != null)
                {
                    foreach (var pd in sale.PaymentDetails)
                    {
                        if (pd.PaymentMethod.Equals("Cash", StringComparison.OrdinalIgnoreCase))
                            cashAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase))
                            cardAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("UPI", StringComparison.OrdinalIgnoreCase))
                            upiAmount += pd.Amount;
                        else if (pd.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase))
                            creditAmount += pd.Amount;
                    }
                }

                decimal itemLevelDiscount = 0;
                if (sale.SalesItems != null)
                {
                    foreach (var item in sale.SalesItems)
                    {
                        if (item.DiscountPercent > 0)
                        {
                            var baseAmount = item.Quantity * item.Rate;
                            if (item.GstType == "Inclusive" && item.TaxPercent > 0)
                                baseAmount = Math.Round(baseAmount / (1 + item.TaxPercent / 100m), 2);
                            itemLevelDiscount += Math.Round(baseAmount * (item.DiscountPercent / 100m), 2);
                        }
                    }
                }

                var totalDiscount = sale.Discount + itemLevelDiscount;
                var grossAmount = (sale.Subtotal ?? (sale.Total ?? 0)) + itemLevelDiscount;
                var taxAmount = sale.Tax ?? 0;
                var taxableAmount = grossAmount - totalDiscount;
                var billAmount = sale.Total ?? 0;

                // When filtering by salesman, attribute only the portion of the invoice sold by that
                // salesman. Items now carry their own StaffId; legacy invoices attribute at the header.
                decimal share = 1m;
                if (!string.IsNullOrEmpty(salesmanId) && sale.SalesItems != null && sale.SalesItems.Count > 0
                    && sale.SalesItems.Any(i => !string.IsNullOrEmpty(i.StaffId)))
                {
                    var allItemsTotal = sale.SalesItems.Sum(i => i.Amount);
                    var matchingItemsTotal = sale.SalesItems.Where(i => i.StaffId == salesmanId).Sum(i => i.Amount);
                    share = allItemsTotal != 0 ? matchingItemsTotal / allItemsTotal : 0m;
                }

                if (share != 1m)
                {
                    grossAmount = Math.Round(grossAmount * share, 2);
                    totalDiscount = Math.Round(totalDiscount * share, 2);
                    taxAmount = Math.Round(taxAmount * share, 2);
                    taxableAmount = Math.Round(taxableAmount * share, 2);
                    billAmount = Math.Round(billAmount * share, 2);
                    cashAmount = Math.Round(cashAmount * share, 2);
                    cardAmount = Math.Round(cardAmount * share, 2);
                    upiAmount = Math.Round(upiAmount * share, 2);
                    creditAmount = Math.Round(creditAmount * share, 2);
                }

                var saleDate = sale.BillDates ?? sale.InvoiceDate ?? sale.CreatedAt;
                transactions.Add(new DayBookTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = saleDate,
                    InvoiceTime = saleDate.ToString("hh:mm tt"),
                    InvoiceType = sale.SaleType == "localsale" ? "Local Sale" : InvoiceTypeSales,
                    InvoiceNo = sale.BillNo ?? sale.InvoiceNumber ?? "",
                    MOP = sale.PaymentMethod ?? PaymentMethodCash,
                    Party = partyName,
                    GSTIN = customerInfo?.GSTIN ?? vendorInfo?.GstNumber ?? "",
                    TaxType = sale.TaxType ?? "IGST",
                    ContactNo = customerInfo?.MobileNumber ?? vendorInfo?.MobileNumber ?? "",
                    GrossAmount = grossAmount,
                    Discount = totalDiscount,
                    TaxableAmount = taxableAmount,
                    Exempted = 0,
                    TaxAmount = taxAmount,
                    RoundOff = share != 1m ? Math.Round(sale.RoundOff * share, 2) : sale.RoundOff,
                    CashDiscount = share != 1m ? Math.Round(sale.CashDiscount * share, 2) : sale.CashDiscount,
                    CashAmount = cashAmount,
                    CardAmount = cardAmount,
                    UpiAmount = upiAmount,
                    CreditAmount = creditAmount,
                    BillAmount = billAmount,
                    IncentiveAmount = incentivePercentage > 0
                        ? Math.Round(billAmount * incentivePercentage / 100m, 2)
                        : 0m
                });
            }

            var summary = new DayBookSummaryDto
            {
                TotalGrossAmount = transactions.Sum(t => t.GrossAmount),
                TotalDiscount = transactions.Sum(t => t.Discount),
                TotalTaxableAmount = transactions.Sum(t => t.TaxableAmount),
                TotalExempted = transactions.Sum(t => t.Exempted),
                TotalTaxAmount = transactions.Sum(t => t.TaxAmount),
                TotalRoundOff = transactions.Sum(t => t.RoundOff),
                TotalCashDiscount = transactions.Sum(t => t.CashDiscount),
                TotalCashAmount = transactions.Sum(t => t.CashAmount),
                TotalCardAmount = transactions.Sum(t => t.CardAmount),
                TotalUpiAmount = transactions.Sum(t => t.UpiAmount),
                TotalCreditAmount = transactions.Sum(t => t.CreditAmount),
                TotalBillAmount = transactions.Sum(t => t.BillAmount),
                TotalSales = transactions.Count,
                TotalReturns = 0,
                TotalTransactions = transactions.Count,
                TotalRoomPayments = 0,
                TotalRoomAmount = 0
            };

            var incentiveAmount = incentivePercentage > 0
                ? Math.Round(summary.TotalBillAmount * incentivePercentage / 100m, 2)
                : 0m;

            return Ok(new SalesmanSalesReportResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                SalesmanId = salesmanId,
                SalesmanName = salesmanName,
                IncentivePercentage = incentivePercentage,
                IncentiveAmount = incentiveAmount,
                Summary = summary,
                Transactions = transactions
            });
        }

        [HttpGet("InvoiceDiscountReport")]
        public async Task<ActionResult<InvoiceDiscountReportResponse>> GetInvoiceDiscountReport(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId)
        {
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = (fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date).Date;
            var endDate = (toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date).Date.AddDays(1).AddTicks(-1);

            var sales = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(s => s.SalesItems)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate)
                .Where(s => effectiveBranchId == null || s.BranchId == effectiveBranchId)
                .Where(s => s.Discount > 0 || s.CashDiscount > 0)
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .ToListAsync();

            var invoices = new List<InvoiceDiscountItemDto>();
            foreach (var sale in sales)
            {
                // Invoice amount before any discounts
                decimal itemLevelDiscount = 0;
                if (sale.SalesItems != null)
                {
                    foreach (var item in sale.SalesItems)
                    {
                        if (item.DiscountPercent > 0)
                        {
                            var baseAmount = item.Quantity * item.Rate;
                            if (item.GstType == GstTypeInclusive && item.TaxPercent > 0)
                                baseAmount = Math.Round(baseAmount / (1 + item.TaxPercent / 100m), 2);
                            itemLevelDiscount += Math.Round(baseAmount * (item.DiscountPercent / 100m), 2);
                        }
                    }
                }

                var invoiceAmount = (sale.Total ?? 0) + sale.Discount + sale.CashDiscount;
                var saleDate = sale.BillDates ?? sale.InvoiceDate ?? sale.CreatedAt;

                invoices.Add(new InvoiceDiscountItemDto
                {
                    InvoiceDate = saleDate,
                    InvoiceNo = sale.BillNo ?? sale.InvoiceNumber ?? "",
                    InvoiceAmount = invoiceAmount,
                    CashDiscount = sale.CashDiscount,
                    InvoiceDiscount = sale.Discount,
                    FinalAmount = sale.Total ?? 0
                });
            }

            return Ok(new InvoiceDiscountReportResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                TotalInvoiceAmount = invoices.Sum(i => i.InvoiceAmount),
                TotalCashDiscount = invoices.Sum(i => i.CashDiscount),
                TotalInvoiceDiscount = invoices.Sum(i => i.InvoiceDiscount),
                TotalFinalAmount = invoices.Sum(i => i.FinalAmount),
                Invoices = invoices
            });
        }

        // GET: api/Reports/SalesByItems
        [HttpGet("SalesByItems")]
        public async Task<ActionResult<SalesByItemsResponse>> GetSalesByItems(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();

            // If user is branch-level, they can only see their branch (ignore branchId parameter)
            // If user is store-level admin (userBranchId is null), they can filter by any branch or see all
            var effectiveBranchId = userBranchId ?? branchId;

            // Set default dates if not provided
            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            // Adjust toDate to end of day
            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Get all sales items within the date range
            var salesItems = await _db.SalesItems
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                .Include(si => si.Variant)
                .Where(si => si.SalesHeader.StoreId == storeId)
                .Where(si => effectiveBranchId == null || si.SalesHeader.BranchId == effectiveBranchId)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate)
                .Select(si => new
                {
                    ItemId = si.ItemId ?? 0,
                    ItemCode = si.Item != null ? si.Item.ItemCode ?? "" : "",
                    ItemName = si.Item != null ? si.Item.ItemName ?? "" : si.CustomItemName ?? "",
                    si.VariantId,
                    VariantName = si.VariantName ?? (si.Variant != null ? si.Variant.Name : null)
                        ?? (si.Item != null && si.Item.NetWeight != null && si.Item.Unit != null
                            ? si.Item.NetWeight.Value.ToString("0.##") + si.Item.Unit
                            : null),
                    Quantity = (decimal)si.Quantity,
                    si.Rate,
                    si.Amount,
                    si.TaxPercent,
                    GstType = si.GstType ?? (si.Item != null ? si.Item.GSTType : null) ?? "Exclusive",
                    // Use stored CostRate if available, fallback to current PurchaseRate for old data
                    CostRate = si.CostRate > 0 ? si.CostRate : (si.Item != null ? si.Item.PurchaseRate : 0),
                    // FIFO CostRate is already tax-exclusive, only apply PurchaseInclusive for fallback
                    PurchaseInclusive = si.CostRate > 0 ? false : (si.Item != null && si.Item.PurchaseInclusive)
                })
                .ToListAsync();

            // Get all sales return items within the date range (to deduct from sales)
            var returnItems = await _db.Set<BillingManagementSystem.Domain.Models.SalesReturnItem>()
                .Include(ri => ri.SalesReturnHeader)
                .Include(ri => ri.Item)
                .Include(ri => ri.Variant)
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.StoreId == storeId)
                .Where(ri => effectiveBranchId == null || (ri.SalesReturnHeader != null && ri.SalesReturnHeader.BranchId == effectiveBranchId))
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.ReturnDate >= startDate)
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.ReturnDate <= endDate)
                .Select(ri => new
                {
                    ri.ItemId,
                    ItemCode = ri.Item != null ? ri.Item.ItemCode : "",
                    ItemName = ri.Item != null ? ri.Item.ItemName : "",
                    ri.VariantId,
                    VariantName = ri.Variant != null ? ri.Variant.Name
                        : (ri.Item != null && ri.Item.NetWeight != null && ri.Item.Unit != null
                            ? ri.Item.NetWeight.Value.ToString("0.##") + ri.Item.Unit
                            : (string?)null),
                    ri.Quantity,
                    ri.Rate,
                    ri.Amount,
                    TaxPercent = ri.Item != null ? ri.Item.Tax : 0m,
                    GstType = ri.Item != null ? ri.Item.GSTType : GstTypeExclusive,
                    // Use stored CostRate if available, fallback to current PurchaseRate for old data
                    CostRate = ri.CostRate > 0 ? ri.CostRate : ri.Item != null ? ri.Item.PurchaseRate : 0,
                    // FIFO CostRate is already tax-exclusive, only apply PurchaseInclusive for fallback
                    PurchaseInclusive = ri.CostRate > 0 ? false : (ri.Item != null && ri.Item.PurchaseInclusive)
                })
                .ToListAsync();

            // Combine sales and returns into a unified list
            var allItems = salesItems
                .Select(s => new { s.ItemId, s.ItemCode, s.ItemName, s.VariantId, s.VariantName, s.Quantity, s.Rate, s.Amount, s.CostRate, s.TaxPercent, s.GstType, s.PurchaseInclusive, IsReturn = false })
                .Concat(returnItems
                    .Select(r => new { r.ItemId, r.ItemCode, r.ItemName, r.VariantId, r.VariantName, r.Quantity, r.Rate, r.Amount, r.CostRate, r.TaxPercent, r.GstType, r.PurchaseInclusive, IsReturn = true }))
                .ToList();

            // Helper function to calculate base sale value (without GST)
            decimal GetBaseSaleValue(decimal rate, decimal quantity, decimal taxPercent, string gstType)
            {
                var grossValue = rate * quantity;
                if (gstType?.Equals(GstTypeInclusive, StringComparison.OrdinalIgnoreCase) == true && taxPercent > 0)
                {
                    // Inclusive: Extract base value from rate that includes GST
                    return grossValue / (1 + taxPercent / 100m);
                }
                // Exclusive: Rate is already base value
                return grossValue;
            }

            // Helper function to calculate base cost value (without GST)
            // CostRate may be stored as inclusive for old data - use PurchaseInclusive flag to determine
            decimal GetBaseCostValue(decimal costRate, decimal quantity, decimal taxPercent, bool purchaseInclusive)
            {
                var grossCost = costRate * quantity;
                if (purchaseInclusive && taxPercent > 0)
                {
                    // PurchaseInclusive: Extract base cost from rate that includes GST
                    return grossCost / (1 + taxPercent / 100m);
                }
                // Exclusive: CostRate is already base value
                return grossCost;
            }

            // Group by item+variant and calculate net totals (Sales - Returns)
            var itemGroups = allItems
                .GroupBy(i => new { i.ItemId, i.ItemCode, i.ItemName, i.VariantId, i.VariantName })
                .Select(g => {
                    var salesQty = g.Where(x => !x.IsReturn).Sum(x => x.Quantity);
                    var returnQty = g.Where(x => x.IsReturn).Sum(x => x.Quantity);
                    var netQty = salesQty - returnQty;

                    // Calculate base sale value (tax-exclusive) considering GST type
                    var salesAmount = g.Where(x => !x.IsReturn).Sum(x => GetBaseSaleValue(x.Rate, x.Quantity, x.TaxPercent, x.GstType));
                    var returnAmount = g.Where(x => x.IsReturn).Sum(x => GetBaseSaleValue(x.Rate, x.Quantity, x.TaxPercent, x.GstType));
                    var netSaleValue = salesAmount - returnAmount;

                    // Calculate base cost value (tax-exclusive) considering PurchaseInclusive flag
                    var salesCost = g.Where(x => !x.IsReturn).Sum(x => GetBaseCostValue(x.CostRate, x.Quantity, x.TaxPercent, x.PurchaseInclusive));
                    var returnCost = g.Where(x => x.IsReturn).Sum(x => GetBaseCostValue(x.CostRate, x.Quantity, x.TaxPercent, x.PurchaseInclusive));
                    var netCostValue = salesCost - returnCost;

                    var profit = netSaleValue - netCostValue;
                    var profitMargin = netSaleValue != 0 ? (profit / netSaleValue) * 100 : 0;

                    return new SalesByItemDto
                    {
                        ItemCode = g.Key.ItemCode,
                        ItemName = g.Key.ItemName,
                        VariantId = g.Key.VariantId,
                        VariantName = g.Key.VariantName,
                        Quantity = netQty,
                        CostValue = Math.Round(netCostValue, 2),
                        SaleValue = Math.Round(netSaleValue, 2),
                        Profit = Math.Round(profit, 2),
                        ProfitMargin = Math.Round(profitMargin, 2)
                    };
                })
                .Where(i => i.Quantity != 0 || i.SaleValue != 0) // Filter out items with zero activity
                .OrderBy(i => i.ItemName)
                .ThenBy(i => i.VariantName)
                .ToList();

            // Calculate totals
            var total = new SalesByItemsTotalDto
            {
                TotalQuantity = itemGroups.Sum(i => i.Quantity),
                TotalCostValue = Math.Round(itemGroups.Sum(i => i.CostValue), 2),
                TotalSaleValue = Math.Round(itemGroups.Sum(i => i.SaleValue), 2),
                TotalProfit = Math.Round(itemGroups.Sum(i => i.Profit), 2)
            };

            // Calculate overall profit margin
            total.TotalProfitMargin = total.TotalSaleValue != 0 
                ? Math.Round((total.TotalProfit / total.TotalSaleValue) * 100, 2) 
                : 0;

            return Ok(new SalesByItemsResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                Items = itemGroups,
                Total = total
            });
        }

        /// <summary>
        /// Get Sales Category Wise Profit report - showing profit breakdown by category
        /// </summary>
        [HttpGet("SalesCategoryWiseProfit")]
        public async Task<ActionResult<SalesCategoryWiseProfitResponse>> GetSalesCategoryWiseProfit(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] int? categoryId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();

            // If user is branch-level, they can only see their branch (ignore branchId parameter)
            // If user is store-level admin (userBranchId is null), they can filter by any branch or see all
            var effectiveBranchId = userBranchId ?? branchId;

            // Set default dates if not provided
            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            // Validate date range
            if (startDate > endDate)
            {
                return BadRequest(new { message = "From date cannot be greater than to date" });
            }

            // Validate maximum date range (1 year limit for performance)
            if ((endDate - startDate).TotalDays > 365)
            {
                return BadRequest(new { message = "Date range cannot exceed 1 year. Please select a smaller date range." });
            }

            // Adjust toDate to end of day
            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Get all sales items within the date range with category information
            var salesItemsQuery = _db.SalesItems
                .AsNoTracking()
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                    .ThenInclude(i => i.Category)
                .Where(si => si.SalesHeader.StoreId == storeId)
                .Where(si => si.SalesHeader.Status != Domain.Enums.InvoiceStatus.Unknown) // Exclude unknown/invalid status
                .Where(si => effectiveBranchId == null || si.SalesHeader.BranchId == effectiveBranchId)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate);

            // Filter by category if provided
            if (categoryId.HasValue)
            {
                salesItemsQuery = salesItemsQuery.Where(si => si.Item != null && si.Item.CategoryId == categoryId.Value);
            }

            var salesItems = await salesItemsQuery
                .Select(si => new
                {
                    CategoryId = si.Item != null ? si.Item.CategoryId : 0,
                    CategoryCode = si.Item != null && si.Item.Category != null ? si.Item.Category.CategoryCode : "",
                    CategoryName = si.Item != null && si.Item.Category != null ? si.Item.Category.CategoryName : "Uncategorized",
                    Quantity = (decimal)si.Quantity,
                    si.Rate,
                    si.Amount,
                    si.TaxPercent,
                    GstType = si.GstType ?? (si.Item != null ? si.Item.GSTType : null) ?? GstTypeExclusive,
                    // Use stored CostRate if available, fallback to current PurchaseRate for old data
                    CostRate = si.CostRate > 0 ? si.CostRate : (si.Item != null ? si.Item.PurchaseRate : 0m),
                    // Get PurchaseInclusive flag to know if cost needs conversion
                    PurchaseInclusive = si.Item != null && si.Item.PurchaseInclusive
                })
                .ToListAsync();

            // Get all sales return items within the date range (to deduct from sales)
            var returnItemsQuery = _db.SalesReturnItems
                .AsNoTracking()
                .Include(ri => ri.SalesReturnHeader)
                .Include(ri => ri.Item)
                    .ThenInclude(i => i!.Category)
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.StoreId == storeId)
                .Where(ri => effectiveBranchId == null || (ri.SalesReturnHeader != null && ri.SalesReturnHeader.BranchId == effectiveBranchId))
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.ReturnDate >= startDate)
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.ReturnDate <= endDate);

            // Filter by category if provided
            if (categoryId.HasValue)
            {
                returnItemsQuery = returnItemsQuery.Where(ri => ri.Item != null && ri.Item.CategoryId == categoryId.Value);
            }

            var returnItems = await returnItemsQuery
                .Select(ri => new
                {
                    CategoryId = ri.Item != null ? ri.Item.CategoryId : 0,
                    CategoryCode = ri.Item != null && ri.Item.Category != null ? ri.Item.Category.CategoryCode : "",
                    CategoryName = ri.Item != null && ri.Item.Category != null ? ri.Item.Category.CategoryName : "Uncategorized",
                    ri.Quantity,
                    ri.Rate,
                    ri.Amount,
                    TaxPercent = ri.Item != null ? ri.Item.Tax : 0m,
                    GstType = ri.Item != null ? ri.Item.GSTType : GstTypeExclusive,
                    // Use stored CostRate if available, fallback to current PurchaseRate for old data
                    CostRate = ri.CostRate > 0 ? ri.CostRate : (ri.Item != null ? ri.Item.PurchaseRate : 0),
                    // Get PurchaseInclusive flag to know if cost needs conversion
                    PurchaseInclusive = ri.Item != null && ri.Item.PurchaseInclusive
                })
                .ToListAsync();

            // Helper function to calculate base sale value (without GST)
            decimal GetCategoryBaseSaleValue(decimal rate, decimal quantity, decimal taxPercent, string gstType)
            {
                var grossValue = rate * quantity;
                if (gstType?.Equals(GstTypeInclusive, StringComparison.OrdinalIgnoreCase) == true && taxPercent > 0)
                {
                    return grossValue / (1 + taxPercent / 100m);
                }
                return grossValue;
            }

            // Helper function to calculate base cost value (without GST)
            decimal GetCategoryBaseCostValue(decimal costRate, decimal quantity, decimal taxPercent, bool purchaseInclusive)
            {
                var grossCost = costRate * quantity;
                if (purchaseInclusive && taxPercent > 0)
                {
                    return grossCost / (1 + taxPercent / 100m);
                }
                return grossCost;
            }

            // Combine sales and returns into a unified list
            var allItems = salesItems
                .Select(s => new { s.CategoryId, s.CategoryCode, s.CategoryName, s.Quantity, s.Rate, s.Amount, s.CostRate, s.TaxPercent, s.GstType, s.PurchaseInclusive, IsReturn = false })
                .Concat(returnItems
                    .Select(r => new { r.CategoryId, r.CategoryCode, r.CategoryName, r.Quantity, r.Rate, r.Amount, r.CostRate, r.TaxPercent, r.GstType, r.PurchaseInclusive, IsReturn = true }))
                .ToList();

            // Group by category and calculate net totals (Sales - Returns)
            var categoryGroups = allItems
                .GroupBy(i => new { i.CategoryId, i.CategoryCode, i.CategoryName })
                .Select(g => {
                    var salesQty = g.Where(x => !x.IsReturn).Sum(x => x.Quantity);
                    var returnQty = g.Where(x => x.IsReturn).Sum(x => x.Quantity);
                    var netQty = salesQty - returnQty;

                    // Calculate base sale value (tax-exclusive) considering GST type
                    var salesAmount = g.Where(x => !x.IsReturn).Sum(x => GetCategoryBaseSaleValue(x.Rate, x.Quantity, x.TaxPercent, x.GstType));
                    var returnAmount = g.Where(x => x.IsReturn).Sum(x => GetCategoryBaseSaleValue(x.Rate, x.Quantity, x.TaxPercent, x.GstType));
                    var netSaleValue = salesAmount - returnAmount;

                    // Calculate base cost value (tax-exclusive) considering PurchaseInclusive flag
                    var salesCost = g.Where(x => !x.IsReturn).Sum(x => GetCategoryBaseCostValue(x.CostRate, x.Quantity, x.TaxPercent, x.PurchaseInclusive));
                    var returnCost = g.Where(x => x.IsReturn).Sum(x => GetCategoryBaseCostValue(x.CostRate, x.Quantity, x.TaxPercent, x.PurchaseInclusive));
                    var netCostValue = salesCost - returnCost;

                    var profit = netSaleValue - netCostValue;
                    var profitMargin = netSaleValue != 0 ? (profit / netSaleValue) * 100 : 0;

                    return new SalesCategoryWiseProfitDto
                    {
                        CategoryId = g.Key.CategoryId,
                        CategoryCode = g.Key.CategoryCode,
                        SubCategory = g.Key.CategoryName, // CategoryName as SubCategory
                        Quantity = netQty,
                        CostValue = Math.Round(netCostValue, 2),
                        SaleValue = Math.Round(netSaleValue, 2),
                        Profit = Math.Round(profit, 2),
                        ProfitMargin = Math.Round(profitMargin, 2)
                    };
                })
                .Where(c => c.Quantity != 0 || c.SaleValue != 0) // Filter out categories with zero activity
                .OrderBy(c => c.SubCategory)
                .ToList();

            // Calculate totals
            var total = new SalesCategoryWiseProfitTotalDto
            {
                TotalQuantity = categoryGroups.Sum(c => c.Quantity),
                TotalCostValue = Math.Round(categoryGroups.Sum(c => c.CostValue), 2),
                TotalSaleValue = Math.Round(categoryGroups.Sum(c => c.SaleValue), 2),
                TotalProfit = Math.Round(categoryGroups.Sum(c => c.Profit), 2)
            };

            // Calculate overall profit margin
            total.TotalProfitMargin = total.TotalSaleValue != 0 
                ? Math.Round((total.TotalProfit / total.TotalSaleValue) * 100, 2) 
                : 0;

            return Ok(new SalesCategoryWiseProfitResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                CategoryId = categoryId,
                Categories = categoryGroups,
                Total = total
            });
        }

        /// <summary>
        /// Get Invoice Wise Profit report - showing profit breakdown by invoice
        /// </summary>
        [HttpGet("InvoiceWiseProfit")]
        public async Task<ActionResult<InvoiceWiseProfitResponse>> GetInvoiceWiseProfit(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] int? customerId,
            [FromQuery] int? vendorId,
            [FromQuery] string? saleType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();

            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            if (startDate > endDate)
            {
                return BadRequest(new { message = "From date cannot be greater than to date" });
            }

            if ((endDate - startDate).TotalDays > 365)
            {
                return BadRequest(new { message = "Date range cannot exceed 1 year. Please select a smaller date range." });
            }

            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Get all sales headers with items for cost calculation
            var salesQuery = _db.SalesHeaders
                .AsNoTracking()
                .Include(s => s.SalesItems!)
                    .ThenInclude(si => si.Item)
                .Where(s => s.StoreId == storeId)
                .Where(s => s.Status != Domain.Enums.InvoiceStatus.Unknown) // Exclude unknown/invalid status invoices
                .Where(s => effectiveBranchId == null || s.BranchId == effectiveBranchId)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate);

            if (customerId.HasValue)
            {
                salesQuery = salesQuery.Where(s => s.CustomerId == customerId.Value);
            }

            if (vendorId.HasValue && vendorId.Value > 0)
            {
                salesQuery = salesQuery.Where(s => s.VendorId == vendorId.Value);
            }

            // Filter by saleType if provided
            if (!string.IsNullOrEmpty(saleType))
            {
                var normalizedSaleType = saleType.ToLower();
                if (normalizedSaleType != "all")
                {
                    salesQuery = salesQuery.Where(s => s.SaleType == normalizedSaleType);
                }
            }

            var salesHeaders = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.BillNo ?? s.InvoiceNumber)
                .ToListAsync();

            // Get customer names
            var customerIds = salesHeaders.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .AsNoTracking()
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name })
                .ToDictionaryAsync(c => c.Id, c => c.Name ?? "");

            // For KOT-originated sales without a CustomerId, get customer name from KotHeader
            var profitSalesIdsWithoutCustomer = salesHeaders.Where(s => !s.CustomerId.HasValue).Select(s => s.Id).ToList();
            var profitKotCustomerNames = profitSalesIdsWithoutCustomer.Count > 0
                ? await _db.KotHeaders
                    .Where(k => k.SalesHeaderId.HasValue && profitSalesIdsWithoutCustomer.Contains(k.SalesHeaderId.Value))
                    .Select(k => new { k.SalesHeaderId, k.CustomerName })
                    .ToDictionaryAsync(k => k.SalesHeaderId!.Value, k => k.CustomerName)
                : new Dictionary<int, string>();

            // Vendor names for POS sales made to a vendor
            var profitVendors = await GetVendorPartiesAsync(salesHeaders.Select(s => s.VendorId));

            var invoiceDetails = new List<InvoiceWiseProfitDto>();

            foreach (var sale in salesHeaders)
            {
                // Calculate cost value from items
                decimal costValue = 0;
                decimal saleValue = 0;

                if (sale.SalesItems != null)
                {
                    foreach (var item in sale.SalesItems)
                    {
                        var costRate = item.CostRate > 0 ? item.CostRate : (item.Item?.PurchaseRate ?? 0);
                        var taxPercent = item.Item?.Tax ?? 0m;
                        var purchaseInclusive = item.Item?.PurchaseInclusive ?? false;
                        
                        // Calculate base cost considering PurchaseInclusive
                        var grossCostValue = costRate * item.Quantity;
                        if (purchaseInclusive && taxPercent > 0)
                        {
                            costValue += grossCostValue / (1 + taxPercent / 100m);
                        }
                        else
                        {
                            costValue += grossCostValue;
                        }
                        
                        // Calculate base sale value considering GST type
                        var gstType = item.GstType ?? item.Item?.GSTType ?? GstTypeExclusive;
                        var grossSaleValue = item.Rate * item.Quantity;
                        decimal itemBaseSaleValue;
                        if (gstType.Equals(GstTypeInclusive, StringComparison.OrdinalIgnoreCase) && item.TaxPercent > 0)
                        {
                            // Inclusive: Extract base value
                            itemBaseSaleValue = grossSaleValue / (1 + item.TaxPercent / 100m);
                        }
                        else
                        {
                            itemBaseSaleValue = grossSaleValue;
                        }
                        // Apply item-level discount
                        if (item.DiscountPercent > 0)
                        {
                            itemBaseSaleValue -= itemBaseSaleValue * (item.DiscountPercent / 100m);
                        }
                        saleValue += itemBaseSaleValue;
                    }
                }

                var grossAmount = sale.Subtotal ?? (sale.Total ?? 0) + sale.Discount;
                var taxableAmount = grossAmount - sale.Discount;
                var billAmount = sale.Total ?? 0;
                var billProfit = saleValue - costValue - sale.Discount;

                invoiceDetails.Add(new InvoiceWiseProfitDto
                {
                    InvoiceDate = sale.BillDates ?? sale.InvoiceDate ?? sale.CreatedAt,
                    InvoiceType = sale.SaleType == "localsale" ? "Local Sale" : InvoiceTypeSales,
                    InvoiceNo = sale.BillNo ?? sale.InvoiceNumber ?? "",
                    Customer = sale.CustomerId.HasValue && customers.ContainsKey(sale.CustomerId.Value)
                        ? customers[sale.CustomerId.Value]
                        : VendorOf(profitVendors, sale.VendorId)?.Name
                          ?? (profitKotCustomerNames.TryGetValue(sale.Id, out var pKotName) && !string.IsNullOrWhiteSpace(pKotName) ? pKotName : ""),
                    GrossAmount = Math.Round(grossAmount, 2),
                    Discount = Math.Round(sale.Discount, 2),
                    InvoiceDiscount = Math.Round(sale.Discount - sale.CashDiscount, 2),
                    TaxableAmount = Math.Round(taxableAmount, 2),
                    TaxAmount = Math.Round(sale.Tax ?? 0, 2),
                    RoundOff = Math.Round(sale.RoundOff, 2),
                    CashDiscount = Math.Round(sale.CashDiscount, 2),
                    BillAmount = Math.Round(billAmount, 2),
                    CostValue = Math.Round(costValue, 2),
                    SaleValue = Math.Round(saleValue, 2),
                    BillProfit = Math.Round(billProfit, 2)
                });
            }

            // Get sales returns
            var returnsQuery = _db.SalesReturnHeaders
                .AsNoTracking()
                .Include(sr => sr.Items)
                    .ThenInclude(ri => ri.Item)
                .Where(sr => sr.StoreId == storeId)
                .Where(sr => effectiveBranchId == null || sr.BranchId == effectiveBranchId)
                .Where(sr => sr.ReturnDate >= startDate && sr.ReturnDate <= endDate);

            if (customerId.HasValue)
            {
                returnsQuery = returnsQuery.Where(sr => sr.CustomerId == customerId.Value);
            }

            // Vendor filter: returns don't store the vendor, so match returns of that vendor's invoices
            if (vendorId.HasValue && vendorId.Value > 0)
            {
                returnsQuery = returnsQuery.Where(sr => sr.InvoiceId != null
                    && _db.SalesHeaders.Any(s => s.Id == sr.InvoiceId && s.VendorId == vendorId.Value));
            }

            var returnHeaders = await returnsQuery
                .OrderBy(sr => sr.ReturnDate)
                .ThenBy(sr => sr.ReturnNumber)
                .ToListAsync();

            // Get customer names for returns
            var returnCustomerIds = returnHeaders.Where(sr => sr.CustomerId.HasValue).Select(sr => sr.CustomerId!.Value).Distinct().ToList();
            var returnCustomers = await _db.Customers
                .Where(c => returnCustomerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.CustomersId })
                .ToDictionaryAsync(c => c.Id, c => c.CustomersId ?? "");

            foreach (var ret in returnHeaders)
            {
                decimal costValue = 0;
                decimal saleValue = 0;

                if (ret.Items != null)
                {
                    foreach (var item in ret.Items)
                    {
                        var costRate = item.CostRate > 0 ? item.CostRate : (item.Item?.PurchaseRate ?? 0);
                        var taxPercent = item.Item?.Tax ?? 0m;
                        var purchaseInclusive = item.Item?.PurchaseInclusive ?? false;
                        
                        // Calculate base cost considering PurchaseInclusive
                        var grossCostValue = costRate * item.Quantity;
                        if (purchaseInclusive && taxPercent > 0)
                        {
                            costValue += grossCostValue / (1 + taxPercent / 100m);
                        }
                        else
                        {
                            costValue += grossCostValue;
                        }
                        
                        // Calculate base sale value considering GST type
                        // Calculate base sale value considering GST type
                        var gstType = item.Item?.GSTType ?? GstTypeExclusive;
                        var grossSaleValue = item.Rate * item.Quantity;
                        decimal itemBaseSaleValue;
                        if (gstType.Equals(GstTypeInclusive, StringComparison.OrdinalIgnoreCase) && taxPercent > 0)
                        {
                            // Inclusive: Extract base value
                            itemBaseSaleValue = grossSaleValue / (1 + taxPercent / 100m);
                        }
                        else
                        {
                            itemBaseSaleValue = grossSaleValue;
                        }
                        saleValue += itemBaseSaleValue;
                    }
                }

                var grossAmount = ret.TaxableAmount + ret.Discount + (ret.CgstAmount + ret.SgstAmount + ret.IgstAmount);
                var billProfit = saleValue - costValue - ret.Discount;

                invoiceDetails.Add(new InvoiceWiseProfitDto
                {
                    InvoiceDate = ret.ReturnDate,
                    InvoiceType = InvoiceTypeSalesReturn,
                    InvoiceNo = ret.ReturnNumber ?? "",
                    Customer = ret.CustomerId.HasValue && returnCustomers.ContainsKey(ret.CustomerId.Value) 
                        ? returnCustomers[ret.CustomerId.Value] : "",
                    GrossAmount = -Math.Round(grossAmount, 2),
                    Discount = -Math.Round(ret.Discount, 2),
                    TaxableAmount = -Math.Round(ret.TaxableAmount, 2),
                    TaxAmount = -Math.Round(ret.CgstAmount + ret.SgstAmount + ret.IgstAmount, 2),
                    RoundOff = -Math.Round(ret.RoundOff, 2),
                    InvoiceDiscount = 0,
                    CashDiscount = 0,
                    BillAmount = -Math.Round(ret.TotalAmount, 2),
                    CostValue = -Math.Round(costValue, 2),
                    SaleValue = -Math.Round(saleValue, 2),
                    BillProfit = -Math.Round(billProfit, 2)
                });
            }

            // Sort combined list by date
            // Sort combined list by date
            invoiceDetails = invoiceDetails
                .OrderBy(d => d.InvoiceDate)
                .ThenBy(d => d.InvoiceNo)
                .ToList();

            // Calculate totals
            // Calculate totals
            var total = new InvoiceWiseProfitTotalDto
            {
                TotalGrossAmount = Math.Round(invoiceDetails.Sum(d => d.GrossAmount), 2),
                TotalDiscount = Math.Round(invoiceDetails.Sum(d => d.Discount), 2),
                TotalTaxableAmount = Math.Round(invoiceDetails.Sum(d => d.TaxableAmount), 2),
                TotalTaxAmount = Math.Round(invoiceDetails.Sum(d => d.TaxAmount), 2),
                TotalRoundOff = Math.Round(invoiceDetails.Sum(d => d.RoundOff), 2),
                TotalInvoiceDiscount = Math.Round(invoiceDetails.Sum(d => d.InvoiceDiscount), 2),
                TotalCashDiscount = Math.Round(invoiceDetails.Sum(d => d.CashDiscount), 2),
                TotalBillAmount = Math.Round(invoiceDetails.Sum(d => d.BillAmount), 2),
                TotalCostValue = Math.Round(invoiceDetails.Sum(d => d.CostValue), 2),
                TotalSaleValue = Math.Round(invoiceDetails.Sum(d => d.SaleValue), 2),
                TotalBillProfit = Math.Round(invoiceDetails.Sum(d => d.BillProfit), 2)
            };

            return Ok(new InvoiceWiseProfitResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                CustomerId = customerId,
                Invoices = invoiceDetails,
                Total = total
            });
        }

        /// <summary>
        /// Get Sales Profit Analysis Detail report - showing detailed line items with profit
        /// </summary>
        [HttpGet("SalesProfitAnalysisDetail")]
        public async Task<ActionResult<SalesProfitAnalysisDetailResponse>> GetSalesProfitAnalysisDetail(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] int? categoryId,
            [FromQuery] int? itemId,
            [FromQuery] string? invoiceNo,
            [FromQuery] int? customerId,
            [FromQuery] int? vendorId,
            [FromQuery] string? saleType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();

            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            if (startDate > endDate)
            {
                return BadRequest(new { message = "From date cannot be greater than to date" });
            }

            if ((endDate - startDate).TotalDays > 365)
            {
                return BadRequest(new { message = "Date range cannot exceed 1 year. Please select a smaller date range." });
            }

            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Get all sales items with full details
            var salesItemsQuery = _db.SalesItems
                .AsNoTracking()
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                    .ThenInclude(i => i.Category)
                .Where(si => si.SalesHeader.StoreId == storeId)
                .Where(si => si.SalesHeader.Status != Domain.Enums.InvoiceStatus.Unknown) // Exclude unknown/invalid status
                .Where(si => effectiveBranchId == null || si.SalesHeader.BranchId == effectiveBranchId)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate);

            if (categoryId.HasValue)
            {
                salesItemsQuery = salesItemsQuery.Where(si => si.Item.CategoryId == categoryId.Value);
            }

            if (itemId.HasValue)
            {
                salesItemsQuery = salesItemsQuery.Where(si => si.ItemId == itemId.Value);
            }

            if (!string.IsNullOrWhiteSpace(invoiceNo))
            {
                salesItemsQuery = salesItemsQuery.Where(si => (si.SalesHeader.BillNo ?? si.SalesHeader.InvoiceNumber ?? "").Contains(invoiceNo));
            }

            if (customerId.HasValue)
            {
                salesItemsQuery = salesItemsQuery.Where(si => si.SalesHeader.CustomerId == customerId.Value);
            }

            if (vendorId.HasValue && vendorId.Value > 0)
            {
                salesItemsQuery = salesItemsQuery.Where(si => si.SalesHeader.VendorId == vendorId.Value);
            }

            // Filter by saleType if provided
            if (!string.IsNullOrEmpty(saleType))
            {
                var normalizedSaleType = saleType.ToLower();
                if (normalizedSaleType != "all")
                {
                    salesItemsQuery = salesItemsQuery.Where(si => si.SalesHeader.SaleType == normalizedSaleType);
                }
            }

            var salesDetails = await salesItemsQuery
                .OrderBy(si => si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt)
                .ThenBy(si => si.SalesHeader.BillNo ?? si.SalesHeader.InvoiceNumber)
                .Select(si => new 
                {
                    InvoiceDate = si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt,
                    InvoiceNo = si.SalesHeader.BillNo ?? si.SalesHeader.InvoiceNumber ?? "",
                    ItemCode = si.Item.ItemCode,
                    ItemName = si.Item.ItemName,
                    si.Quantity,
                    si.Rate,
                    si.Tax,
                    si.Amount,
                    si.TaxPercent,
                    GstType = si.GstType ?? si.Item.GSTType ?? GstTypeExclusive,
                    CostRate = si.CostRate > 0 ? si.CostRate : si.Item.PurchaseRate,
                    PurchaseInclusive = si.Item.PurchaseInclusive,
                    ItemTax = si.Item.Tax,
                    si.VariantId,
                    si.VariantName,
                    SaleType = si.SalesHeader.SaleType
                })
                .ToListAsync();

            // Transform to DTOs with proper GST handling
            var salesDetailsDto = salesDetails.Select(si => {
                var grossSaleValue = si.Rate * si.Quantity;
                decimal baseSaleValue;
                if (si.GstType.Equals(GstTypeInclusive, StringComparison.OrdinalIgnoreCase) && si.TaxPercent > 0)
                {
                    baseSaleValue = grossSaleValue / (1 + si.TaxPercent / 100m);
                }
                else
                {
                    baseSaleValue = grossSaleValue;
                }
                
                // Calculate base cost considering PurchaseInclusive
                var grossCostValue = si.CostRate * si.Quantity;
                decimal costValue;
                if (si.PurchaseInclusive && si.ItemTax > 0)
                {
                    costValue = grossCostValue / (1 + si.ItemTax / 100m);
                }
                else
                {
                    costValue = grossCostValue;
                }
                
                return new SalesProfitAnalysisDetailDto
                {
                    InvoiceDate = si.InvoiceDate,
                    InvoiceType = si.SaleType == "localsale" ? "Local Sale" : InvoiceTypeSales,
                    InvoiceNo = si.InvoiceNo,
                    ItemCode = si.ItemCode,
                    ItemName = si.ItemName,
                    VariantId = si.VariantId,
                    VariantName = si.VariantName,
                    Quantity = si.Quantity,
                    Price = si.Rate,
                    Taxable = Math.Round(baseSaleValue, 2),
                    TaxAmount = si.Tax,
                    NetAmount = si.Amount,
                    CostValue = Math.Round(costValue, 2),
                    SaleValue = Math.Round(baseSaleValue, 2),
                    Profit = Math.Round(baseSaleValue - costValue, 2)
                };
            }).ToList();

            // Get sales return items
            var returnItemsQuery = _db.SalesReturnItems
                .AsNoTracking()
                .Include(ri => ri.SalesReturnHeader)
                .Include(ri => ri.Item)
                    .ThenInclude(i => i!.Category)
                .Include(ri => ri.Variant)
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.StoreId == storeId)
                .Where(ri => effectiveBranchId == null || (ri.SalesReturnHeader != null && ri.SalesReturnHeader.BranchId == effectiveBranchId))
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.ReturnDate >= startDate)
                .Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.ReturnDate <= endDate);

            if (categoryId.HasValue)
            {
                returnItemsQuery = returnItemsQuery.Where(ri => ri.Item != null && ri.Item.CategoryId == categoryId.Value);
            }

            if (itemId.HasValue)
            {
                returnItemsQuery = returnItemsQuery.Where(ri => ri.ItemId == itemId.Value);
            }

            if (!string.IsNullOrWhiteSpace(invoiceNo))
            {
                returnItemsQuery = returnItemsQuery.Where(ri => ri.SalesReturnHeader != null && (ri.SalesReturnHeader.ReturnNumber ?? "").Contains(invoiceNo));
            }

            if (customerId.HasValue)
            {
                returnItemsQuery = returnItemsQuery.Where(ri => ri.SalesReturnHeader != null && ri.SalesReturnHeader.CustomerId == customerId.Value);
            }

            // Vendor filter: returns don't store the vendor, so match returns of that vendor's invoices
            if (vendorId.HasValue && vendorId.Value > 0)
            {
                returnItemsQuery = returnItemsQuery.Where(ri => ri.SalesReturnHeader != null
                    && ri.SalesReturnHeader.InvoiceId != null
                    && _db.SalesHeaders.Any(s => s.Id == ri.SalesReturnHeader.InvoiceId && s.VendorId == vendorId.Value));
            }

            var returnDetails = await returnItemsQuery
                .OrderBy(ri => ri.SalesReturnHeader!.ReturnDate)
                .ThenBy(ri => ri.SalesReturnHeader!.ReturnNumber)
                .Select(ri => new 
                {
                    InvoiceDate = ri.SalesReturnHeader!.ReturnDate,
                    InvoiceNo = ri.SalesReturnHeader.ReturnNumber ?? "",
                    ItemCode = ri.Item != null ? ri.Item.ItemCode : "",
                    ItemName = ri.Item != null ? ri.Item.ItemName : "",
                    ri.Quantity,
                    ri.Rate,
                    ri.Tax,
                    ri.Amount,
                    TaxPercent = ri.Item != null ? ri.Item.Tax : 0m,
                    GstType = ri.Item != null ? ri.Item.GSTType : GstTypeExclusive,
                    CostRate = ri.CostRate > 0 ? ri.CostRate : (ri.Item != null ? ri.Item.PurchaseRate : 0),
                    PurchaseInclusive = ri.Item != null && ri.Item.PurchaseInclusive,
                    ri.VariantId,
                    VariantName = ri.Variant != null ? ri.Variant.Name : null
                })
                .ToListAsync();

            // Transform return items to DTOs with proper GST handling
            var returnDetailsDto = returnDetails.Select(ri => {
                var grossSaleValue = ri.Rate * ri.Quantity;
                decimal baseSaleValue;
                if (ri.GstType != null && ri.GstType.Equals(GstTypeInclusive, StringComparison.OrdinalIgnoreCase) && ri.TaxPercent > 0)
                {
                    baseSaleValue = grossSaleValue / (1 + ri.TaxPercent / 100m);
                }
                else
                {
                    baseSaleValue = grossSaleValue;
                }
                
                // Calculate base cost considering PurchaseInclusive
                var grossCostValue = ri.CostRate * ri.Quantity;
                decimal costValue;
                if (ri.PurchaseInclusive && ri.TaxPercent > 0)
                {
                    costValue = grossCostValue / (1 + ri.TaxPercent / 100m);
                }
                else
                {
                    costValue = grossCostValue;
                }
                
                return new SalesProfitAnalysisDetailDto
                {
                    InvoiceDate = ri.InvoiceDate,
                    InvoiceType = InvoiceTypeSalesReturn,
                    InvoiceNo = ri.InvoiceNo,
                    ItemCode = ri.ItemCode,
                    ItemName = ri.ItemName,
                    VariantId = ri.VariantId,
                    VariantName = ri.VariantName,
                    Quantity = -ri.Quantity, // Negative for returns
                    Price = ri.Rate,
                    Taxable = -Math.Round(baseSaleValue, 2),
                    TaxAmount = -ri.Tax,
                    NetAmount = -ri.Amount,
                    CostValue = -Math.Round(costValue, 2),
                    SaleValue = -Math.Round(baseSaleValue, 2),
                    Profit = -Math.Round(baseSaleValue - costValue, 2)
                };
            }).ToList();

            // Combine and sort by date
            var allDetails = salesDetailsDto
                .Concat(returnDetailsDto)
                .OrderBy(d => d.InvoiceDate)
                .ThenBy(d => d.InvoiceNo)
                .ToList();

            // Calculate totals
            var total = new SalesProfitAnalysisDetailTotalDto
            {
                TotalQuantity = allDetails.Sum(d => d.Quantity),
                TotalTaxable = Math.Round(allDetails.Sum(d => d.Taxable), 2),
                TotalTaxAmount = Math.Round(allDetails.Sum(d => d.TaxAmount), 2),
                TotalNetAmount = Math.Round(allDetails.Sum(d => d.NetAmount), 2),
                TotalCostValue = Math.Round(allDetails.Sum(d => d.CostValue), 2),
                TotalSaleValue = Math.Round(allDetails.Sum(d => d.SaleValue), 2),
                TotalProfit = Math.Round(allDetails.Sum(d => d.Profit), 2)
            };

            return Ok(new SalesProfitAnalysisDetailResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                CategoryId = categoryId,
                ItemId = itemId,
                Details = allDetails,
                Total = total
            });
        }

        /// <summary>
        /// Get Sales Register report with tax details
        /// </summary>
        [HttpGet("SalesRegister")]
        public async Task<ActionResult<SalesRegisterResponse>> GetSalesRegister(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? customerId,
            [FromQuery] int? vendorId,
            [FromQuery] int? branchId)
        {
            // Default date range: current month
            var startDate = fromDate ?? new DateTime(DateTimeHelper.Now(_tenantService.GetCountryCode()).Year, DateTimeHelper.Now(_tenantService.GetCountryCode()).Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);

            // Adjust endDate to end of day if time is 00:00:00
            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Query sales headers
            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate);

            if (branchId.HasValue && branchId.Value > 0)
            {
                salesQuery = salesQuery.Where(s => s.BranchId == branchId.Value);
            }

            if (customerId.HasValue && customerId.Value > 0)
            {
                salesQuery = salesQuery.Where(s => s.CustomerId == customerId.Value);
            }

            if (vendorId.HasValue && vendorId.Value > 0)
            {
                salesQuery = salesQuery.Where(s => s.VendorId == vendorId.Value);
            }

            var sales = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .Select(s => new
                {
                    s.Id,
                    InvoiceDate = s.BillDates ?? s.InvoiceDate ?? s.CreatedAt,
                    InvoiceNo = s.BillNo ?? s.InvoiceNumber ?? s.Id.ToString(),
                    s.CustomerId,
                    s.VendorId,
                    s.BranchId,
                    TaxableAmount = s.Subtotal ?? 0m,
                    TaxAmount = s.Tax ?? 0m,
                    TotalAmount = s.Total ?? 0m
                })
                .ToListAsync();

            // Get branch details
            var branchIds = sales.Where(s => s.BranchId.HasValue).Select(s => s.BranchId!.Value).Distinct().ToList();
            var branches = await _db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .Select(b => new { b.Id, b.BranchName })
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            // Get customer details
            var customerIds = sales.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.CustomersId, c.GSTIN })
                .ToDictionaryAsync(c => c.Id, c => new { c.Name, c.CustomersId, c.GSTIN });

            var registerVendors = await GetVendorPartiesAsync(sales.Select(s => s.VendorId));

            // Map to DTOs
            var details = sales.Select((s, index) => new SalesRegisterDetailDto
            {
                No = index + 1,
                InvoiceDate = s.InvoiceDate,
                InvoiceNo = s.InvoiceNo,
                BranchId = s.BranchId,
                BranchName = s.BranchId.HasValue && branches.ContainsKey(s.BranchId.Value)
                    ? branches[s.BranchId.Value] ?? string.Empty
                    : string.Empty,
                RefNo = string.Empty,
                Party = s.CustomerId.HasValue && customers.ContainsKey(s.CustomerId.Value)
                    ? customers[s.CustomerId.Value].CustomersId ?? customers[s.CustomerId.Value].Name
                    : VendorOf(registerVendors, s.VendorId)?.Name ?? "Walk-in Customer",
                Narration = string.Empty,
                GSTIN = s.CustomerId.HasValue && customers.ContainsKey(s.CustomerId.Value)
                    ? customers[s.CustomerId.Value].GSTIN ?? string.Empty
                    : VendorOf(registerVendors, s.VendorId)?.GstNumber ?? string.Empty,
                TaxableAmount = Math.Round(s.TaxableAmount, 2),
                TaxAmount = Math.Round(s.TaxAmount, 2),
                TotalAmount = Math.Round(s.TotalAmount, 2)
            }).ToList();

            // Calculate totals
            var total = new SalesRegisterTotalDto
            {
                TotalTaxableAmount = Math.Round(details.Sum(d => d.TaxableAmount), 2),
                TotalTaxAmount = Math.Round(details.Sum(d => d.TaxAmount), 2),
                TotalAmount = Math.Round(details.Sum(d => d.TotalAmount), 2)
            };

            return Ok(new SalesRegisterResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = branchId,
                CustomerId = customerId,
                Details = details,
                Total = total
            });
        }

        /// <summary>
        /// Get Purchase Register report with tax details
        /// </summary>
        [HttpGet("PurchaseRegister")]
        public async Task<ActionResult<PurchaseRegisterResponse>> GetPurchaseRegister(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? vendorId,
            [FromQuery] int? branchId)
        {
            // Default date range: current month
            var startDate = fromDate ?? new DateTime(DateTimeHelper.Now(_tenantService.GetCountryCode()).Year, DateTimeHelper.Now(_tenantService.GetCountryCode()).Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);

            // Adjust endDate to end of day if time is 00:00:00
            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Query purchase headers
            var purchaseQuery = _db.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Where(p => p.InvoiceDate >= startDate && p.InvoiceDate <= endDate);

            if (branchId.HasValue && branchId.Value > 0)
            {
                purchaseQuery = purchaseQuery.Where(p => p.BranchId == branchId.Value);
            }

            if (vendorId.HasValue && vendorId.Value > 0)
            {
                purchaseQuery = purchaseQuery.Where(p => p.VendorId == vendorId.Value);
            }

            var purchases = await purchaseQuery
                .OrderBy(p => p.InvoiceDate)
                .ThenBy(p => p.PurchaseId)
                .Select(p => new
                {
                    p.PurchaseId,
                    p.InvoiceDate,
                    p.InvoiceNumber,
                    p.VendorId,
                    p.BranchId,
                    TaxableAmount = p.SubTotal,
                    TaxAmount = p.TaxAmount,
                    TotalAmount = p.GrandTotal
                })
                .ToListAsync();

            // Get branch details
            var branchIds = purchases.Where(p => p.BranchId.HasValue).Select(p => p.BranchId!.Value).Distinct().ToList();
            var branches = await _db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .Select(b => new { b.Id, b.BranchName })
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            // Get vendor details
            var vendorIds = purchases.Select(p => p.VendorId).Distinct().ToList();
            var vendors = await _db.Vendors
                .Where(v => vendorIds.Contains(v.Id))
                .Select(v => new { v.Id, v.VendorCode, v.VendorName, v.GstNumber })
                .ToDictionaryAsync(v => v.Id, v => new { v.VendorCode, v.VendorName, v.GstNumber });

            // Map to DTOs
            var details = purchases.Select((p, index) => new PurchaseRegisterDetailDto
            {
                No = index + 1,
                InvoiceDate = p.InvoiceDate,
                InvoiceNo = p.InvoiceNumber ?? p.PurchaseId.ToString(),
                BranchId = p.BranchId,
                BranchName = p.BranchId.HasValue && branches.ContainsKey(p.BranchId.Value)
                    ? branches[p.BranchId.Value] ?? string.Empty
                    : string.Empty,
                RefNo = p.PurchaseId.ToString(),
                Party = vendors.ContainsKey(p.VendorId)
                    ? vendors[p.VendorId].VendorCode ?? vendors[p.VendorId].VendorName
                    : "Walk-in Vendor",
                Narration = string.Empty,
                GSTIN = vendors.ContainsKey(p.VendorId)
                    ? vendors[p.VendorId].GstNumber ?? string.Empty
                    : string.Empty,
                TaxableAmount = Math.Round(p.TaxableAmount, 2),
                TaxAmount = Math.Round(p.TaxAmount, 2),
                TotalAmount = Math.Round(p.TotalAmount, 2)
            }).ToList();

            // Calculate totals
            var total = new PurchaseRegisterTotalDto
            {
                TotalTaxableAmount = Math.Round(details.Sum(d => d.TaxableAmount), 2),
                TotalTaxAmount = Math.Round(details.Sum(d => d.TaxAmount), 2),
                TotalAmount = Math.Round(details.Sum(d => d.TotalAmount), 2)
            };

            return Ok(new PurchaseRegisterResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = branchId,
                VendorId = vendorId,
                Details = details,
                Total = total
            });
        }

        /// <summary>
        /// Get Purchase Tax Split Report with tax breakdown by GST rate
        /// </summary>
        [HttpGet("PurchaseTaxSplit")]
        public async Task<ActionResult<PurchaseTaxSplitResponse>> GetPurchaseTaxSplit(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId)
        {
            // Default date range: current month
            var startDate = fromDate ?? new DateTime(DateTimeHelper.Now(_tenantService.GetCountryCode()).Year, DateTimeHelper.Now(_tenantService.GetCountryCode()).Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);

            // Adjust endDate to end of day if time is 00:00:00
            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Store tax regime decides which columns (GST vs VAT) the report exposes.
            var store = await _db.Stores.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == _tenantService.GetCurrentStoreId());
            var country = store?.Country ?? string.Empty;

            // Country tax configuration limits the exposed rate buckets (e.g. Saudi: 0 and 15 only).
            var countrySetting = !string.IsNullOrWhiteSpace(country)
                ? await _db.CountryTaxSettings.AsNoTracking().Include(c => c.TaxRates)
                    .FirstOrDefaultAsync(c => c.CountryCode == country.ToUpper())
                : null;

            var currencyCode = countrySetting?.Currency ?? store?.CurrencyCode ?? string.Empty;
            bool isVat = string.Equals(countrySetting?.TaxName ?? store?.TaxRegime, "VAT", StringComparison.OrdinalIgnoreCase);

            // null = no country config found, fall back to exposing all standard buckets.
            var allowedRates = countrySetting != null
                ? countrySetting.TaxRates.Select(r => (int)Math.Round(r.Rate)).ToHashSet()
                : null;
            bool RateAllowed(int rate) => allowedRates == null || allowedRates.Contains(rate);

            // Query purchase headers with items
            var purchaseQuery = _db.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.PurchaseItems)
                .Include(p => p.Vendor)
                .Where(p => p.InvoiceDate >= startDate && p.InvoiceDate <= endDate);

            if (branchId.HasValue && branchId.Value > 0)
            {
                purchaseQuery = purchaseQuery.Where(p => p.BranchId == branchId.Value);
            }

            var purchases = await purchaseQuery
                .OrderBy(p => p.InvoiceDate)
                .ThenBy(p => p.PurchaseId)
                .Select(p => new
                {
                    p.PurchaseId,
                    p.InvoiceDate,
                    p.InvoiceNumber,
                    p.VendorId,
                    p.BranchId,
                    VendorCode = p.Vendor != null ? p.Vendor.VendorCode : null,
                    VendorName = p.Vendor != null ? p.Vendor.VendorName : null,
                    VendorGstin = p.Vendor != null ? p.Vendor.GstNumber : null,
                    p.PaymentType,
                    p.DiscountAmount,
                    p.GrandTotal,
                    p.TaxType,
                    Items = p.PurchaseItems.Select(pi => new
                    {
                        pi.TaxPercent,
                        pi.TaxAmount,
                        // For exclusive: TaxableAmount = LineTotal - TaxAmount
                        // For inclusive: TaxAmount is 0, so TaxableAmount = LineTotal
                        TaxableAmount = pi.LineTotal - pi.TaxAmount
                    }).ToList()
                })
                .ToListAsync();

            // Get branch details
            var branchIds = purchases.Where(p => p.BranchId.HasValue).Select(p => p.BranchId!.Value).Distinct().ToList();
            var branches = await _db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .Select(b => new { b.Id, b.BranchName })
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            // Map to DTOs with tax split by rate
            var details = purchases.Select((p, index) =>
            {
                // Group items by tax rate and sum amounts
                var taxGroups = p.Items
                    .GroupBy(i => Math.Round(i.TaxPercent, 0))
                    .ToDictionary(
                        g => (int)g.Key,
                        g => new { 
                            Amount = g.Sum(x => x.TaxableAmount), 
                            Tax = g.Sum(x => x.TaxAmount) 
                        }
                    );

                // A purchase carries a single tax regime; route amounts to GST or VAT buckets.
                // Buckets outside the country's configured rates, and the non-active regime, are left
                // null so they are omitted from the JSON response.
                decimal? GstAmt(int rate) => !isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Amount ?? 0m, 2) : null;
                decimal? VatAmt(int rate) => isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Amount ?? 0m, 2) : null;
                decimal? HalfGst(int rate) => !isVat && RateAllowed(rate) ? Math.Round((taxGroups.GetValueOrDefault(rate)?.Tax ?? 0m) / 2, 2) : null;
                decimal? VatTax(int rate) => isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Tax ?? 0m, 2) : null;

                return new PurchaseTaxSplitDetailDto
                {
                    No = index + 1,
                    InvoiceDate = p.InvoiceDate,
                    InvoiceType = InvoiceTypeLocalPurch,
                    InvoiceNo = p.InvoiceNumber ?? p.PurchaseId.ToString(),
                    BranchId = p.BranchId,
                    BranchName = p.BranchId.HasValue && branches.ContainsKey(p.BranchId.Value)
                        ? branches[p.BranchId.Value] ?? string.Empty
                        : string.Empty,
                    Party = p.VendorCode ?? p.VendorName ?? "Walk-in Vendor",
                    MOP = p.PaymentType ?? PaymentMethodCash,
                    GSTIN = p.VendorGstin ?? string.Empty,
                    TaxType = isVat ? "VAT" : "GST",

                    // 0%
                    Amount0 = GstAmt(0), Sgst0 = HalfGst(0), Cgst0 = HalfGst(0), VatAmount0 = VatAmt(0), Vat0 = VatTax(0),
                    // 1%
                    Amount1 = GstAmt(1), Sgst1 = HalfGst(1), Cgst1 = HalfGst(1), VatAmount1 = VatAmt(1), Vat1 = VatTax(1),
                    // 3%
                    Amount3 = GstAmt(3), Sgst3 = HalfGst(3), Cgst3 = HalfGst(3), VatAmount3 = VatAmt(3), Vat3 = VatTax(3),
                    // 5%
                    Amount5 = GstAmt(5), Sgst5 = HalfGst(5), Cgst5 = HalfGst(5), VatAmount5 = VatAmt(5), Vat5 = VatTax(5),
                    // 10%
                    Amount10 = GstAmt(10), Sgst10 = HalfGst(10), Cgst10 = HalfGst(10), VatAmount10 = VatAmt(10), Vat10 = VatTax(10),
                    // 12%
                    Amount12 = GstAmt(12), Sgst12 = HalfGst(12), Cgst12 = HalfGst(12), VatAmount12 = VatAmt(12), Vat12 = VatTax(12),
                    // 15%
                    Amount15 = GstAmt(15), Sgst15 = HalfGst(15), Cgst15 = HalfGst(15), VatAmount15 = VatAmt(15), Vat15 = VatTax(15),
                    // 18%
                    Amount18 = GstAmt(18), Sgst18 = HalfGst(18), Cgst18 = HalfGst(18), VatAmount18 = VatAmt(18), Vat18 = VatTax(18),
                    // 20%
                    Amount20 = GstAmt(20), Sgst20 = HalfGst(20), Cgst20 = HalfGst(20), VatAmount20 = VatAmt(20), Vat20 = VatTax(20),
                    // 40%
                    Amount40 = GstAmt(40), Sgst40 = HalfGst(40), Cgst40 = HalfGst(40), VatAmount40 = VatAmt(40), Vat40 = VatTax(40),

                    CashDiscount = Math.Round(p.DiscountAmount, 2),
                    RoundOff = 0m, // PurchaseHeader doesn't have RoundOff field
                    Total = Math.Round(p.GrandTotal, 2)
                };
            }).ToList();

            // Calculate totals. GST/VAT groups follow the store regime and country rate config;
            // hidden buckets stay null so they are omitted.
            decimal? GstTotal(int rate, Func<PurchaseTaxSplitDetailDto, decimal?> selector) => !isVat && RateAllowed(rate) ? Math.Round(details.Sum(selector) ?? 0m, 2) : null;
            decimal? VatTotal(int rate, Func<PurchaseTaxSplitDetailDto, decimal?> selector) => isVat && RateAllowed(rate) ? Math.Round(details.Sum(selector) ?? 0m, 2) : null;

            var total = new PurchaseTaxSplitTotalDto
            {
                Amount0 = GstTotal(0, d => d.Amount0), Sgst0 = GstTotal(0, d => d.Sgst0), Cgst0 = GstTotal(0, d => d.Cgst0),
                VatAmount0 = VatTotal(0, d => d.VatAmount0), Vat0 = VatTotal(0, d => d.Vat0),

                Amount1 = GstTotal(1, d => d.Amount1), Sgst1 = GstTotal(1, d => d.Sgst1), Cgst1 = GstTotal(1, d => d.Cgst1),
                VatAmount1 = VatTotal(1, d => d.VatAmount1), Vat1 = VatTotal(1, d => d.Vat1),

                Amount3 = GstTotal(3, d => d.Amount3), Sgst3 = GstTotal(3, d => d.Sgst3), Cgst3 = GstTotal(3, d => d.Cgst3),
                VatAmount3 = VatTotal(3, d => d.VatAmount3), Vat3 = VatTotal(3, d => d.Vat3),

                Amount5 = GstTotal(5, d => d.Amount5), Sgst5 = GstTotal(5, d => d.Sgst5), Cgst5 = GstTotal(5, d => d.Cgst5),
                VatAmount5 = VatTotal(5, d => d.VatAmount5), Vat5 = VatTotal(5, d => d.Vat5),

                Amount10 = GstTotal(10, d => d.Amount10), Sgst10 = GstTotal(10, d => d.Sgst10), Cgst10 = GstTotal(10, d => d.Cgst10),
                VatAmount10 = VatTotal(10, d => d.VatAmount10), Vat10 = VatTotal(10, d => d.Vat10),

                Amount12 = GstTotal(12, d => d.Amount12), Sgst12 = GstTotal(12, d => d.Sgst12), Cgst12 = GstTotal(12, d => d.Cgst12),
                VatAmount12 = VatTotal(12, d => d.VatAmount12), Vat12 = VatTotal(12, d => d.Vat12),

                Amount15 = GstTotal(15, d => d.Amount15), Sgst15 = GstTotal(15, d => d.Sgst15), Cgst15 = GstTotal(15, d => d.Cgst15),
                VatAmount15 = VatTotal(15, d => d.VatAmount15), Vat15 = VatTotal(15, d => d.Vat15),

                Amount18 = GstTotal(18, d => d.Amount18), Sgst18 = GstTotal(18, d => d.Sgst18), Cgst18 = GstTotal(18, d => d.Cgst18),
                VatAmount18 = VatTotal(18, d => d.VatAmount18), Vat18 = VatTotal(18, d => d.Vat18),

                Amount20 = GstTotal(20, d => d.Amount20), Sgst20 = GstTotal(20, d => d.Sgst20), Cgst20 = GstTotal(20, d => d.Cgst20),
                VatAmount20 = VatTotal(20, d => d.VatAmount20), Vat20 = VatTotal(20, d => d.Vat20),

                Amount40 = GstTotal(40, d => d.Amount40), Sgst40 = GstTotal(40, d => d.Sgst40), Cgst40 = GstTotal(40, d => d.Cgst40),
                VatAmount40 = VatTotal(40, d => d.VatAmount40), Vat40 = VatTotal(40, d => d.Vat40),

                CashDiscount = Math.Round(details.Sum(d => d.CashDiscount), 2),
                RoundOff = Math.Round(details.Sum(d => d.RoundOff), 2),
                Total = Math.Round(details.Sum(d => d.Total), 2)
            };

            return Ok(new PurchaseTaxSplitResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = branchId,
                Country = country,
                CurrencyCode = currencyCode,
                TaxType = isVat ? "VAT" : "GST",
                Details = details,
                Total = total
            });
        }

        /// <summary>
        /// Get Sales Tax Split Report with tax breakdown by GST rate
        /// </summary>
        [HttpGet("SalesTaxSplit")]
        public async Task<ActionResult<SalesTaxSplitResponse>> GetSalesTaxSplit(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId)
        {
            // Default date range: current month
            var startDate = fromDate ?? new DateTime(DateTimeHelper.Now(_tenantService.GetCountryCode()).Year, DateTimeHelper.Now(_tenantService.GetCountryCode()).Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);

            // Adjust endDate to end of day if time is 00:00:00
            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Country tax config decides regime (GST/VAT) and which rate buckets are exposed.
            var store = await _db.Stores.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == _tenantService.GetCurrentStoreId());
            var country = store?.Country ?? string.Empty;
            var countrySetting = !string.IsNullOrWhiteSpace(country)
                ? await _db.CountryTaxSettings.AsNoTracking().Include(c => c.TaxRates)
                    .FirstOrDefaultAsync(c => c.CountryCode == country.ToUpper())
                : null;
            var currencyCode = countrySetting?.Currency ?? store?.CurrencyCode ?? string.Empty;
            bool isVat = string.Equals(countrySetting?.TaxName ?? store?.TaxRegime, "VAT", StringComparison.OrdinalIgnoreCase);
            var allowedRates = countrySetting != null
                ? countrySetting.TaxRates.Select(r => (int)Math.Round(r.Rate)).ToHashSet()
                : null;
            bool RateAllowed(int rate) => allowedRates == null || allowedRates.Contains(rate);

            // Query sales headers with items
            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(s => s.SalesItems)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate);

            if (branchId.HasValue && branchId.Value > 0)
            {
                salesQuery = salesQuery.Where(s => s.BranchId == branchId.Value);
            }

            var sales = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .Select(s => new
                {
                    s.Id,
                    InvoiceDate = s.BillDates ?? s.InvoiceDate ?? s.CreatedAt,
                    InvoiceNo = s.BillNo ?? s.InvoiceNumber ?? s.Id.ToString(),
                    s.CustomerId,
                    s.VendorId,
                    s.BranchId,
                    s.PaymentMethod,
                    s.CashDiscount,
                    s.RoundOff,
                    s.Total,
                    Items = s.SalesItems!.Select(si => new
                    {
                        si.TaxPercent,
                        si.Tax,
                        TaxableAmount = si.Amount - si.Tax // Amount includes tax, so subtract to get taxable
                    }).ToList()
                })
                .ToListAsync();

            // Get branch details
            var branchIds = sales.Where(s => s.BranchId.HasValue).Select(s => s.BranchId!.Value).Distinct().ToList();
            var branches = await _db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .Select(b => new { b.Id, b.BranchName })
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            // Get customer details
            var customerIds = sales.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.CustomersId, c.GSTIN })
                .ToDictionaryAsync(c => c.Id, c => new { c.Name, c.CustomersId, c.GSTIN });

            var taxSplitVendors = await GetVendorPartiesAsync(sales.Select(s => s.VendorId));

            // Map to DTOs with tax split by rate
            var details = sales.Select((s, index) =>
            {
                // Group items by tax rate and sum amounts
                var taxGroups = s.Items
                    .GroupBy(i => Math.Round(i.TaxPercent, 0))
                    .ToDictionary(
                        g => (int)g.Key,
                        g => new { 
                            Amount = g.Sum(x => x.TaxableAmount), 
                            Tax = g.Sum(x => x.Tax) 
                        }
                    );

                // Route to GST or VAT columns by regime; omit buckets outside the country's rates.
                decimal? GstAmt(int rate) => !isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Amount ?? 0m, 2) : null;
                decimal? VatAmt(int rate) => isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Amount ?? 0m, 2) : null;
                decimal? HalfGst(int rate) => !isVat && RateAllowed(rate) ? Math.Round((taxGroups.GetValueOrDefault(rate)?.Tax ?? 0m) / 2, 2) : null;
                decimal? VatTax(int rate) => isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Tax ?? 0m, 2) : null;

                return new SalesTaxSplitDetailDto
                {
                    No = index + 1,
                    InvoiceDate = s.InvoiceDate,
                    InvoiceType = InvoiceTypeSales,
                    InvoiceNo = s.InvoiceNo,
                    BranchId = s.BranchId,
                    BranchName = s.BranchId.HasValue && branches.ContainsKey(s.BranchId.Value)
                        ? branches[s.BranchId.Value] ?? string.Empty
                        : string.Empty,
                    Party = s.CustomerId.HasValue && customers.ContainsKey(s.CustomerId.Value)
                        ? customers[s.CustomerId.Value].CustomersId ?? customers[s.CustomerId.Value].Name
                        : VendorOf(taxSplitVendors, s.VendorId)?.Name ?? "Walk-in Customer",
                    MOP = s.PaymentMethod ?? PaymentMethodCash,
                    GSTIN = s.CustomerId.HasValue && customers.ContainsKey(s.CustomerId.Value)
                        ? customers[s.CustomerId.Value].GSTIN ?? string.Empty
                        : VendorOf(taxSplitVendors, s.VendorId)?.GstNumber ?? string.Empty,
                    TaxType = isVat ? "VAT" : "GST",

                    Amount0 = GstAmt(0), Sgst0 = HalfGst(0), Cgst0 = HalfGst(0), VatAmount0 = VatAmt(0), Vat0 = VatTax(0),
                    Amount1 = GstAmt(1), Sgst1 = HalfGst(1), Cgst1 = HalfGst(1), VatAmount1 = VatAmt(1), Vat1 = VatTax(1),
                    Amount3 = GstAmt(3), Sgst3 = HalfGst(3), Cgst3 = HalfGst(3), VatAmount3 = VatAmt(3), Vat3 = VatTax(3),
                    Amount5 = GstAmt(5), Sgst5 = HalfGst(5), Cgst5 = HalfGst(5), VatAmount5 = VatAmt(5), Vat5 = VatTax(5),
                    Amount10 = GstAmt(10), Sgst10 = HalfGst(10), Cgst10 = HalfGst(10), VatAmount10 = VatAmt(10), Vat10 = VatTax(10),
                    Amount12 = GstAmt(12), Sgst12 = HalfGst(12), Cgst12 = HalfGst(12), VatAmount12 = VatAmt(12), Vat12 = VatTax(12),
                    Amount15 = GstAmt(15), Sgst15 = HalfGst(15), Cgst15 = HalfGst(15), VatAmount15 = VatAmt(15), Vat15 = VatTax(15),
                    Amount18 = GstAmt(18), Sgst18 = HalfGst(18), Cgst18 = HalfGst(18), VatAmount18 = VatAmt(18), Vat18 = VatTax(18),
                    Amount20 = GstAmt(20), Sgst20 = HalfGst(20), Cgst20 = HalfGst(20), VatAmount20 = VatAmt(20), Vat20 = VatTax(20),
                    Amount40 = GstAmt(40), Sgst40 = HalfGst(40), Cgst40 = HalfGst(40), VatAmount40 = VatAmt(40), Vat40 = VatTax(40),

                    CashDiscount = Math.Round(s.CashDiscount, 2),
                    RoundOff = Math.Round(s.RoundOff, 2),
                    Total = Math.Round(s.Total ?? 0m, 2)
                };
            }).ToList();

            // Calculate totals. GST/VAT groups follow the regime and country rate config; hidden buckets stay null.
            decimal? GstTotal(int rate, Func<SalesTaxSplitDetailDto, decimal?> selector) => !isVat && RateAllowed(rate) ? Math.Round(details.Sum(selector) ?? 0m, 2) : null;
            decimal? VatTotal(int rate, Func<SalesTaxSplitDetailDto, decimal?> selector) => isVat && RateAllowed(rate) ? Math.Round(details.Sum(selector) ?? 0m, 2) : null;

            var total = new SalesTaxSplitTotalDto
            {
                Amount0 = GstTotal(0, d => d.Amount0), Sgst0 = GstTotal(0, d => d.Sgst0), Cgst0 = GstTotal(0, d => d.Cgst0),
                VatAmount0 = VatTotal(0, d => d.VatAmount0), Vat0 = VatTotal(0, d => d.Vat0),

                Amount1 = GstTotal(1, d => d.Amount1), Sgst1 = GstTotal(1, d => d.Sgst1), Cgst1 = GstTotal(1, d => d.Cgst1),
                VatAmount1 = VatTotal(1, d => d.VatAmount1), Vat1 = VatTotal(1, d => d.Vat1),

                Amount3 = GstTotal(3, d => d.Amount3), Sgst3 = GstTotal(3, d => d.Sgst3), Cgst3 = GstTotal(3, d => d.Cgst3),
                VatAmount3 = VatTotal(3, d => d.VatAmount3), Vat3 = VatTotal(3, d => d.Vat3),

                Amount5 = GstTotal(5, d => d.Amount5), Sgst5 = GstTotal(5, d => d.Sgst5), Cgst5 = GstTotal(5, d => d.Cgst5),
                VatAmount5 = VatTotal(5, d => d.VatAmount5), Vat5 = VatTotal(5, d => d.Vat5),

                Amount10 = GstTotal(10, d => d.Amount10), Sgst10 = GstTotal(10, d => d.Sgst10), Cgst10 = GstTotal(10, d => d.Cgst10),
                VatAmount10 = VatTotal(10, d => d.VatAmount10), Vat10 = VatTotal(10, d => d.Vat10),

                Amount12 = GstTotal(12, d => d.Amount12), Sgst12 = GstTotal(12, d => d.Sgst12), Cgst12 = GstTotal(12, d => d.Cgst12),
                VatAmount12 = VatTotal(12, d => d.VatAmount12), Vat12 = VatTotal(12, d => d.Vat12),

                Amount15 = GstTotal(15, d => d.Amount15), Sgst15 = GstTotal(15, d => d.Sgst15), Cgst15 = GstTotal(15, d => d.Cgst15),
                VatAmount15 = VatTotal(15, d => d.VatAmount15), Vat15 = VatTotal(15, d => d.Vat15),

                Amount18 = GstTotal(18, d => d.Amount18), Sgst18 = GstTotal(18, d => d.Sgst18), Cgst18 = GstTotal(18, d => d.Cgst18),
                VatAmount18 = VatTotal(18, d => d.VatAmount18), Vat18 = VatTotal(18, d => d.Vat18),

                Amount20 = GstTotal(20, d => d.Amount20), Sgst20 = GstTotal(20, d => d.Sgst20), Cgst20 = GstTotal(20, d => d.Cgst20),
                VatAmount20 = VatTotal(20, d => d.VatAmount20), Vat20 = VatTotal(20, d => d.Vat20),

                Amount40 = GstTotal(40, d => d.Amount40), Sgst40 = GstTotal(40, d => d.Sgst40), Cgst40 = GstTotal(40, d => d.Cgst40),
                VatAmount40 = VatTotal(40, d => d.VatAmount40), Vat40 = VatTotal(40, d => d.Vat40),

                CashDiscount = Math.Round(details.Sum(d => d.CashDiscount), 2),
                RoundOff = Math.Round(details.Sum(d => d.RoundOff), 2),
                Total = Math.Round(details.Sum(d => d.Total), 2)
            };

            return Ok(new SalesTaxSplitResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = branchId,
                Country = country,
                CurrencyCode = currencyCode,
                TaxType = isVat ? "VAT" : "GST",
                Details = details,
                Total = total
            });
        }

        /// <summary>
        /// Get Sales Tax Split Summary Report - Daily summary of taxable amounts and GST by tax rate
        /// </summary>
        [HttpGet("SalesTaxSplitSummary")]
        public async Task<ActionResult<SalesTaxSplitSummaryResponse>> GetSalesTaxSplitSummary(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] string? saleType)
        {
            var startDate = fromDate ?? new DateTime(DateTimeHelper.Now(_tenantService.GetCountryCode()).Year, DateTimeHelper.Now(_tenantService.GetCountryCode()).Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);

            if (endDate.TimeOfDay == TimeSpan.Zero)
                endDate = endDate.Date.AddDays(1).AddTicks(-1);

            // Country tax config decides regime (GST/VAT) and which rate buckets are exposed.
            var store = await _db.Stores.AsNoTracking()
                .FirstOrDefaultAsync(s => s.Id == _tenantService.GetCurrentStoreId());
            var country = store?.Country ?? string.Empty;
            var countrySetting = !string.IsNullOrWhiteSpace(country)
                ? await _db.CountryTaxSettings.AsNoTracking().Include(c => c.TaxRates)
                    .FirstOrDefaultAsync(c => c.CountryCode == country.ToUpper())
                : null;
            var currencyCode = countrySetting?.Currency ?? store?.CurrencyCode ?? string.Empty;
            bool isVat = string.Equals(countrySetting?.TaxName ?? store?.TaxRegime, "VAT", StringComparison.OrdinalIgnoreCase);
            var allowedRates = countrySetting != null
                ? countrySetting.TaxRates.Select(r => (int)Math.Round(r.Rate)).ToHashSet()
                : null;
            bool RateAllowed(int rate) => allowedRates == null || allowedRates.Contains(rate);

            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(s => s.SalesItems)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate);

            if (branchId.HasValue && branchId.Value > 0)
                salesQuery = salesQuery.Where(s => s.BranchId == branchId.Value);

            if (!string.IsNullOrEmpty(saleType) && !saleType.Equals("all", StringComparison.OrdinalIgnoreCase))
                salesQuery = salesQuery.Where(s => s.SaleType == saleType.ToLower());

            var sales = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .Select(s => new
                {
                    InvoiceDate = (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt).Date,
                    InvoiceNo = s.BillNo ?? s.InvoiceNumber ?? s.Id.ToString(),
                    InvoiceType = s.SaleType,
                    s.BranchId,
                    Items = s.SalesItems!.Select(si => new
                    {
                        si.TaxPercent,
                        si.Tax,
                        TaxableAmount = si.Amount - si.Tax
                    }).ToList()
                })
                .ToListAsync();

            // Get branch details
            var branchIds = sales.Where(s => s.BranchId.HasValue).Select(s => s.BranchId!.Value).Distinct().ToList();
            var branches = await _db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .Select(b => new { b.Id, b.BranchName })
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            var details = sales
                .Select((s, index) =>
                {
                    var taxGroups = s.Items
                        .GroupBy(i => (int)Math.Round(i.TaxPercent, 0))
                        .ToDictionary(
                            tg => tg.Key,
                            tg => new { Amount = tg.Sum(x => x.TaxableAmount), Tax = tg.Sum(x => x.Tax) }
                        );

                    // Route to GST or VAT columns by regime; omit buckets outside the country's rates.
                    decimal? GstAmt(int rate) => !isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Amount ?? 0m, 2) : null;
                    decimal? Gst(int rate) => !isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Tax ?? 0m, 2) : null;
                    decimal? VatAmt(int rate) => isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Amount ?? 0m, 2) : null;
                    decimal? Vat(int rate) => isVat && RateAllowed(rate) ? Math.Round(taxGroups.GetValueOrDefault(rate)?.Tax ?? 0m, 2) : null;

                    return new SalesTaxSplitSummaryDetailDto
                    {
                        No = index + 1,
                        InvoiceDate = s.InvoiceDate,
                        InvoiceNo   = s.InvoiceNo,
                        InvoiceType = s.InvoiceType == "localsale" ? "Local Sale" : InvoiceTypeSales,
                        BranchId = s.BranchId,
                        BranchName = s.BranchId.HasValue && branches.ContainsKey(s.BranchId.Value)
                            ? branches[s.BranchId.Value] ?? string.Empty
                            : string.Empty,
                        TaxType = isVat ? "VAT" : "GST",
                        Amount0 = GstAmt(0), Gst0 = Gst(0), VatAmount0 = VatAmt(0), Vat0 = Vat(0),
                        Amount1 = GstAmt(1), Gst1 = Gst(1), VatAmount1 = VatAmt(1), Vat1 = Vat(1),
                        Amount3 = GstAmt(3), Gst3 = Gst(3), VatAmount3 = VatAmt(3), Vat3 = Vat(3),
                        Amount5 = GstAmt(5), Gst5 = Gst(5), VatAmount5 = VatAmt(5), Vat5 = Vat(5),
                        Amount10 = GstAmt(10), Gst10 = Gst(10), VatAmount10 = VatAmt(10), Vat10 = Vat(10),
                        Amount12 = GstAmt(12), Gst12 = Gst(12), VatAmount12 = VatAmt(12), Vat12 = Vat(12),
                        Amount15 = GstAmt(15), Gst15 = Gst(15), VatAmount15 = VatAmt(15), Vat15 = Vat(15),
                        Amount18 = GstAmt(18), Gst18 = Gst(18), VatAmount18 = VatAmt(18), Vat18 = Vat(18),
                        Amount20 = GstAmt(20), Gst20 = Gst(20), VatAmount20 = VatAmt(20), Vat20 = Vat(20),
                        Amount40 = GstAmt(40), Gst40 = Gst(40), VatAmount40 = VatAmt(40), Vat40 = Vat(40),
                    };
                }).ToList();

            decimal? GstTotal(int rate, Func<SalesTaxSplitSummaryDetailDto, decimal?> selector) => !isVat && RateAllowed(rate) ? Math.Round(details.Sum(selector) ?? 0m, 2) : null;
            decimal? VatTotal(int rate, Func<SalesTaxSplitSummaryDetailDto, decimal?> selector) => isVat && RateAllowed(rate) ? Math.Round(details.Sum(selector) ?? 0m, 2) : null;

            var total = new SalesTaxSplitSummaryTotalDto
            {
                Amount0 = GstTotal(0, d => d.Amount0), Gst0 = GstTotal(0, d => d.Gst0), VatAmount0 = VatTotal(0, d => d.VatAmount0), Vat0 = VatTotal(0, d => d.Vat0),
                Amount1 = GstTotal(1, d => d.Amount1), Gst1 = GstTotal(1, d => d.Gst1), VatAmount1 = VatTotal(1, d => d.VatAmount1), Vat1 = VatTotal(1, d => d.Vat1),
                Amount3 = GstTotal(3, d => d.Amount3), Gst3 = GstTotal(3, d => d.Gst3), VatAmount3 = VatTotal(3, d => d.VatAmount3), Vat3 = VatTotal(3, d => d.Vat3),
                Amount5 = GstTotal(5, d => d.Amount5), Gst5 = GstTotal(5, d => d.Gst5), VatAmount5 = VatTotal(5, d => d.VatAmount5), Vat5 = VatTotal(5, d => d.Vat5),
                Amount10 = GstTotal(10, d => d.Amount10), Gst10 = GstTotal(10, d => d.Gst10), VatAmount10 = VatTotal(10, d => d.VatAmount10), Vat10 = VatTotal(10, d => d.Vat10),
                Amount12 = GstTotal(12, d => d.Amount12), Gst12 = GstTotal(12, d => d.Gst12), VatAmount12 = VatTotal(12, d => d.VatAmount12), Vat12 = VatTotal(12, d => d.Vat12),
                Amount15 = GstTotal(15, d => d.Amount15), Gst15 = GstTotal(15, d => d.Gst15), VatAmount15 = VatTotal(15, d => d.VatAmount15), Vat15 = VatTotal(15, d => d.Vat15),
                Amount18 = GstTotal(18, d => d.Amount18), Gst18 = GstTotal(18, d => d.Gst18), VatAmount18 = VatTotal(18, d => d.VatAmount18), Vat18 = VatTotal(18, d => d.Vat18),
                Amount20 = GstTotal(20, d => d.Amount20), Gst20 = GstTotal(20, d => d.Gst20), VatAmount20 = VatTotal(20, d => d.VatAmount20), Vat20 = VatTotal(20, d => d.Vat20),
                Amount40 = GstTotal(40, d => d.Amount40), Gst40 = GstTotal(40, d => d.Gst40), VatAmount40 = VatTotal(40, d => d.VatAmount40), Vat40 = VatTotal(40, d => d.Vat40),
            };

            return Ok(new SalesTaxSplitSummaryResponse
            {
                FromDate = startDate,
                ToDate   = endDate,
                BranchId = branchId,
                Country = country,
                CurrencyCode = currencyCode,
                TaxType = isVat ? "VAT" : "GST",
                Details  = details,
                Total    = total
            });
        }

        /// <summary>
        /// GSTR1 Report - B2B, B2C, HSN-B2B, HSN-B2C sections
        /// billType: B2B | B2C | HSN-B2B | HSN-B2C
        /// </summary>
        [HttpGet("GSTR1")]
        public async Task<IActionResult> GetGSTR1Report(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] string? saleType,
            [FromQuery] string billType = "B2B")
        {
            var startDate = fromDate ?? new DateTime(DateTimeHelper.Now(_tenantService.GetCountryCode()).Year, DateTimeHelper.Now(_tenantService.GetCountryCode()).Month, 1, 0, 0, 0, DateTimeKind.Utc);
            var endDate   = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddDays(1).AddTicks(-1);
            if (endDate.TimeOfDay == TimeSpan.Zero)
                endDate = endDate.Date.AddDays(1).AddTicks(-1);

            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(s => s.SalesItems!)
                    .ThenInclude(si => si.Item)
                .Where(s => (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= startDate
                         && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= endDate);

            if (branchId.HasValue && branchId.Value > 0)
                salesQuery = salesQuery.Where(s => s.BranchId == branchId.Value);

            if (!string.IsNullOrEmpty(saleType) && !saleType.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                var normalizedSaleType = saleType.ToLower();
                if (normalizedSaleType == "sale")
                    // null SaleType = default regular sale (walk-in), include alongside explicit "sale"
                    salesQuery = salesQuery.Where(s => s.SaleType == "sale" || s.SaleType == null);
                else
                    salesQuery = salesQuery.Where(s => s.SaleType == normalizedSaleType);
            }

            var sales = await salesQuery
                .OrderBy(s => s.BillDates ?? s.InvoiceDate ?? s.CreatedAt)
                .ThenBy(s => s.Id)
                .ToListAsync();

            // Fetch customers
            var customerIds = sales.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.CustomersId, c.GSTIN, c.Location })
                .ToDictionaryAsync(c => c.Id);

            // Fetch branch names for all invoices' branches (used as placeOfSupply fallback and per-row branch info)
            var branchIds = sales.Where(s => s.BranchId.HasValue).Select(s => s.BranchId!.Value).Distinct().ToList();
            var branches = await _db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .Select(b => new { b.Id, b.BranchName })
                .ToDictionaryAsync(b => b.Id, b => b.BranchName ?? string.Empty);

            string BranchNameOf(int? bId) => bId.HasValue && branches.TryGetValue(bId.Value, out var bn) ? bn : string.Empty;

            var normalizedBillType = billType.Trim().ToUpper();

            // ─── B2B ────────────────────────────────────────────────────────────────
            if (normalizedBillType == "B2B")
            {
                var rows = new List<Gstr1B2BDetailDto>();
                int no = 1;
                foreach (var s in sales)
                {
                    var hasGstin = s.CustomerId.HasValue && s.CustomerId.Value > 0
                        && customers.TryGetValue(s.CustomerId.Value, out var cust)
                        && !string.IsNullOrWhiteSpace(cust.GSTIN);
                    if (!hasGstin) continue;

                    var c = customers[s.CustomerId!.Value];
                    var invoiceDate = s.BillDates ?? s.InvoiceDate ?? s.CreatedAt;
                    var invoiceNo   = s.BillNo ?? s.InvoiceNumber ?? s.Id.ToString();
                    var invoiceValue = s.Total ?? 0m;
                    var sBranchName = BranchNameOf(s.BranchId);
                    // IGST/VAT = single tax amount; GST and legacy null = CGST/SGST split
                    var isIgst = (s.TaxType ?? "").ToUpper() is "IGST" or "VAT";

                    foreach (var rateGroup in s.SalesItems!
                        .GroupBy(si => Math.Round(si.TaxPercent, 0)))
                    {
                        var taxPercent    = (decimal)rateGroup.Key;
                        var taxableValue  = Math.Round(rateGroup.Sum(si => si.Amount - si.Tax), 2);
                        var totalTax      = Math.Round(rateGroup.Sum(si => si.Tax), 2);
                        var integratedTax = isIgst ? totalTax : 0m;
                        var centralTax    = isIgst ? 0m : Math.Round(totalTax / 2, 2);
                        var stateTax      = isIgst ? 0m : Math.Round(totalTax / 2, 2);

                        rows.Add(new Gstr1B2BDetailDto
                        {
                            No             = no++,
                            GSTIN          = c.GSTIN ?? string.Empty,
                            ReceiverName   = c.Name,
                            InvoiceNumber  = invoiceNo,
                            InvoiceDate    = invoiceDate,
                            InvoiceValue   = Math.Round(invoiceValue, 2),
                            BranchId       = s.BranchId,
                            BranchName     = sBranchName,
                            PlaceOfSupply  = !string.IsNullOrWhiteSpace(c.Location) ? c.Location : sBranchName,
                            ReverseCharge  = "N",
                            InvoiceType    = s.SaleType == "localsale" ? "Local Sale" : "Regular",
                            ECommerceGSTIN = string.Empty,
                            Rate           = taxPercent,
                            TaxableValue   = taxableValue,
                            IntegratedTax  = integratedTax,
                            CentralTax     = centralTax,
                            StateUTTax     = stateTax,
                            CessAmount     = 0m,
                            TotalTaxAmt    = Math.Round(integratedTax + centralTax + stateTax, 2)
                        });
                    }
                }
                var b2bTotal = new
                {
                    TaxableValue  = Math.Round(rows.Sum(r => r.TaxableValue),  2),
                    IntegratedTax = Math.Round(rows.Sum(r => r.IntegratedTax), 2),
                    CentralTax    = Math.Round(rows.Sum(r => r.CentralTax),    2),
                    StateUTTax    = Math.Round(rows.Sum(r => r.StateUTTax),    2),
                    CessAmount    = Math.Round(rows.Sum(r => r.CessAmount),    2),
                    TotalTaxAmt   = Math.Round(rows.Sum(r => r.TotalTaxAmt),   2)
                };
                return Ok(new { BillType = "B2B", FromDate = startDate, ToDate = endDate, BranchId = branchId, Details = rows, Total = b2bTotal });
            }

            // ─── B2C ────────────────────────────────────────────────────────────────
            if (normalizedBillType == "B2C")
            {
                // B2C: one row per invoice per rate (customers without GSTIN + walk-in)
                var b2cRows = new List<Gstr1B2CDetailDto>();
                int b2cNo = 1;
                var b2cVendors = await GetVendorPartiesAsync(sales.Select(s => s.VendorId));

                foreach (var s in sales)
                {
                    var hasGstin = s.CustomerId.HasValue && s.CustomerId.Value > 0
                        && customers.TryGetValue(s.CustomerId.Value, out var cust)
                        && !string.IsNullOrWhiteSpace(cust.GSTIN);
                    if (hasGstin) continue; // skip B2B

                    var customerName = (s.CustomerId.HasValue && s.CustomerId.Value > 0 && customers.ContainsKey(s.CustomerId.Value))
                                        ? customers[s.CustomerId.Value].Name
                                        : VendorOf(b2cVendors, s.VendorId)?.Name ?? "Walk-in Customer";
                    var sBranchName = BranchNameOf(s.BranchId);
                    var place   = (s.CustomerId.HasValue && s.CustomerId.Value > 0 && customers.ContainsKey(s.CustomerId.Value))
                                    ? (!string.IsNullOrWhiteSpace(customers[s.CustomerId.Value].Location) ? customers[s.CustomerId.Value].Location! : sBranchName)
                                    : sBranchName;
                    var invType  = s.SaleType == "localsale" ? "Local Sale" : "Regular";
                    // IGST/VAT = single tax amount; GST and legacy null = CGST/SGST split
                    var isIgst   = (s.TaxType ?? "").ToUpper() is "IGST" or "VAT";
                    var invoiceDate  = s.BillDates ?? s.InvoiceDate ?? s.CreatedAt;
                    var invoiceNo    = s.BillNo ?? s.InvoiceNumber ?? s.Id.ToString();
                    var invoiceValue = Math.Round(s.Total ?? 0m, 2);

                    foreach (var rateGroup in s.SalesItems!
                        .GroupBy(si => Math.Round(si.TaxPercent, 0)))
                    {
                        var taxableValue  = Math.Round(rateGroup.Sum(si => si.Amount - si.Tax), 2);
                        var totalTax      = Math.Round(rateGroup.Sum(si => si.Tax), 2);
                        var integratedTax = isIgst ? totalTax : 0m;
                        var centralTax    = isIgst ? 0m : Math.Round(totalTax / 2, 2);
                        var stateTax      = isIgst ? 0m : Math.Round(totalTax / 2, 2);

                        b2cRows.Add(new Gstr1B2CDetailDto
                        {
                            No             = b2cNo++,
                            InvoiceNumber  = invoiceNo,
                            InvoiceDate    = invoiceDate,
                            InvoiceValue   = invoiceValue,
                            CustomerName   = customerName,
                            BranchId       = s.BranchId,
                            BranchName     = sBranchName,
                            InvoiceType    = invType,
                            PlaceOfSupply  = place,
                            Rate           = (decimal)rateGroup.Key,
                            TaxableValue   = taxableValue,
                            IntegratedTax  = integratedTax,
                            CentralTax     = centralTax,
                            StateUTTax     = stateTax,
                            CessAmount     = 0m,
                            TotalTaxAmt    = Math.Round(integratedTax + centralTax + stateTax, 2),
                            ECommerceGSTIN = string.Empty
                        });
                    }
                }

                var b2cTotal = new
                {
                    TaxableValue  = Math.Round(b2cRows.Sum(r => r.TaxableValue),  2),
                    IntegratedTax = Math.Round(b2cRows.Sum(r => r.IntegratedTax), 2),
                    CentralTax    = Math.Round(b2cRows.Sum(r => r.CentralTax),    2),
                    StateUTTax    = Math.Round(b2cRows.Sum(r => r.StateUTTax),    2),
                    CessAmount    = Math.Round(b2cRows.Sum(r => r.CessAmount),    2),
                    TotalTaxAmt   = Math.Round(b2cRows.Sum(r => r.TotalTaxAmt),   2)
                };
                return Ok(new { BillType = "B2C", FromDate = startDate, ToDate = endDate, BranchId = branchId, Details = b2cRows, Total = b2cTotal });
            }

            // ─── HSN-B2B / HSN-B2C ──────────────────────────────────────────────────
            if (normalizedBillType == "HSN-B2B" || normalizedBillType == "HSN-B2C")
            {
                bool isB2B = normalizedBillType == "HSN-B2B";

                var hsnItems = new List<(string HSN, string Description, string UQC, decimal Qty, decimal TotalValue, decimal TaxableValue, decimal GstPercent, bool IsIgst, decimal Tax)>();

                foreach (var s in sales)
                {
                    var hasGstin = s.CustomerId.HasValue && s.CustomerId.Value > 0
                        && customers.TryGetValue(s.CustomerId.Value, out var cust)
                        && !string.IsNullOrWhiteSpace(cust.GSTIN);

                    if (isB2B && !hasGstin) continue;
                    if (!isB2B && hasGstin) continue;

                    // IGST/VAT = single tax amount; GST and legacy null = CGST/SGST split
                    var isIgst = (s.TaxType ?? "").ToUpper() is "IGST" or "VAT";

                    foreach (var si in s.SalesItems!)
                    {
                        var hsn  = si.Item?.HSNCode ?? string.Empty;
                        var desc = si.Item?.ItemName ?? si.CustomItemName ?? string.Empty;
                        var uqc  = si.Item?.Unit ?? "NOS";
                        var totalVal    = Math.Round(si.Amount, 2);
                        var taxableVal  = Math.Round(si.Amount - si.Tax, 2);

                        hsnItems.Add((hsn, desc, uqc, si.Quantity, totalVal, taxableVal, Math.Round(si.TaxPercent, 0), isIgst, si.Tax));
                    }
                }

                var hsnRows = hsnItems
                    .GroupBy(x => new { x.HSN, x.Description, x.UQC, x.GstPercent, x.IsIgst })
                    .Select((g, idx) =>
                    {
                        var taxableValue  = Math.Round(g.Sum(x => x.TaxableValue), 2);
                        var totalTax      = Math.Round(g.Sum(x => x.Tax), 2);
                        var integratedTax = g.Key.IsIgst ? totalTax : 0m;
                        var centralTax    = g.Key.IsIgst ? 0m : Math.Round(totalTax / 2, 2);
                        var stateTax      = g.Key.IsIgst ? 0m : Math.Round(totalTax / 2, 2);
                        return new Gstr1HsnDetailDto
                        {
                            No            = idx + 1,
                            HSN           = g.Key.HSN,
                            Description   = g.Key.Description,
                            UQC           = g.Key.UQC,
                            TotalQuantity = Math.Round(g.Sum(x => x.Qty), 3),
                            TotalValue    = Math.Round(g.Sum(x => x.TotalValue), 2),
                            TaxableValue  = taxableValue,
                            GstPercent    = g.Key.GstPercent,
                            IntegratedTax = integratedTax,
                            CentralTax    = centralTax,
                            StateUTTax    = stateTax,
                            CessAmount    = 0m,
                            TotalTaxAmt   = Math.Round(integratedTax + centralTax + stateTax, 2)
                        };
                    }).ToList();

                var hsnTotal = new
                {
                    TotalQuantity = Math.Round(hsnRows.Sum(r => r.TotalQuantity), 3),
                    TotalValue    = Math.Round(hsnRows.Sum(r => r.TotalValue),    2),
                    TaxableValue  = Math.Round(hsnRows.Sum(r => r.TaxableValue),  2),
                    IntegratedTax = Math.Round(hsnRows.Sum(r => r.IntegratedTax), 2),
                    CentralTax    = Math.Round(hsnRows.Sum(r => r.CentralTax),    2),
                    StateUTTax    = Math.Round(hsnRows.Sum(r => r.StateUTTax),    2),
                    CessAmount    = Math.Round(hsnRows.Sum(r => r.CessAmount),    2),
                    TotalTaxAmt   = Math.Round(hsnRows.Sum(r => r.TotalTaxAmt),   2)
                };
                return Ok(new { BillType = normalizedBillType, FromDate = startDate, ToDate = endDate, BranchId = branchId, Details = hsnRows, Total = hsnTotal });
            }

            return BadRequest(new { message = "Invalid billType. Accepted values: B2B, B2C, HSN-B2B, HSN-B2C" });
        }

        /// <summary>
        /// Get Closing Stock Report - Shows current stock position with optional filters
        /// </summary>
        /// <param name="toDate">Report as of date (defaults to current date)</param>
        /// <param name="productId">Filter by specific product/item</param>
        /// <param name="categoryId">Filter by category</param>
        /// <param name="manufacturerId">Filter by manufacturer</param>
        /// <param name="branchId">Filter by branch</param>
        /// <param name="includeZeroStock">Include items with zero stock (default: true)</param>
        [HttpGet("ClosingStock")]
        public async Task<IActionResult> GetClosingStockReport(
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? productId = null,
            [FromQuery] int? categoryId = null,
            [FromQuery] int? manufacturerId = null,
            [FromQuery] int? branchId = null,
            [FromQuery] bool includeZeroStock = true)
        {
            // Report date - end of the specified day
            var reportDate = toDate?.Date.AddDays(1).AddSeconds(-1) ?? DateTime.Now;

            // Get tenant branch - use provided branchId or fall back to user's branch
            var tenantBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = (branchId.HasValue && branchId.Value > 0) ? branchId : tenantBranchId;

            // Start with items query - include variants for Feature variant support
            var itemsQuery = _db.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Manufacturer)
                .Include(i => i.Variants)
                .AsQueryable();

            // Apply filters
            if (productId.HasValue && productId.Value > 0)
            {
                itemsQuery = itemsQuery.Where(i => i.Id == productId.Value);
            }

            if (categoryId.HasValue && categoryId.Value > 0)
            {
                itemsQuery = itemsQuery.Where(i => i.CategoryId == categoryId.Value);
            }

            if (manufacturerId.HasValue && manufacturerId.Value > 0)
            {
                itemsQuery = itemsQuery.Where(i => i.ManufacturerId == manufacturerId.Value);
            }

            // Apply branch filter (from parameter or user's assigned branch)
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                itemsQuery = itemsQuery.Where(i => i.BranchId == effectiveBranchId.Value);
            }

            // Get all items with their details (including variants for Feature type)
            var items = await itemsQuery
                .OrderBy(i => i.ItemCode)
                .Select(i => new
                {
                    i.Id,
                    i.ItemCode,
                    i.ItemName,
                    i.Unit,
                    i.MRP,
                    i.PurchaseRate,
                    i.PurchaseInclusive,
                    i.Tax,
                    i.Stock,
                    i.CategoryId,
                    CategoryName = i.Category != null ? i.Category.CategoryName : null,
                    i.ManufacturerId,
                    ManufacturerName = i.Manufacturer != null ? i.Manufacturer.Name : null,
                    i.HasVariants,
                    i.VariantType,
                    Variants = i.Variants != null ? i.Variants.Where(v => v.IsActive).Select(v => new
                    {
                        v.Id,
                        v.Name,
                        v.Stock,
                        v.MRP,
                        v.PurchaseRate,
                        v.Tax
                    }).ToList() : null
                })
                .ToListAsync();

            var itemIds = items.Select(i => i.Id).ToList();
            var variantIds = items
                .Where(i => i.HasVariants && i.VariantType == Domain.Enums.VariantType.Feature && i.Variants != null)
                .SelectMany(i => i.Variants!.Select(v => v.Id))
                .ToList();

            // Get inventory batches for weighted average cost calculation
            // Filter by batches created before or on the report date
            var storeId = _tenantService.GetCurrentStoreId();
            var batchesQuery = _db.InventoryBatches
                .Where(b => itemIds.Contains(b.ItemId) && b.CreatedAt <= reportDate);

            if (storeId.HasValue)
            {
                batchesQuery = batchesQuery.Where(b => b.StoreId == storeId.Value);
            }

            // Apply branch filter to batches (from parameter or user's assigned branch)
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                batchesQuery = batchesQuery.Where(b => b.BranchId == effectiveBranchId.Value);
            }

            var batches = await batchesQuery
                .GroupBy(b => new { b.ItemId, b.VariantId })
                .Select(g => new
                {
                    g.Key.ItemId,
                    g.Key.VariantId,
                    TotalQuantity = g.Sum(b => b.RemainingQuantity),
                    TotalValue = g.Sum(b => b.RemainingQuantity * b.CostRate),
                    WeightedAvgCost = g.Sum(b => b.RemainingQuantity) > 0
                        ? g.Sum(b => b.RemainingQuantity * b.CostRate) / g.Sum(b => b.RemainingQuantity)
                        : g.Average(b => b.CostRate) // Use average cost if all batches depleted
                })
                .ToListAsync();

            // Create lookup dictionaries for batches
            var itemBatches = batches
                .Where(b => b.VariantId == null)
                .ToDictionary(x => x.ItemId);
            var variantBatches = batches
                .Where(b => b.VariantId != null)
                .ToDictionary(x => x.VariantId!.Value);

            // Map to DTOs - including Feature variants as separate line items
            var details = new List<ClosingStockDetailDto>();
            
            foreach (var item in items)
            {
                // Check if this is a Feature variant item
                if (item.HasVariants && item.VariantType == Domain.Enums.VariantType.Feature && item.Variants != null && item.Variants.Any())
                {
                    // Feature variants: Show each variant as a separate line item
                    foreach (var variant in item.Variants)
                    {
                        var variantBatchData = variantBatches.GetValueOrDefault(variant.Id);
                        
                        // Stock count comes from variant.Stock (ground truth)
                        // Batches are used only for weighted average cost
                        var quantity = variant.Stock;
                        
                        // Determine purchase rate for this variant
                        decimal pRate;
                        if (variantBatchData != null && variantBatchData.WeightedAvgCost > 0)
                        {
                            // Batch CostRate is already stored as base cost (exclusive of GST)
                            pRate = variantBatchData.WeightedAvgCost;
                        }
                        else
                        {
                            // No batches or zero cost batches - use variant's purchase rate or fall back to item's
                            var variantPurchaseRate = variant.PurchaseRate ?? item.PurchaseRate;
                            var variantTax = variant.Tax ?? item.Tax;
                            
                            // If PurchaseInclusive, extract base rate by removing tax
                            if (item.PurchaseInclusive && variantTax > 0)
                            {
                                pRate = variantPurchaseRate / (1 + variantTax / 100m);
                            }
                            else
                            {
                                pRate = variantPurchaseRate;
                            }
                        }
                        
                        // Stock value = quantity * purchase rate
                        var stockValue = Math.Round(quantity * pRate, 2);
                        
                        details.Add(new ClosingStockDetailDto
                        {
                            SlNo = 0, // Will be set after filtering
                            ItemId = item.Id,
                            VariantId = variant.Id,
                            ItemCode = item.ItemCode,
                            ItemName = item.ItemName,
                            VariantName = variant.Name,
                            Unit = item.Unit ?? "Pcs",
                            MRP = Math.Round(variant.MRP ?? item.MRP, 2),
                            Quantity = Math.Round(quantity, 2),
                            PRate = Math.Round(pRate, 2),
                            StockValue = stockValue
                        });
                    }
                }
                else
                {
                    // Simple item or Qty variant: Show parent item only
                    var batchData = itemBatches.GetValueOrDefault(item.Id);
                    
                    // Stock count comes from item.Stock (ground truth)
                    // Batches are used only for weighted average cost
                    var quantity = item.Stock;
                    
                    // Use weighted average cost from batches (already base cost)
                    // If no batches or batch cost is 0, fall back to purchase rate
                    decimal pRate;
                    if (batchData != null && batchData.WeightedAvgCost > 0)
                    {
                        // Batch CostRate is already stored as base cost (exclusive of GST)
                        pRate = batchData.WeightedAvgCost;
                    }
                    else
                    {
                        // No batches or zero cost batches - use item's purchase rate
                        // If PurchaseInclusive, extract base rate by removing tax
                        if (item.PurchaseInclusive && item.Tax > 0)
                        {
                            pRate = item.PurchaseRate / (1 + item.Tax / 100m);
                        }
                        else
                        {
                            pRate = item.PurchaseRate;
                        }
                    }
                    
                    // Stock value = quantity * purchase rate (can be negative for negative stock)
                    var stockValue = Math.Round(quantity * pRate, 2);

                    details.Add(new ClosingStockDetailDto
                    {
                        SlNo = 0, // Will be set after filtering
                        ItemId = item.Id,
                        VariantId = null,
                        ItemCode = item.ItemCode,
                        ItemName = item.ItemName,
                        VariantName = null, // No variant for simple items
                        Unit = item.Unit ?? "Pcs",
                        MRP = Math.Round(item.MRP, 2),
                        Quantity = Math.Round(quantity, 2),
                        PRate = Math.Round(pRate, 2),
                        StockValue = stockValue
                    });
                }
            }

            // Optionally filter out zero stock items
            if (!includeZeroStock)
            {
                details = details.Where(d => d.Quantity != 0).ToList();
            }

            // Set serial numbers after filtering
            for (int i = 0; i < details.Count; i++)
            {
                details[i].SlNo = i + 1;
            }

            // Calculate totals
            var total = new ClosingStockTotalDto
            {
                TotalQuantity = Math.Round(details.Sum(d => d.Quantity), 2),
                TotalPRate = details.Any(d => d.Quantity > 0) 
                    ? Math.Round(details.Where(d => d.Quantity > 0).Sum(d => d.Quantity * d.PRate) / details.Where(d => d.Quantity > 0).Sum(d => d.Quantity), 2)
                    : 0m, // Weighted average PRate
                TotalStockValue = Math.Round(details.Sum(d => d.StockValue), 2)
            };

            return Ok(new ClosingStockResponse
            {
                ToDate = reportDate,
                ProductId = productId,
                CategoryId = categoryId,
                ManufacturerId = manufacturerId,
                BranchId = effectiveBranchId,
                Details = details,
                Total = total
            });
        }

        /// <summary>
        /// Voucher History Report - PaymentVoucher and/or ReceiptVoucher entries with date and branch filters.
        /// </summary>
        /// </summary>
        [HttpGet("VoucherHistory")]
        public async Task<IActionResult> GetVoucherHistory(
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? branchId = null,
            [FromQuery] string voucherType = "All", // All | PaymentVoucher | ReceiptVoucher
            [FromQuery] int? ledgerId = null,
            [FromQuery] string? paymentMethod = "All") // All | Cash | Bank (Bank = BANK, CHEQUE, UPI — anything not CASH)
        {
            var method = string.IsNullOrWhiteSpace(paymentMethod) ? "all" : paymentMethod.Trim().ToLower();
            if (method != "all" && method != "cash" && method != "bank")
                return BadRequest(new { message = "paymentMethod must be All, Cash or Bank" });

            var storeId = _tenantService.GetCurrentStoreId();
            var tenantBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = (branchId.HasValue && branchId.Value > 0) ? branchId : tenantBranchId;

            var from = fromDate?.Date ?? DateTime.Now.Date;
            var to   = toDate?.Date.AddDays(1).AddTicks(-1) ?? DateTime.Now.Date.AddDays(1).AddTicks(-1);

            // Resolve ledger name if filter is applied
            string? ledgerName = null;
            if (ledgerId.HasValue && ledgerId.Value > 0)
            {
                ledgerName = await _db.Ledgers
                    .Where(l => l.Id == ledgerId.Value)
                    .Select(l => l.Title)
                    .FirstOrDefaultAsync();
            }

            var rows = new List<VoucherHistoryRowDto>();
            int slNo = 1;

            var type = voucherType?.Trim().ToLower();

            // --- Payment Vouchers ---
            if (type == "all" || type == "paymentvoucher")
            {
                var pvQuery = _db.PaymentVouchers
                    .Include(p => p.Branch)
                    .Include(p => p.Entries).ThenInclude(e => e.Ledger)
                    .Where(p => p.VoucherDate >= from && p.VoucherDate <= to);

                if (storeId.HasValue)
                    pvQuery = pvQuery.Where(p => p.StoreId == storeId.Value);
                if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                    pvQuery = pvQuery.Where(p => p.BranchId == effectiveBranchId.Value);
                if (ledgerId.HasValue && ledgerId.Value > 0)
                    pvQuery = pvQuery.Where(p => p.Entries.Any(e => e.LedgerId == ledgerId.Value));
                if (method == "cash")
                    pvQuery = pvQuery.Where(p => p.PaymentMethod.ToUpper() == "CASH");
                else if (method == "bank")
                    pvQuery = pvQuery.Where(p => p.PaymentMethod.ToUpper() != "CASH");

                var pvList = await pvQuery.OrderBy(p => p.VoucherDate).ThenBy(p => p.VoucherNo).ToListAsync();

                foreach (var pv in pvList)
                {
                    rows.Add(new VoucherHistoryRowDto
                    {
                        SlNo          = slNo++,
                        VoucherType   = "PaymentVoucher",
                        VoucherId     = pv.PaymentVoucherId,
                        VoucherNo     = pv.VoucherNo,
                        VoucherDate   = pv.VoucherDate,
                        PaymentMethod = pv.PaymentMethod,
                        BranchName    = pv.Branch?.BranchName ?? string.Empty,
                        TotalAmount   = pv.TotalAmount,
                        Remarks       = pv.Remarks,
                        EntryLedgerIds = pv.Entries.Select(e => e.LedgerId).Distinct().ToList(),
                        Entries       = pv.Entries.Select(e => new VoucherEntryDto
                        {
                            LedgerName = e.Ledger?.Title ?? string.Empty,
                            Narration  = e.Narration,
                            Amount     = e.Amount
                        }).ToList()
                    });
                }
            }

            // --- Receipt Vouchers ---
            if (type == "all" || type == "receiptvoucher")
            {
                var rvQuery = _db.ReceiptVouchers
                    .Include(r => r.Branch)
                    .Include(r => r.Entries).ThenInclude(e => e.Ledger)
                    .Where(r => r.VoucherDate >= from && r.VoucherDate <= to);

                if (storeId.HasValue)
                    rvQuery = rvQuery.Where(r => r.StoreId == storeId.Value);
                if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                    rvQuery = rvQuery.Where(r => r.BranchId == effectiveBranchId.Value);
                if (ledgerId.HasValue && ledgerId.Value > 0)
                    rvQuery = rvQuery.Where(r => r.Entries.Any(e => e.LedgerId == ledgerId.Value));
                if (method == "cash")
                    rvQuery = rvQuery.Where(r => r.PaymentMethod.ToUpper() == "CASH");
                else if (method == "bank")
                    rvQuery = rvQuery.Where(r => r.PaymentMethod.ToUpper() != "CASH");

                var rvList = await rvQuery.OrderBy(r => r.VoucherDate).ThenBy(r => r.VoucherNo).ToListAsync();

                foreach (var rv in rvList)
                {
                    rows.Add(new VoucherHistoryRowDto
                    {
                        SlNo          = slNo++,
                        VoucherType   = "ReceiptVoucher",
                        VoucherId     = rv.ReceiptVoucherId,
                        VoucherNo     = rv.VoucherNo,
                        VoucherDate   = rv.VoucherDate,
                        PaymentMethod = rv.PaymentMethod,
                        BranchName    = rv.Branch?.BranchName ?? string.Empty,
                        TotalAmount   = rv.TotalAmount,
                        Remarks       = rv.Remarks,
                        EntryLedgerIds = rv.Entries.Select(e => e.LedgerId).Distinct().ToList(),
                        Entries       = rv.Entries.Select(e => new VoucherEntryDto
                        {
                            LedgerName = e.Ledger?.Title ?? string.Empty,
                            Narration  = e.Narration,
                            Amount     = e.Amount
                        }).ToList()
                    });
                }
            }

            // Calculate outstanding balance from actual ledger balances (JournalEntryDetails)
            var allLedgerIds = rows.SelectMany(r => r.EntryLedgerIds).Distinct().ToList();
            var ledgerBalances = await _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => allLedgerIds.Contains(jed.LedgerId)
                    && jed.JournalEntry!.StoreId == storeId)
                .GroupBy(jed => jed.LedgerId)
                .Select(g => new { LedgerId = g.Key, Balance = g.Sum(jed => jed.DebitAmount - jed.CreditAmount) })
                .ToDictionaryAsync(x => x.LedgerId, x => x.Balance);

            foreach (var row in rows)
            {
                row.OutstandingBalance = row.EntryLedgerIds
                    .Where(id => ledgerBalances.ContainsKey(id))
                    .Sum(id => ledgerBalances[id]);
            }

            return Ok(new VoucherHistoryResponse
            {
                FromDate    = from.Date,
                ToDate      = to.Date,
                BranchId    = effectiveBranchId,
                VoucherType = voucherType ?? "All",
                PaymentMethod = string.IsNullOrWhiteSpace(paymentMethod) ? "All" : paymentMethod,
                LedgerId    = ledgerId,
                LedgerName  = ledgerName,
                TotalPaymentAmount  = rows.Where(r => r.VoucherType == "PaymentVoucher").Sum(r => r.TotalAmount),
                TotalReceiptAmount  = rows.Where(r => r.VoucherType == "ReceiptVoucher").Sum(r => r.TotalAmount),
                Rows        = rows
            });
        }

        [HttpGet("VoucherDetail")]
        public async Task<IActionResult> GetVoucherDetail([FromQuery] int voucherId, [FromQuery] string? voucherType = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            // PaymentVoucher and ReceiptVoucher ids are independent, so the same id can exist in both
            // tables. voucherType disambiguates which table to load; without it we fall back to
            // receipt-first lookup for backward compatibility.
            var normalizedType = voucherType?.Trim().ToLower();
            var searchReceipt = normalizedType != "paymentvoucher";
            var searchPayment = normalizedType != "receiptvoucher";

            // Search ReceiptVoucher first
            var rv = searchReceipt ? await _db.ReceiptVouchers
                .Include(r => r.Branch)
                .Include(r => r.PaymentLedger)
                .Include(r => r.Entries).ThenInclude(e => e.Ledger)
                .FirstOrDefaultAsync(r => r.ReceiptVoucherId == voucherId
                    && (!storeId.HasValue || r.StoreId == storeId.Value)) : null;

            if (rv != null)
            {
                var ledgerIds = rv.Entries.Select(e => e.LedgerId).Distinct().ToList();
                var outstanding = await _db.JournalEntryDetails
                    .Include(jed => jed.JournalEntry)
                    .Where(jed => ledgerIds.Contains(jed.LedgerId)
                        && jed.JournalEntry!.StoreId == storeId)
                    .GroupBy(jed => jed.LedgerId)
                    .Select(g => new { LedgerId = g.Key, Balance = g.Sum(jed => jed.DebitAmount - jed.CreditAmount) })
                    .ToDictionaryAsync(x => x.LedgerId, x => x.Balance);

                return Ok(new VoucherDetailResponse
                {
                    VoucherId = rv.ReceiptVoucherId,
                    VoucherType = "ReceiptVoucher",
                    VoucherNo = rv.VoucherNo,
                    VoucherDate = rv.VoucherDate,
                    PaymentMethod = rv.PaymentMethod,
                    TransactionType = rv.TransactionType,
                    BranchId = rv.BranchId,
                    BranchName = rv.Branch?.BranchName ?? string.Empty,
                    PaymentLedgerId = rv.PaymentLedgerId,
                    PaymentLedgerName = rv.PaymentLedger?.Title ?? string.Empty,
                    TotalAmount = rv.TotalAmount,
                    OutstandingBalance = ledgerIds.Where(id => outstanding.ContainsKey(id)).Sum(id => outstanding[id]),
                    Remarks = rv.Remarks,
                    CreatedDate = rv.CreatedDate,
                    Entries = rv.Entries.Select(e => new VoucherDetailEntryDto
                    {
                        EntryId = e.ReceiptVoucherEntryId,
                        LedgerId = e.LedgerId,
                        LedgerName = e.Ledger?.Title ?? string.Empty,
                        Narration = e.Narration,
                        Amount = e.Amount
                    }).ToList()
                });
            }

            // Search PaymentVoucher
            var pv = searchPayment ? await _db.PaymentVouchers
                .Include(p => p.Branch)
                .Include(p => p.PaymentLedger)
                .Include(p => p.Entries).ThenInclude(e => e.Ledger)
                .FirstOrDefaultAsync(p => p.PaymentVoucherId == voucherId
                    && (!storeId.HasValue || p.StoreId == storeId.Value)) : null;

            if (pv != null)
            {
                var ledgerIds = pv.Entries.Select(e => e.LedgerId).Distinct().ToList();
                var outstanding = await _db.JournalEntryDetails
                    .Include(jed => jed.JournalEntry)
                    .Where(jed => ledgerIds.Contains(jed.LedgerId)
                        && jed.JournalEntry!.StoreId == storeId)
                    .GroupBy(jed => jed.LedgerId)
                    .Select(g => new { LedgerId = g.Key, Balance = g.Sum(jed => jed.DebitAmount - jed.CreditAmount) })
                    .ToDictionaryAsync(x => x.LedgerId, x => x.Balance);

                return Ok(new VoucherDetailResponse
                {
                    VoucherId = pv.PaymentVoucherId,
                    VoucherType = "PaymentVoucher",
                    VoucherNo = pv.VoucherNo,
                    VoucherDate = pv.VoucherDate,
                    PaymentMethod = pv.PaymentMethod,
                    TransactionType = pv.TransactionType,
                    BranchId = pv.BranchId,
                    BranchName = pv.Branch?.BranchName ?? string.Empty,
                    PaymentLedgerId = pv.PaymentLedgerId,
                    PaymentLedgerName = pv.PaymentLedger?.Title ?? string.Empty,
                    TotalAmount = pv.TotalAmount,
                    OutstandingBalance = ledgerIds.Where(id => outstanding.ContainsKey(id)).Sum(id => outstanding[id]),
                    Remarks = pv.Remarks,
                    CreatedDate = pv.CreatedDate,
                    Entries = pv.Entries.Select(e => new VoucherDetailEntryDto
                    {
                        EntryId = e.PaymentVoucherEntryId,
                        LedgerId = e.LedgerId,
                        LedgerName = e.Ledger?.Title ?? string.Empty,
                        Narration = e.Narration,
                        Amount = e.Amount
                    }).ToList()
                });
            }

            return NotFound(new { message = "Voucher not found." });
        }

        /// <summary>
        /// Negative Stock Report - items/variants whose current stock is below zero.
        /// </summary>
        [HttpGet("NegativeStock")]
        public async Task<IActionResult> GetNegativeStockReport(
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? branchId = null)
        {
            var tenantBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = (branchId.HasValue && branchId.Value > 0) ? branchId : tenantBranchId;

            var itemsQuery = _db.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Variants)
                .AsQueryable();

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
                itemsQuery = itemsQuery.Where(i => i.BranchId == effectiveBranchId.Value);

            var items = await itemsQuery
                .OrderBy(i => i.ItemCode)
                .Select(i => new
                {
                    i.Id,
                    i.ItemCode,
                    i.ItemName,
                    i.Unit,
                    i.Stock,
                    i.SalesRate,
                    i.PurchaseRate,
                    i.HasVariants,
                    i.VariantType,
                    CategoryName = i.Category != null ? i.Category.CategoryName : null,
                    Variants = i.Variants != null
                        ? i.Variants.Where(v => v.IsActive).Select(v => new
                        {
                            v.Id, v.Name, v.Stock, v.SaleRate, v.PurchaseRate
                        }).ToList()
                        : null
                })
                .ToListAsync();

            var rows = new List<NegativeStockRowDto>();

            foreach (var item in items)
            {
                if (item.HasVariants && item.VariantType == Domain.Enums.VariantType.Feature && item.Variants != null)
                {
                    foreach (var v in item.Variants.Where(v => v.Stock < 0))
                    {
                        rows.Add(new NegativeStockRowDto
                        {
                            ItemId       = item.Id,
                            VariantId    = v.Id,
                            ItemCode     = item.ItemCode,
                            ItemName     = item.ItemName,
                            VariantName  = v.Name,
                            Unit         = item.Unit ?? "Pcs",
                            Category     = item.CategoryName,
                            Stock        = Math.Round(v.Stock, 2),
                            SaleRate     = Math.Round(v.SaleRate ?? item.SalesRate, 2),
                            PurchaseRate = Math.Round(v.PurchaseRate ?? item.PurchaseRate, 2)
                        });
                    }
                }
                else if (item.Stock < 0)
                {
                    rows.Add(new NegativeStockRowDto
                    {
                        ItemId       = item.Id,
                        VariantId    = null,
                        ItemCode     = item.ItemCode,
                        ItemName     = item.ItemName,
                        VariantName  = null,
                        Unit         = item.Unit ?? "Pcs",
                        Category     = item.CategoryName,
                        Stock        = Math.Round(item.Stock, 2),
                        SaleRate     = Math.Round(item.SalesRate, 2),
                        PurchaseRate = Math.Round(item.PurchaseRate, 2)
                    });
                }
            }

            for (int i = 0; i < rows.Count; i++) rows[i].SlNo = i + 1;

            return Ok(new NegativeStockResponse
            {
                ToDate   = toDate?.Date ?? DateTime.Now.Date,
                BranchId = effectiveBranchId,
                TotalItems = rows.Count,
                Rows     = rows
            });
        }

        /// <summary>
        /// Get Stock Manufacturer-wise Report - Shows stock for items by manufacturer
        /// </summary>
        /// <param name="manufacturerId">Filter by manufacturer (required)</param>
        /// <param name="toDate">Report as of date (defaults to current date)</param>
        /// <param name="branchId">Filter by branch</param>
        /// <param name="includeZeroStock">Include items with zero stock (default: true)</param>
        [HttpGet("StockManufacturer")]
        public async Task<IActionResult> GetStockManufacturerReport(
            [FromQuery] int? manufacturerId = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? branchId = null,
            [FromQuery] bool includeZeroStock = true)
        {
            // Report date - end of the specified day
            var reportDate = toDate?.Date.AddDays(1).AddSeconds(-1) ?? DateTime.Now;

            // Get tenant branch - use provided branchId or fall back to user's branch
            var tenantBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = (branchId.HasValue && branchId.Value > 0) ? branchId : tenantBranchId;

            // Start with items query - include variants for Feature variant support
            var itemsQuery = _db.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Manufacturer)
                .Include(i => i.Variants)
                .AsQueryable();

            // Apply manufacturer filter
            if (manufacturerId.HasValue && manufacturerId.Value > 0)
            {
                itemsQuery = itemsQuery.Where(i => i.ManufacturerId == manufacturerId.Value);
            }

            // Apply branch filter (from parameter or user's assigned branch)
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                itemsQuery = itemsQuery.Where(i => i.BranchId == effectiveBranchId.Value);
            }

            // Get all items with their details (including variants for Feature type)
            var items = await itemsQuery
                .OrderBy(i => i.ItemCode)
                .Select(i => new
                {
                    i.Id,
                    i.ItemCode,
                    i.ItemName,
                    i.Unit,
                    i.MRP,
                    i.PurchaseRate,
                    i.PurchaseInclusive,
                    i.Tax,
                    i.Stock,
                    i.ManufacturerId,
                    ManufacturerName = i.Manufacturer != null ? i.Manufacturer.Name : null,
                    i.HasVariants,
                    i.VariantType,
                    Variants = i.Variants != null ? i.Variants.Where(v => v.IsActive).Select(v => new
                    {
                        v.Id,
                        v.Name,
                        v.Stock,
                        v.MRP,
                        v.PurchaseRate,
                        v.Tax
                    }).ToList() : null
                })
                .ToListAsync();

            var itemIds = items.Select(i => i.Id).ToList();

            // Get inventory batches for weighted average cost calculation
            var storeId = _tenantService.GetCurrentStoreId();
            var batchesQuery = _db.InventoryBatches
                .Where(b => itemIds.Contains(b.ItemId) && b.CreatedAt <= reportDate);

            if (storeId.HasValue)
            {
                batchesQuery = batchesQuery.Where(b => b.StoreId == storeId.Value);
            }

            // Apply branch filter to batches (from parameter or user's assigned branch)
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                batchesQuery = batchesQuery.Where(b => b.BranchId == effectiveBranchId.Value);
            }

            var batches = await batchesQuery
                .GroupBy(b => new { b.ItemId, b.VariantId })
                .Select(g => new
                {
                    g.Key.ItemId,
                    g.Key.VariantId,
                    TotalQuantity = g.Sum(b => b.RemainingQuantity),
                    WeightedAvgCost = g.Sum(b => b.RemainingQuantity) > 0
                        ? g.Sum(b => b.RemainingQuantity * b.CostRate) / g.Sum(b => b.RemainingQuantity)
                        : g.Average(b => b.CostRate)
                })
                .ToListAsync();

            // Create lookup dictionaries for batches
            var itemBatches = batches
                .Where(b => b.VariantId == null)
                .ToDictionary(x => x.ItemId);
            var variantBatches = batches
                .Where(b => b.VariantId != null)
                .ToDictionary(x => x.VariantId!.Value);

            // Get manufacturer name for response (with tenant filter)
            string? manufacturerName = null;
            if (manufacturerId.HasValue && manufacturerId.Value > 0)
            {
                var manufacturerQuery = _db.Manufacturers.AsQueryable();
                if (storeId.HasValue)
                {
                    manufacturerQuery = manufacturerQuery.Where(m => m.StoreId == storeId.Value);
                }
                manufacturerName = await manufacturerQuery
                    .Where(m => m.Id == manufacturerId.Value)
                    .Select(m => m.Name)
                    .FirstOrDefaultAsync();
            }

            // Map to DTOs - including Feature variants as separate line items
            var details = new List<StockManufacturerDetailDto>();

            foreach (var item in items)
            {
                // Check if this is a Feature variant item
                if (item.HasVariants && item.VariantType == Domain.Enums.VariantType.Feature && item.Variants != null && item.Variants.Any())
                {
                    // Feature variants: Show each variant as a separate line item
                    foreach (var variant in item.Variants)
                    {
                        var variantBatchData = variantBatches.GetValueOrDefault(variant.Id);
                        
                        // Authoritative live stock; batches are used only for weighted-average cost.
                        var quantity = variant.Stock;
                        
                        decimal pRate;
                        if (variantBatchData != null)
                        {
                            pRate = variantBatchData.WeightedAvgCost;
                        }
                        else
                        {
                            var variantPurchaseRate = variant.PurchaseRate ?? item.PurchaseRate;
                            var variantTax = variant.Tax ?? item.Tax;
                            
                            if (item.PurchaseInclusive && variantTax > 0)
                            {
                                pRate = variantPurchaseRate / (1 + variantTax / 100m);
                            }
                            else
                            {
                                pRate = variantPurchaseRate;
                            }
                        }
                        
                        var stockValue = Math.Round(quantity * pRate, 2);
                        
                        details.Add(new StockManufacturerDetailDto
                        {
                            SlNo = 0,
                            ItemId = item.Id,
                            VariantId = variant.Id,
                            ItemCode = item.ItemCode,
                            ItemName = item.ItemName,
                            VariantName = variant.Name,
                            Quantity = Math.Round(quantity, 2),
                            Unit = item.Unit ?? "Pcs",
                            PRate = Math.Round(pRate, 2),
                            StockValue = stockValue
                        });
                    }
                }
                else
                {
                    // Simple item or Qty variant: Show parent item only
                    var batchData = itemBatches.GetValueOrDefault(item.Id);
                    
                    // Authoritative live stock; batches are used only for weighted-average cost.
                    var quantity = item.Stock;
                    
                    decimal pRate;
                    if (batchData != null)
                    {
                        pRate = batchData.WeightedAvgCost;
                    }
                    else
                    {
                        if (item.PurchaseInclusive && item.Tax > 0)
                        {
                            pRate = item.PurchaseRate / (1 + item.Tax / 100m);
                        }
                        else
                        {
                            pRate = item.PurchaseRate;
                        }
                    }
                    
                    var stockValue = Math.Round(quantity * pRate, 2);

                    details.Add(new StockManufacturerDetailDto
                    {
                        SlNo = 0,
                        ItemId = item.Id,
                        VariantId = null,
                        ItemCode = item.ItemCode,
                        ItemName = item.ItemName,
                        VariantName = null,
                        Quantity = Math.Round(quantity, 2),
                        Unit = item.Unit ?? "Pcs",
                        PRate = Math.Round(pRate, 2),
                        StockValue = stockValue
                    });
                }
            }

            // Optionally filter out zero stock items
            if (!includeZeroStock)
            {
                details = details.Where(d => d.Quantity != 0).ToList();
            }

            // Set serial numbers after filtering
            for (int i = 0; i < details.Count; i++)
            {
                details[i].SlNo = i + 1;
            }

            // Calculate totals
            var total = new StockManufacturerTotalDto
            {
                TotalQuantity = Math.Round(details.Sum(d => d.Quantity), 2),
                TotalPRate = details.Any(d => d.Quantity > 0) 
                    ? Math.Round(details.Where(d => d.Quantity > 0).Sum(d => d.Quantity * d.PRate) / details.Where(d => d.Quantity > 0).Sum(d => d.Quantity), 2)
                    : 0m,
                TotalStockValue = Math.Round(details.Sum(d => d.StockValue), 2)
            };

            return Ok(new StockManufacturerResponse
            {
                ToDate = reportDate,
                ManufacturerId = manufacturerId,
                ManufacturerName = manufacturerName,
                BranchId = effectiveBranchId,
                Details = details,
                Total = total
            });
        }

        /// <summary>
        /// Get Stock History Report - Shows all stock movements for a product
        /// </summary>
        /// <param name="productId">Filter by product/item (required)</param>
        /// <param name="fromDate">Start date for the report</param>
        /// <param name="toDate">End date for the report (defaults to current date)</param>
        /// <param name="branchId">Filter by branch</param>
        [HttpGet("StockHistory")]
        public async Task<IActionResult> GetStockHistoryReport(
            [FromQuery] int productId,
            [FromQuery] int? variantId = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? branchId = null)
        {
            if (productId <= 0)
            {
                return BadRequest("Product ID is required");
            }

            // Date range - default fromDate to financial year start (April 1) if not provided
            var now = DateTime.Now;
            var financialYearStart = now.Month >= 4 
                ? new DateTime(now.Year, 4, 1) 
                : new DateTime(now.Year - 1, 4, 1);
            var startDate = fromDate?.Date ?? financialYearStart;
            var endDate = toDate?.Date.AddDays(1).AddSeconds(-1) ?? now;

            // Get tenant info
            var storeId = _tenantService.GetCurrentStoreId();
            var tenantBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = (branchId.HasValue && branchId.Value > 0) ? branchId : tenantBranchId;

            // Get product info
            var product = await _db.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Variants)
                .Where(i => i.Id == productId)
                .Select(i => new { i.Id, i.ItemCode, i.ItemName, Variants = i.Variants != null ? i.Variants.Select(v => new { v.Id, v.Name }).ToList() : null })
                .FirstOrDefaultAsync();

            if (product == null)
            {
                return NotFound("Product not found");
            }

            // Get variant name if variantId is provided
            string? variantName = null;
            if (variantId.HasValue && product.Variants != null)
            {
                variantName = product.Variants.FirstOrDefault(v => v.Id == variantId.Value)?.Name;
            }

            var transactions = new List<StockHistoryDetailDto>();

            // 1. Get Purchases (Quantity In)
            var purchasesQuery = _db.PurchaseItems
                .Include(pi => pi.PurchaseHeader)
                .ThenInclude(ph => ph!.Vendor)
                .Where(pi => pi.ItemId == productId 
                    && pi.PurchaseHeader != null 
                    && pi.PurchaseHeader.InvoiceDate >= startDate 
                    && pi.PurchaseHeader.InvoiceDate <= endDate);

            // Filter by variant if specified
            if (variantId.HasValue)
            {
                purchasesQuery = purchasesQuery.Where(pi => pi.VariantId == variantId.Value);
            }

            if (storeId.HasValue)
            {
                purchasesQuery = purchasesQuery.Where(pi => pi.PurchaseHeader!.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                purchasesQuery = purchasesQuery.Where(pi => pi.PurchaseHeader!.BranchId == effectiveBranchId.Value);
            }

            var purchases = await purchasesQuery
                .Select(pi => new
                {
                    InvoiceDate = pi.PurchaseHeader!.InvoiceDate,
                    InvoiceType = pi.PurchaseHeader.PurchaseType == "localpurchase" ? "LocalPurchase" : "Purchase",
                    InvoiceNo = pi.PurchaseHeader.InvoiceNumber ?? pi.PurchaseHeader.PurchaseId.ToString(),
                    Party = pi.PurchaseHeader.Vendor != null 
                        ? pi.PurchaseHeader.Vendor.VendorName ?? pi.PurchaseHeader.Vendor.VendorCode 
                        : "Walk-in Vendor",
                    QuantityIn = pi.Quantity,
                    QuantityOut = 0m
                })
                .ToListAsync();

            transactions.AddRange(purchases.Select(p => new StockHistoryDetailDto
            {
                InvoiceDate = p.InvoiceDate,
                InvoiceType = p.InvoiceType,
                InvoiceNo = p.InvoiceNo,
                Party = p.Party,
                QuantityIn = Math.Round(p.QuantityIn, 2),
                QuantityOut = 0m
            }));

            // 2. Get Purchase Returns (Quantity Out)
            var purchaseReturnsQuery = _db.PurchaseReturnItems
                .Include(pri => pri.PurchaseReturn)
                .ThenInclude(pr => pr!.Vendor)
                .Where(pri => pri.ItemId == productId 
                    && pri.PurchaseReturn != null 
                    && pri.PurchaseReturn.ReturnDate >= startDate 
                    && pri.PurchaseReturn.ReturnDate <= endDate);

            // Filter by variant if specified
            if (variantId.HasValue)
            {
                purchaseReturnsQuery = purchaseReturnsQuery.Where(pri => pri.VariantId == variantId.Value);
            }

            if (storeId.HasValue)
            {
                purchaseReturnsQuery = purchaseReturnsQuery.Where(pri => pri.PurchaseReturn!.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                purchaseReturnsQuery = purchaseReturnsQuery.Where(pri => pri.PurchaseReturn!.BranchId == effectiveBranchId.Value);
            }

            var purchaseReturns = await purchaseReturnsQuery
                .Select(pri => new
                {
                    InvoiceDate = pri.PurchaseReturn!.ReturnDate,
                    InvoiceType = "PurchaseReturn",
                    InvoiceNo = pri.PurchaseReturn.ReturnNumber,
                    Party = pri.PurchaseReturn.Vendor != null 
                        ? pri.PurchaseReturn.Vendor.VendorName ?? pri.PurchaseReturn.Vendor.VendorCode 
                        : "Walk-in Vendor",
                    QuantityIn = 0m,
                    QuantityOut = pri.Quantity
                })
                .ToListAsync();

            transactions.AddRange(purchaseReturns.Select(pr => new StockHistoryDetailDto
            {
                InvoiceDate = pr.InvoiceDate,
                InvoiceType = pr.InvoiceType,
                InvoiceNo = pr.InvoiceNo,
                Party = pr.Party,
                QuantityIn = 0m,
                QuantityOut = Math.Round(pr.QuantityOut, 2)
            }));

            // 3. Get Sales (Quantity Out)
            var salesQuery = _db.SalesItems
                .Include(si => si.SalesHeader)
                .Where(si => si.ItemId == productId 
                    && si.SalesHeader != null 
                    && (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate 
                    && (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate);

            // Filter by variant if specified
            if (variantId.HasValue)
            {
                salesQuery = salesQuery.Where(si => si.VariantId == variantId.Value);
            }

            if (storeId.HasValue)
            {
                salesQuery = salesQuery.Where(si => si.SalesHeader!.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                salesQuery = salesQuery.Where(si => si.SalesHeader!.BranchId == effectiveBranchId.Value);
            }

            var salesData = await salesQuery
                .Select(si => new
                {
                    InvoiceDate = si.SalesHeader!.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt,
                    InvoiceNo = si.SalesHeader.BillNo ?? si.SalesHeader.InvoiceNumber ?? si.SalesHeader.Id.ToString(),
                    si.SalesHeader.CustomerId,
                    si.SalesHeader.VendorId,
                    SaleType = si.SalesHeader.SaleType,
                    QuantityOut = (decimal)si.Quantity
                })
                .ToListAsync();

            // Get customer names for sales
            var salesCustomerIds = salesData.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var salesCustomers = await _db.Customers
                .Where(c => salesCustomerIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Name ?? c.CustomersId ?? "");

            var salesVendors = await GetVendorPartiesAsync(salesData.Select(s => s.VendorId));

            transactions.AddRange(salesData.Select(s => new StockHistoryDetailDto
            {
                InvoiceDate = s.InvoiceDate,
                InvoiceType = s.SaleType == "localsale" ? "LocalSales" : "Sales",
                InvoiceNo = s.InvoiceNo,
                Party = s.CustomerId.HasValue && salesCustomers.ContainsKey(s.CustomerId.Value)
                    ? salesCustomers[s.CustomerId.Value]
                    : VendorOf(salesVendors, s.VendorId)?.Name ?? "Walk-in Customer",
                QuantityIn = 0m,
                QuantityOut = Math.Round(s.QuantityOut, 2)
            }));

            // 4. Get Sales Returns (Quantity In)
            var salesReturnsQuery = _db.SalesReturnItems
                .Include(sri => sri.SalesReturnHeader)
                .Where(sri => sri.ItemId == productId 
                    && sri.SalesReturnHeader != null 
                    && sri.SalesReturnHeader.ReturnDate >= startDate 
                    && sri.SalesReturnHeader.ReturnDate <= endDate);

            // Filter by variant if specified
            if (variantId.HasValue)
            {
                salesReturnsQuery = salesReturnsQuery.Where(sri => sri.VariantId == variantId.Value);
            }

            if (storeId.HasValue)
            {
                salesReturnsQuery = salesReturnsQuery.Where(sri => sri.SalesReturnHeader!.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                salesReturnsQuery = salesReturnsQuery.Where(sri => sri.SalesReturnHeader!.BranchId == effectiveBranchId.Value);
            }

            var salesReturnsData = await salesReturnsQuery
                .Select(sri => new
                {
                    InvoiceDate = sri.SalesReturnHeader!.ReturnDate,
                    InvoiceNo = sri.SalesReturnHeader.ReturnNumber,
                    sri.SalesReturnHeader.CustomerId,
                    QuantityIn = sri.Quantity
                })
                .ToListAsync();

            // Get customer names for sales returns
            var returnCustomerIds = salesReturnsData.Where(sr => sr.CustomerId.HasValue).Select(sr => sr.CustomerId!.Value).Distinct().ToList();
            var returnCustomers = returnCustomerIds.Any() 
                ? await _db.Customers
                    .Where(c => returnCustomerIds.Contains(c.Id))
                    .ToDictionaryAsync(c => c.Id, c => c.CustomersId ?? c.Name)
                : new Dictionary<int, string>();

            transactions.AddRange(salesReturnsData.Select(sr => new StockHistoryDetailDto
            {
                InvoiceDate = sr.InvoiceDate,
                InvoiceType = "SalesReturn",
                InvoiceNo = sr.InvoiceNo,
                Party = sr.CustomerId.HasValue && returnCustomers.ContainsKey(sr.CustomerId.Value)
                    ? returnCustomers[sr.CustomerId.Value]
                    : "Walk-in Customer",
                QuantityIn = Math.Round(sr.QuantityIn, 2),
                QuantityOut = 0m
            }));

            // 5. Get Recipe Consumption (Quantity Out - raw material used in recipes)
            var recipeConsumptionQuery = _db.RecipeConsumptionLogs
                .Include(rc => rc.SoldItem)
                .Where(rc => rc.RawItemId == productId
                    && rc.ConsumedAt >= startDate
                    && rc.ConsumedAt <= endDate);

            if (storeId.HasValue)
            {
                recipeConsumptionQuery = recipeConsumptionQuery.Where(rc => rc.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                recipeConsumptionQuery = recipeConsumptionQuery.Where(rc => rc.BranchId == effectiveBranchId.Value);
            }

            var recipeConsumptions = await recipeConsumptionQuery.ToListAsync();

            transactions.AddRange(recipeConsumptions.Select(rc => new StockHistoryDetailDto
            {
                InvoiceDate = rc.ConsumedAt,
                InvoiceType = "RecipeConsumption",
                InvoiceNo = rc.BillNo ?? "",
                Party = rc.SoldItem?.ItemName ?? "Recipe Item",
                QuantityIn = 0m,
                QuantityOut = Math.Round(rc.QuantityDeducted, 2)
            }));

            // 6. Get Receipt Notes (Quantity In - stock received)
            var receiptNoteQuery = _db.ReceiptNoteItems
                .Include(rni => rni.ReceiptNote)
                .Where(rni => rni.ItemId == productId
                    && rni.ReceiptNote != null
                    && rni.ReceiptNote.Date >= startDate
                    && rni.ReceiptNote.Date <= endDate);

            if (variantId.HasValue)
            {
                receiptNoteQuery = receiptNoteQuery.Where(rni => rni.VariantId == variantId.Value);
            }

            if (storeId.HasValue)
            {
                receiptNoteQuery = receiptNoteQuery.Where(rni => rni.ReceiptNote!.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                receiptNoteQuery = receiptNoteQuery.Where(rni => rni.ReceiptNote!.BranchId == effectiveBranchId.Value);
            }

            var receiptNotes = await receiptNoteQuery
                .Select(rni => new
                {
                    InvoiceDate = rni.ReceiptNote!.Date,
                    InvoiceNo = rni.ReceiptNote.RNNumber,
                    Party = rni.ReceiptNote.Reason ?? "Receipt Note",
                    QuantityIn = rni.ReceiptQty
                })
                .ToListAsync();

            transactions.AddRange(receiptNotes.Select(rn => new StockHistoryDetailDto
            {
                InvoiceDate = rn.InvoiceDate,
                InvoiceType = "ReceiptNote",
                InvoiceNo = rn.InvoiceNo,
                Party = rn.Party,
                QuantityIn = Math.Round(rn.QuantityIn, 2),
                QuantityOut = 0m
            }));

            // 7. Get Delivery Item Notes (Quantity Out - wastage/expiry)
            var deliveryItemNoteQuery = _db.DeliveryItemNoteItems
                .Include(din => din.DeliveryItemNote)
                .Where(din => din.ItemId == productId
                    && din.DeliveryItemNote != null
                    && din.DeliveryItemNote.Date >= startDate
                    && din.DeliveryItemNote.Date <= endDate);

            if (variantId.HasValue)
            {
                deliveryItemNoteQuery = deliveryItemNoteQuery.Where(din => din.VariantId == variantId.Value);
            }

            if (storeId.HasValue)
            {
                deliveryItemNoteQuery = deliveryItemNoteQuery.Where(din => din.DeliveryItemNote!.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                deliveryItemNoteQuery = deliveryItemNoteQuery.Where(din => din.DeliveryItemNote!.BranchId == effectiveBranchId.Value);
            }

            var deliveryItemNotes = await deliveryItemNoteQuery
                .Select(din => new
                {
                    InvoiceDate = din.DeliveryItemNote!.Date,
                    InvoiceNo = din.DeliveryItemNote.DINNumber,
                    Party = din.DeliveryItemNote.Reason ?? "Delivery Item Note",
                    QuantityOut = din.WastageQty
                })
                .ToListAsync();

            transactions.AddRange(deliveryItemNotes.Select(din => new StockHistoryDetailDto
            {
                InvoiceDate = din.InvoiceDate,
                InvoiceType = "DeliveryItemNote",
                InvoiceNo = din.InvoiceNo,
                Party = din.Party,
                QuantityIn = 0m,
                QuantityOut = Math.Round(din.QuantityOut, 2)
            }));

            // 8. Production Final Products (Quantity In - production output)
            var productionInQuery = _db.ProductionFinalProductItems
                .Include(fp => fp.ProductionEntry)
                .Where(fp => fp.ItemId == productId
                    && fp.ProductionEntry != null
                    && fp.ProductionEntry.Date >= startDate
                    && fp.ProductionEntry.Date <= endDate);

            if (variantId.HasValue)
            {
                productionInQuery = productionInQuery.Where(fp => fp.VariantId == variantId.Value);
            }

            if (storeId.HasValue)
            {
                productionInQuery = productionInQuery.Where(fp => fp.ProductionEntry!.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                productionInQuery = productionInQuery.Where(fp => fp.ProductionEntry!.BranchId == effectiveBranchId.Value);
            }

            var productionInItems = await productionInQuery
                .Select(fp => new
                {
                    InvoiceDate = fp.ProductionEntry!.Date,
                    InvoiceNo = fp.ProductionEntry.PENumber,
                    Party = "Production",
                    QuantityIn = fp.Qty
                })
                .ToListAsync();

            transactions.AddRange(productionInItems.Select(pi => new StockHistoryDetailDto
            {
                InvoiceDate = pi.InvoiceDate,
                InvoiceType = "ProductionIn",
                InvoiceNo = pi.InvoiceNo,
                Party = pi.Party,
                QuantityIn = Math.Round(pi.QuantityIn, 2),
                QuantityOut = 0m
            }));

            // 9. Production Raw Materials (Quantity Out - production consumption)
            var productionOutQuery = _db.ProductionRawMaterialItems
                .Include(rm => rm.ProductionEntry)
                .Where(rm => rm.ItemId == productId
                    && rm.ProductionEntry != null
                    && rm.ProductionEntry.Date >= startDate
                    && rm.ProductionEntry.Date <= endDate);

            if (variantId.HasValue)
            {
                productionOutQuery = productionOutQuery.Where(rm => rm.VariantId == variantId.Value);
            }

            if (storeId.HasValue)
            {
                productionOutQuery = productionOutQuery.Where(rm => rm.ProductionEntry!.StoreId == storeId.Value);
            }

            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                productionOutQuery = productionOutQuery.Where(rm => rm.ProductionEntry!.BranchId == effectiveBranchId.Value);
            }

            var productionOutItems = await productionOutQuery
                .Select(rm => new
                {
                    InvoiceDate = rm.ProductionEntry!.Date,
                    InvoiceNo = rm.ProductionEntry.PENumber,
                    Party = "Production",
                    QuantityOut = rm.Qty
                })
                .ToListAsync();

            transactions.AddRange(productionOutItems.Select(po => new StockHistoryDetailDto
            {
                InvoiceDate = po.InvoiceDate,
                InvoiceType = "ProductionOut",
                InvoiceNo = po.InvoiceNo,
                Party = po.Party,
                QuantityIn = 0m,
                QuantityOut = Math.Round(po.QuantityOut, 2)
            }));

            // Sort by date and invoice number
            var sortedTransactions = transactions
                .OrderBy(t => t.InvoiceDate)
                .ThenBy(t => t.InvoiceNo)
                .ToList();

            // Calculate totals
            var total = new StockHistoryTotalDto
            {
                TotalQuantityIn = Math.Round(sortedTransactions.Sum(t => t.QuantityIn), 2),
                TotalQuantityOut = Math.Round(sortedTransactions.Sum(t => t.QuantityOut), 2)
            };

            return Ok(new StockHistoryResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                ProductId = productId,
                ProductCode = product.ItemCode,
                ProductName = product.ItemName,
                VariantId = variantId,
                VariantName = variantName,
                BranchId = effectiveBranchId,
                Details = sortedTransactions,
                Total = total
            });
        }

        /// <summary>
        /// Get Stock Category-wise Report - Shows stock for items by category
        /// </summary>
        /// <param name="categoryId">Filter by category</param>
        /// <param name="toDate">Report as of date (defaults to current date)</param>
        /// <param name="branchId">Filter by branch</param>
        /// <param name="includeZeroStock">Include items with zero stock (default: true)</param>
        [HttpGet("StockCategory")]
        public async Task<IActionResult> GetStockCategoryReport(
            [FromQuery] int? categoryId = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? branchId = null,
            [FromQuery] bool includeZeroStock = true)
        {
            // Report date - end of the specified day
            var reportDate = toDate?.Date.AddDays(1).AddSeconds(-1) ?? DateTime.Now;

            // Get tenant info
            var storeId = _tenantService.GetCurrentStoreId();
            var tenantBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = (branchId.HasValue && branchId.Value > 0) ? branchId : tenantBranchId;

            // Start with items query - include variants for Feature variant support
            var itemsQuery = _db.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Variants)
                .AsQueryable();

            // Apply category filter
            if (categoryId.HasValue && categoryId.Value > 0)
            {
                itemsQuery = itemsQuery.Where(i => i.CategoryId == categoryId.Value);
            }

            // Apply branch filter (from parameter or user's assigned branch)
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                itemsQuery = itemsQuery.Where(i => i.BranchId == effectiveBranchId.Value);
            }

            // Get all items with their details (including variants for Feature type)
            var items = await itemsQuery
                .OrderBy(i => i.ItemCode)
                .Select(i => new
                {
                    i.Id,
                    i.ItemCode,
                    i.ItemName,
                    i.Unit,
                    i.MRP,
                    i.PurchaseRate,
                    i.PurchaseInclusive,
                    i.Tax,
                    i.Stock,
                    i.CategoryId,
                    CategoryName = i.Category != null ? i.Category.CategoryName : null,
                    i.HasVariants,
                    i.VariantType,
                    Variants = i.Variants != null ? i.Variants.Where(v => v.IsActive).Select(v => new
                    {
                        v.Id,
                        v.Name,
                        v.Stock,
                        v.MRP,
                        v.PurchaseRate,
                        v.Tax
                    }).ToList() : null
                })
                .ToListAsync();

            var itemIds = items.Select(i => i.Id).ToList();

            // Get inventory batches for weighted average cost calculation
            var batchesQuery = _db.InventoryBatches
                .Where(b => itemIds.Contains(b.ItemId) && b.CreatedAt <= reportDate);

            if (storeId.HasValue)
            {
                batchesQuery = batchesQuery.Where(b => b.StoreId == storeId.Value);
            }

            // Apply branch filter to batches
            if (effectiveBranchId.HasValue && effectiveBranchId.Value > 0)
            {
                batchesQuery = batchesQuery.Where(b => b.BranchId == effectiveBranchId.Value);
            }

            var batches = await batchesQuery
                .GroupBy(b => new { b.ItemId, b.VariantId })
                .Select(g => new
                {
                    g.Key.ItemId,
                    g.Key.VariantId,
                    TotalQuantity = g.Sum(b => b.RemainingQuantity),
                    WeightedAvgCost = g.Sum(b => b.RemainingQuantity) > 0
                        ? g.Sum(b => b.RemainingQuantity * b.CostRate) / g.Sum(b => b.RemainingQuantity)
                        : g.Average(b => b.CostRate)
                })
                .ToListAsync();

            // Create lookup dictionaries for batches
            var itemBatches = batches
                .Where(b => b.VariantId == null)
                .ToDictionary(x => x.ItemId);
            var variantBatches = batches
                .Where(b => b.VariantId != null)
                .ToDictionary(x => x.VariantId!.Value);

            // Get category name for response (with tenant filter)
            string? categoryName = null;
            if (categoryId.HasValue && categoryId.Value > 0)
            {
                var categoryQuery = _db.Categories.AsQueryable();
                if (storeId.HasValue)
                {
                    categoryQuery = categoryQuery.Where(c => c.StoreId == storeId.Value);
                }
                categoryName = await categoryQuery
                    .Where(c => c.Id == categoryId.Value)
                    .Select(c => c.CategoryName)
                    .FirstOrDefaultAsync();
            }

            // Map to DTOs - including Feature variants as separate line items
            var details = new List<StockCategoryDetailDto>();

            foreach (var item in items)
            {
                // Check if this is a Feature variant item
                if (item.HasVariants && item.VariantType == Domain.Enums.VariantType.Feature && item.Variants != null && item.Variants.Any())
                {
                    // Feature variants: Show each variant as a separate line item
                    foreach (var variant in item.Variants)
                    {
                        var variantBatchData = variantBatches.GetValueOrDefault(variant.Id);
                        
                        // Authoritative live stock; batches are used only for weighted-average cost.
                        var quantity = variant.Stock;
                        
                        decimal pRate;
                        if (variantBatchData != null)
                        {
                            pRate = variantBatchData.WeightedAvgCost;
                        }
                        else
                        {
                            var variantPurchaseRate = variant.PurchaseRate ?? item.PurchaseRate;
                            var variantTax = variant.Tax ?? item.Tax;
                            
                            if (item.PurchaseInclusive && variantTax > 0)
                            {
                                pRate = variantPurchaseRate / (1 + variantTax / 100m);
                            }
                            else
                            {
                                pRate = variantPurchaseRate;
                            }
                        }
                        
                        var stockValue = Math.Round(quantity * pRate, 2);
                        
                        details.Add(new StockCategoryDetailDto
                        {
                            SlNo = 0,
                            ItemId = item.Id,
                            VariantId = variant.Id,
                            ItemCode = item.ItemCode,
                            ItemName = item.ItemName,
                            VariantName = variant.Name,
                            Quantity = Math.Round(quantity, 2),
                            Unit = item.Unit ?? "Pcs",
                            PRate = Math.Round(pRate, 2),
                            StockValue = stockValue
                        });
                    }
                }
                else
                {
                    // Simple item or Qty variant: Show parent item only
                    var batchData = itemBatches.GetValueOrDefault(item.Id);
                    
                    // Authoritative live stock; batches are used only for weighted-average cost.
                    var quantity = item.Stock;
                    
                    decimal pRate;
                    if (batchData != null)
                    {
                        pRate = batchData.WeightedAvgCost;
                    }
                    else
                    {
                        if (item.PurchaseInclusive && item.Tax > 0)
                        {
                            pRate = item.PurchaseRate / (1 + item.Tax / 100m);
                        }
                        else
                        {
                            pRate = item.PurchaseRate;
                        }
                    }
                    
                    var stockValue = Math.Round(quantity * pRate, 2);

                    details.Add(new StockCategoryDetailDto
                    {
                        SlNo = 0,
                        ItemId = item.Id,
                        VariantId = null,
                        ItemCode = item.ItemCode,
                        ItemName = item.ItemName,
                        VariantName = null,
                        Quantity = Math.Round(quantity, 2),
                        Unit = item.Unit ?? "Pcs",
                        PRate = Math.Round(pRate, 2),
                        StockValue = stockValue
                    });
                }
            }

            // Optionally filter out zero stock items
            if (!includeZeroStock)
            {
                details = details.Where(d => d.Quantity != 0).ToList();
            }

            // Set serial numbers after filtering
            for (int i = 0; i < details.Count; i++)
            {
                details[i].SlNo = i + 1;
            }

            // Calculate totals
            var total = new StockCategoryTotalDto
            {
                TotalQuantity = Math.Round(details.Sum(d => d.Quantity), 2),
                TotalPRate = details.Any(d => d.Quantity > 0) 
                    ? Math.Round(details.Where(d => d.Quantity > 0).Sum(d => d.Quantity * d.PRate) / details.Where(d => d.Quantity > 0).Sum(d => d.Quantity), 2)
                    : 0m,
                TotalStockValue = Math.Round(details.Sum(d => d.StockValue), 2)
            };

            return Ok(new StockCategoryResponse
            {
                ToDate = reportDate,
                CategoryId = categoryId,
                CategoryName = categoryName,
                BranchId = effectiveBranchId,
                Details = details,
                Total = total
            });
        }

        /// <summary>
        /// Get daily income and expense summary with percentage change and trend compared to yesterday
        /// </summary>
        /// <param name="branchId">Branch ID to filter by</param>
        /// <param name="date">The date for the summary (defaults to today)</param>
        [HttpGet("DailySummary")]
        public async Task<ActionResult<DailySummaryResponse>> GetDailySummary(
            [FromQuery] int? branchId,
            [FromQuery] DateTime? date) 
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var today = (date ?? DateTimeHelper.Now(_tenantService.GetCountryCode())).Date;
            var yesterday = today.AddDays(-1);

            // === SHOP OPENING TIME ===
            TimeSpan? shopOpeningTime = null;
            if (effectiveBranchId.HasValue)
            {
                var generalSettings = await _db.GeneralSettings
                    .Where(gs => gs.StoreId == storeId && gs.BranchId == effectiveBranchId.Value)
                    .FirstOrDefaultAsync();
                shopOpeningTime = generalSettings?.ShopOpeningTime;
            }

            // Business day window: opening time → opening time + 24h
            // Determine which business day we're in based on current time vs opening time
            DateTime todayStart, todayEnd, yesterdayStart, yesterdayEnd;
            if (shopOpeningTime.HasValue)
            {
                var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
                var isToday = today == now.Date;
                var currentTimeBeforeOpening = isToday && now.TimeOfDay < shopOpeningTime.Value;

                if (currentTimeBeforeOpening)
                {
                    // Haven't reached today's opening time yet — still in yesterday's business day
                    todayStart     = yesterday.Add(shopOpeningTime.Value);
                    todayEnd       = today.Add(shopOpeningTime.Value).AddTicks(-1);
                    yesterdayStart = yesterday.AddDays(-1).Add(shopOpeningTime.Value);
                    yesterdayEnd   = yesterday.Add(shopOpeningTime.Value).AddTicks(-1);
                }
                else
                {
                    // Past today's opening time (or historical date) — new business day
                    todayStart     = today.Add(shopOpeningTime.Value);
                    todayEnd       = today.AddDays(1).Add(shopOpeningTime.Value).AddTicks(-1);
                    yesterdayStart = yesterday.Add(shopOpeningTime.Value);
                    yesterdayEnd   = today.Add(shopOpeningTime.Value).AddTicks(-1);
                }
            }
            else
            {
                todayStart     = today;
                todayEnd       = today.AddDays(1).AddTicks(-1);
                yesterdayStart = yesterday;
                yesterdayEnd   = yesterday.AddDays(1).AddTicks(-1);
            }

            // === INCOME ===
            // Today's POS Sales (SalesHeaders with Active status)
            var todayPosSales = await _db.SalesHeaders
                .Where(s => s.StoreId == storeId
                    && (!effectiveBranchId.HasValue || s.BranchId == effectiveBranchId)
                    && s.Status == Domain.Enums.InvoiceStatus.Active
                    && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= todayStart
                    && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= todayEnd)
                .SumAsync(s => s.Total ?? 0m);

            // Today's Receipt Vouchers (Credit)
            var todayReceiptVouchers = await _db.ReceiptVouchers
                .Where(r => r.StoreId == storeId
                    && (!effectiveBranchId.HasValue || r.BranchId == effectiveBranchId)
                    && r.TransactionType == "Credit"
                    && r.VoucherDate >= todayStart
                    && r.VoucherDate <= todayEnd)
                .SumAsync(r => r.TotalAmount);

            var todayIncome = todayPosSales + todayReceiptVouchers;

            // Today's Room Payments
            var todayRoomPayments = await _db.GuestCheckInPayments
                .Where(p => p.GuestCheckIn != null
                    && p.GuestCheckIn.StoreId == storeId
                    && (!effectiveBranchId.HasValue || p.GuestCheckIn.BranchId == effectiveBranchId)
                    && p.PaidAt >= todayStart
                    && p.PaidAt <= todayEnd)
                .SumAsync(p => p.Amount);

            todayIncome += todayRoomPayments;

            // Yesterday's POS Sales
            var yesterdayPosSales = await _db.SalesHeaders
                .Where(s => s.StoreId == storeId
                    && (!effectiveBranchId.HasValue || s.BranchId == effectiveBranchId)
                    && s.Status == Domain.Enums.InvoiceStatus.Active
                    && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) >= yesterdayStart
                    && (s.BillDates ?? s.InvoiceDate ?? s.CreatedAt) <= yesterdayEnd)
                .SumAsync(s => s.Total ?? 0m);

            // Yesterday's Receipt Vouchers (Credit)
            var yesterdayReceiptVouchers = await _db.ReceiptVouchers
                .Where(r => r.StoreId == storeId
                    && (!effectiveBranchId.HasValue || r.BranchId == effectiveBranchId)
                    && r.TransactionType == "Credit"
                    && r.VoucherDate >= yesterdayStart
                    && r.VoucherDate <= yesterdayEnd)
                .SumAsync(r => r.TotalAmount);

            var yesterdayIncome = yesterdayPosSales + yesterdayReceiptVouchers;

            // Yesterday's Room Payments
            var yesterdayRoomPayments = await _db.GuestCheckInPayments
                .Where(p => p.GuestCheckIn != null
                    && p.GuestCheckIn.StoreId == storeId
                    && (!effectiveBranchId.HasValue || p.GuestCheckIn.BranchId == effectiveBranchId)
                    && p.PaidAt >= yesterdayStart
                    && p.PaidAt <= yesterdayEnd)
                .SumAsync(p => p.Amount);

            yesterdayIncome += yesterdayRoomPayments;

            // Income percentage and trend
            decimal incomePercentage = 0;
            bool incomeUptrend = true;
            if (yesterdayIncome != 0)
            {
                incomePercentage = Math.Round(((todayIncome - yesterdayIncome) / yesterdayIncome) * 100, 2);
            }
            incomeUptrend = todayIncome >= yesterdayIncome;

            // === EXPENSE ===
            // Today's Purchases
            var todayPurchases = await _db.PurchaseHeaders
                .Where(p => p.StoreId == storeId
                    && (!effectiveBranchId.HasValue || p.BranchId == effectiveBranchId)
                    && p.InvoiceDate >= todayStart
                    && p.InvoiceDate <= todayEnd)
                .SumAsync(p => p.GrandTotal);

            // Today's Payment Vouchers (Debit)
            var todayPaymentVouchers = await _db.PaymentVouchers
                .Where(p => p.StoreId == storeId
                    && (!effectiveBranchId.HasValue || p.BranchId == effectiveBranchId)
                    && p.TransactionType == "Debit"
                    && p.VoucherDate >= todayStart
                    && p.VoucherDate <= todayEnd)
                .SumAsync(p => p.TotalAmount);

            // Today's Purchase Returns (reduce expense)
            var todayPurchaseReturns = await _db.PurchaseReturns
                .Where(pr => pr.StoreId == storeId
                    && (!effectiveBranchId.HasValue || pr.BranchId == effectiveBranchId)
                    && pr.ReturnDate >= todayStart
                    && pr.ReturnDate <= todayEnd)
                .SumAsync(pr => pr.GrandTotal);

            var todayExpense = todayPurchases + todayPaymentVouchers - todayPurchaseReturns;

            // Yesterday's Purchases
            var yesterdayPurchases = await _db.PurchaseHeaders
                .Where(p => p.StoreId == storeId
                    && (!effectiveBranchId.HasValue || p.BranchId == effectiveBranchId)
                    && p.InvoiceDate >= yesterdayStart
                    && p.InvoiceDate <= yesterdayEnd)
                .SumAsync(p => p.GrandTotal);

            // Yesterday's Payment Vouchers (Debit)
            var yesterdayPaymentVouchers = await _db.PaymentVouchers
                .Where(p => p.StoreId == storeId
                    && (!effectiveBranchId.HasValue || p.BranchId == effectiveBranchId)
                    && p.TransactionType == "Debit"
                    && p.VoucherDate >= yesterdayStart
                    && p.VoucherDate <= yesterdayEnd)
                .SumAsync(p => p.TotalAmount);

            // Yesterday's Purchase Returns (reduce expense)
            var yesterdayPurchaseReturns = await _db.PurchaseReturns
                .Where(pr => pr.StoreId == storeId
                    && (!effectiveBranchId.HasValue || pr.BranchId == effectiveBranchId)
                    && pr.ReturnDate >= yesterdayStart
                    && pr.ReturnDate <= yesterdayEnd)
                .SumAsync(pr => pr.GrandTotal);

            var yesterdayExpense = yesterdayPurchases + yesterdayPaymentVouchers - yesterdayPurchaseReturns;

            // Expense percentage and trend
            decimal expensePercentage = 0;
            bool expenseUptrend = false;
            if (yesterdayExpense != 0)
            {
                expensePercentage = Math.Round(((todayExpense - yesterdayExpense) / yesterdayExpense) * 100, 2);
            }
            expenseUptrend = todayExpense >= yesterdayExpense;

            // Room Revenue percentage and trend
            decimal roomRevenuePercentage = 0;
            bool roomRevenueUptrend = true;
            if (yesterdayRoomPayments != 0)
            {
                roomRevenuePercentage = Math.Round(((todayRoomPayments - yesterdayRoomPayments) / yesterdayRoomPayments) * 100, 2);
            }
            roomRevenueUptrend = todayRoomPayments >= yesterdayRoomPayments;

            return Ok(new DailySummaryResponse
            {
                Income = new DailySummaryItemDto
                {
                    Amount = todayIncome,
                    Percentage = Math.Min(Math.Abs(incomePercentage), 100),
                    Uptrend = incomeUptrend
                },
                Expense = new DailySummaryItemDto
                {
                    Amount = todayExpense,
                    Percentage = Math.Min(Math.Abs(expensePercentage), 100),
                    Uptrend = expenseUptrend
                },
                RoomRevenue = new DailySummaryItemDto
                {
                    Amount = todayRoomPayments,
                    Percentage = Math.Min(Math.Abs(roomRevenuePercentage), 100),
                    Uptrend = roomRevenueUptrend
                }
            });
        }

        /// <summary>
        /// Get Day End Report with sales summary and cash flow details
        /// </summary>
        /// <param name="date">The date for the report (defaults to today)</param>
        /// <param name="branchId">Optional branch filter (null for all branches)</param>
        [HttpGet("DayEndReport")]
        public async Task<ActionResult<BillingManagementSystem.Application.Dtos.Reports.DayEndReportDto>> GetDayEndReport(
            [FromQuery] DateTime? date,
            [FromQuery] int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var reportDate = date?.Date ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            // ================= SHOP TIMES =================
            // Fetch shop opening time from GeneralSettings for this branch
            TimeSpan? shopOpeningTime = null;

            if (branchId.HasValue)
            {
                var generalSettings = await _db.GeneralSettings
                    .Where(gs => gs.StoreId == storeId && gs.BranchId == branchId.Value)
                    .FirstOrDefaultAsync();

                shopOpeningTime = generalSettings?.ShopOpeningTime;
            }

            // Calculate the business day window based on shop opening time
            // Business day = Opening time to next day's opening time (full 24 hours, no gaps)
            DateTime businessDayStart, businessDayEnd;

            if (shopOpeningTime.HasValue)
            {
                // Full 24-hour window: 9:00 AM today → 8:59:59.999 AM next day
                businessDayStart = reportDate.Add(shopOpeningTime.Value);
                businessDayEnd = reportDate.AddDays(1).Add(shopOpeningTime.Value).AddTicks(-1);
            }
            else
            {
                // No shop times configured - use midnight to midnight (legacy behavior)
                businessDayStart = reportDate;
                businessDayEnd = reportDate.AddDays(1).AddTicks(-1);
            }

            // Determine if day end closing is allowed
            // Must wait until the business day window has elapsed (next day's opening time)
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            bool canCloseDayEnd = now > businessDayEnd;

            // Check CLOSE_DAY_END permission
            if (canCloseDayEnd)
            {
                var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
                if (!string.IsNullOrEmpty(userId))
                {
                    var hasCloseDayEndPermission = await _permissionService.HasPermissionAsync(userId, "CLOSE_DAY_END", branchId);
                    canCloseDayEnd = hasCloseDayEndPermission;
                }
            }

            // ================= SALES SUMMARY =================

            // Get sales for the day (excluding fully returned invoices)
            // Use the invoice's effective date (BillDates ?? InvoiceDate ?? CreatedAt) so that edits to the
            // invoice date move the sale to the correct day — same rule as the Invoice list API.
            // Invalid placeholder dates (e.g. 0001-01-01) fall back to CreatedAt.
            var salesQuery = _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => ((s.BillDates != null && s.BillDates > MinValidSaleDate) ? s.BillDates.Value
                            : (s.InvoiceDate != null && s.InvoiceDate > MinValidSaleDate) ? s.InvoiceDate.Value
                            : s.CreatedAt) >= businessDayStart
                         && ((s.BillDates != null && s.BillDates > MinValidSaleDate) ? s.BillDates.Value
                            : (s.InvoiceDate != null && s.InvoiceDate > MinValidSaleDate) ? s.InvoiceDate.Value
                            : s.CreatedAt) <= businessDayEnd
                         && s.Status != Domain.Enums.InvoiceStatus.FullyReturned);

            if (branchId.HasValue)
                salesQuery = salesQuery.Where(s => s.BranchId == branchId.Value);

            var salesData = await salesQuery
                .Select(s => new
                {
                    Total = s.Total ?? 0m,
                    Tax = (s.CgstAmount ?? 0m) + (s.SgstAmount ?? 0m) + (s.IgstAmount ?? 0m),
                    Discount = s.Discount + s.CashDiscount,
                    RoundOff = s.RoundOff,
                    PaymentMethod = s.PaymentMethod ?? "Cash"
                })
                .ToListAsync();

            var totalSales = salesData.Sum(s => s.Total);
            var totalTax = salesData.Sum(s => s.Tax);
            var totalDiscount = salesData.Sum(s => s.Discount);
            var totalRoundOff = salesData.Sum(s => s.RoundOff);

            // Get sales returns for the day
            var salesReturnQuery = _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(sr => sr.ReturnDate >= businessDayStart && sr.ReturnDate <= businessDayEnd);

            if (branchId.HasValue)
                salesReturnQuery = salesReturnQuery.Where(sr => sr.BranchId == branchId.Value);

            var totalReturn = await salesReturnQuery.SumAsync(sr => sr.TotalAmount);

            // Net sales calculation
            var netSales = totalSales - totalReturn;

            // ================= CASH FLOW SUMMARY =================

            // Sales by payment method (from PaymentDetails for split payments, or header for single payment)
            var salesWithPayments = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => ((s.BillDates != null && s.BillDates > MinValidSaleDate) ? s.BillDates.Value
                            : (s.InvoiceDate != null && s.InvoiceDate > MinValidSaleDate) ? s.InvoiceDate.Value
                            : s.CreatedAt) >= businessDayStart
                         && ((s.BillDates != null && s.BillDates > MinValidSaleDate) ? s.BillDates.Value
                            : (s.InvoiceDate != null && s.InvoiceDate > MinValidSaleDate) ? s.InvoiceDate.Value
                            : s.CreatedAt) <= businessDayEnd
                         && s.Status != Domain.Enums.InvoiceStatus.FullyReturned)
                .Where(s => !branchId.HasValue || s.BranchId == branchId.Value)
                .Select(s => new
                {
                    s.Id,
                    Total = s.Total ?? 0m,
                    PaymentMethod = s.PaymentMethod ?? "Cash",
                    PaymentDetails = s.PaymentDetails!.Select(pd => new { pd.PaymentMethod, pd.Amount }).ToList()
                })
                .ToListAsync();

            decimal salesInCash = 0, salesInCredit = 0, salesInCard = 0, salesInUpi = 0;

            foreach (var sale in salesWithPayments)
            {
                if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails.Any())
                {
                    // Split payment - use payment details
                    foreach (var pd in sale.PaymentDetails)
                    {
                        var method = pd.PaymentMethod?.ToLower() ?? "cash";
                        if (method == "cash") salesInCash += pd.Amount;
                        else if (method == "credit") salesInCredit += pd.Amount;
                        else if (method == "card") salesInCard += pd.Amount;
                        else if (method == "upi") salesInUpi += pd.Amount;
                        else salesInCash += pd.Amount; // Default to cash
                    }
                }
                else
                {
                    // Single payment method
                    var method = sale.PaymentMethod?.ToLower() ?? "cash";
                    if (method == "cash") salesInCash += sale.Total;
                    else if (method == "credit") salesInCredit += sale.Total;
                    else if (method == "card") salesInCard += sale.Total;
                    else if (method == "upi") salesInUpi += sale.Total;
                    else salesInCash += sale.Total; // Default to cash
                }
            }

            // Sales returns by refund method
            var salesReturnData = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(sr => sr.ReturnDate >= businessDayStart && sr.ReturnDate <= businessDayEnd)
                .Where(sr => !branchId.HasValue || sr.BranchId == branchId.Value)
                .Select(sr => new { sr.RefundMethod, sr.TotalAmount })
                .ToListAsync();

            var salesReturnCash = salesReturnData
                .Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                .Sum(sr => sr.TotalAmount);
            var salesReturnCard = salesReturnData
                .Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.BankTransfer || 
                             sr.RefundMethod == Domain.Enums.RefundMethod.UpiRefund)
                .Sum(sr => sr.TotalAmount);
            var salesReturnCreditNote = salesReturnData
                .Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.CreditNote)
                .Sum(sr => sr.TotalAmount);

            // Purchases
            var purchaseQuery = _db.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Where(p => p.InvoiceDate >= businessDayStart && p.InvoiceDate <= businessDayEnd);

            if (branchId.HasValue)
                purchaseQuery = purchaseQuery.Where(p => p.BranchId == branchId.Value);

            var purchaseData = await purchaseQuery
                .Select(p => new { p.PaymentType, p.GrandTotal })
                .ToListAsync();

            var purchaseCash = purchaseData.Where(p => p.PaymentType.ToLower() == "cash").Sum(p => p.GrandTotal);
            var purchaseCredit = purchaseData.Where(p => p.PaymentType.ToLower() == "credit").Sum(p => p.GrandTotal);
            var purchaseBank = purchaseData.Where(p => p.PaymentType.Trim().Equals("Bank", StringComparison.OrdinalIgnoreCase)).Sum(p => p.GrandTotal);
            var purchaseUpi = purchaseData.Where(p => p.PaymentType.Trim().Equals("UPI", StringComparison.OrdinalIgnoreCase)).Sum(p => p.GrandTotal);

            // Purchase returns
            var purchaseReturnQuery = _db.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Where(pr => pr.ReturnDate >= businessDayStart && pr.ReturnDate <= businessDayEnd);

            if (branchId.HasValue)
                purchaseReturnQuery = purchaseReturnQuery.Where(pr => pr.BranchId == branchId.Value);

            var purchaseReturnData = await purchaseReturnQuery
                .Select(pr => new { pr.PaymentType, pr.GrandTotal })
                .ToListAsync();

            var purchaseReturnCash = purchaseReturnData.Where(pr => pr.PaymentType.ToLower() == "cash").Sum(pr => pr.GrandTotal);
            var purchaseReturnCredit = purchaseReturnData.Where(pr => pr.PaymentType.ToLower() == "credit").Sum(pr => pr.GrandTotal);

            // Receipt vouchers (cash)
            var receiptQuery = _db.ReceiptVouchers
                .Where(rv => rv.StoreId == storeId && rv.VoucherDate >= businessDayStart && rv.VoucherDate <= businessDayEnd);

            if (branchId.HasValue)
                receiptQuery = receiptQuery.Where(rv => rv.BranchId == branchId.Value);

            var receiptInCash = await receiptQuery
                .Where(rv => rv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(rv => rv.TotalAmount);

            // Payment vouchers (cash)
            var paymentQuery = _db.PaymentVouchers
                .Where(pv => pv.StoreId == storeId && pv.VoucherDate >= businessDayStart && pv.VoucherDate <= businessDayEnd);

            if (branchId.HasValue)
                paymentQuery = paymentQuery.Where(pv => pv.BranchId == branchId.Value);

            var paymentInCash = await paymentQuery
                .Where(pv => pv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(pv => pv.TotalAmount);

            // Bank receipts/payments (BANK, CHEQUE, UPI — anything not CASH).
            // Display only: these do NOT affect cash on hand.
            var receiptInBank = await receiptQuery
                .Where(rv => rv.PaymentMethod.ToUpper() != "CASH")
                .SumAsync(rv => rv.TotalAmount);

            var paymentInBank = await paymentQuery
                .Where(pv => pv.PaymentMethod.ToUpper() != "CASH")
                .SumAsync(pv => pv.TotalAmount);

            // Room payments
            var roomPaymentQuery = _db.GuestCheckInPayments
                .Include(p => p.GuestCheckIn)
                .Where(p => p.GuestCheckIn != null
                    && p.GuestCheckIn.StoreId == storeId
                    && p.PaidAt >= businessDayStart
                    && p.PaidAt <= businessDayEnd);

            if (branchId.HasValue)
                roomPaymentQuery = roomPaymentQuery.Where(p => p.GuestCheckIn!.BranchId == branchId.Value);

            var roomPaymentData = await roomPaymentQuery
                .Select(p => new { p.PaymentMethod, p.Amount })
                .ToListAsync();

            var totalRoomRevenue = roomPaymentData.Sum(p => p.Amount);
            var roomRevenueInCash = roomPaymentData.Where(p => p.PaymentMethod.Equals("Cash", StringComparison.OrdinalIgnoreCase)).Sum(p => p.Amount);
            var roomRevenueInCard = roomPaymentData.Where(p => p.PaymentMethod.Equals("Card", StringComparison.OrdinalIgnoreCase)).Sum(p => p.Amount);
            var roomRevenueInUpi = roomPaymentData.Where(p => p.PaymentMethod.Equals("UPI", StringComparison.OrdinalIgnoreCase)).Sum(p => p.Amount);

            // ================= CHECK IF DAY ALREADY CLOSED =================
            Domain.Models.DayEndClosing? existingClosing = null;
            if (branchId.HasValue)
            {
                existingClosing = await _db.DayEndClosings
                    .Where(c => c.StoreId == storeId && c.BranchId == branchId.Value && c.ClosingDate.Date == reportDate)
                    .FirstOrDefaultAsync();
            }

            // ================= OPENING CASH (Previous day's closing + unclosed gap days) =================
            decimal openingCash = 0m;

            if (branchId.HasValue)
            {
                var previousClosing = await _db.DayEndClosings
                    .Where(c => c.StoreId == storeId && c.BranchId == branchId.Value && c.ClosingDate < reportDate)
                    .OrderByDescending(c => c.ClosingDate)
                    .FirstOrDefaultAsync();

                if (previousClosing != null)
                {
                    // Start with the last closed day's remaining cash
                    openingCash = previousClosing.RemainingCash;

                    // If there are unclosed days between last closing and today,
                    // accumulate their cash transactions into opening cash
                    var lastClosedBusinessDayEnd = previousClosing.ClosingDate.Date.AddDays(1);
                    if (shopOpeningTime.HasValue)
                        lastClosedBusinessDayEnd = previousClosing.ClosingDate.Date.AddDays(1).Add(shopOpeningTime.Value).AddTicks(-1);
                    else
                        lastClosedBusinessDayEnd = previousClosing.ClosingDate.Date.AddDays(1).AddTicks(-1);

                    // Gap period = from end of last closed business day to start of current business day
                    var gapStart = lastClosedBusinessDayEnd.AddTicks(1);
                    var gapEnd = businessDayStart.AddTicks(-1);

                    if (gapEnd >= gapStart)
                    {
                        // There are unclosed days in between — add their cash transactions
                        var gapCash = await CalculateGapDaysCash(storeId, branchId.Value, gapStart, gapEnd);
                        openingCash += gapCash;
                    }
                }
                else
                {
                    // No previous closing found - calculate from all historical transactions
                    openingCash = await CalculateHistoricalOpeningCash(storeId, branchId.Value, businessDayStart);
                }
            }
            else
            {
                // No branch filter - calculate from all historical transactions across all branches
                openingCash = await CalculateHistoricalOpeningCashAllBranches(storeId, businessDayStart);
            }

            // Calculate net cash on hand
            // Cash In: Sales in Cash, Purchase Return Cash, Receipt in Cash
            // Cash Out: Sales Return Cash, Purchase Cash, Payment in Cash
            var netCashOnHand = openingCash
                + salesInCash
                + purchaseReturnCash
                + receiptInCash
                + roomRevenueInCash
                - salesReturnCash
                - purchaseCash
                - paymentInCash;

            var report = new BillingManagementSystem.Application.Dtos.Reports.DayEndReportDto
            {
                ReportDate = reportDate,
                IsClosed = existingClosing != null,
                ClosingId = existingClosing?.Id,
                ShopOpeningTime = shopOpeningTime?.ToString(@"hh\:mm"),
                CanCloseDayEnd = canCloseDayEnd,
                CashSummary = new BillingManagementSystem.Application.Dtos.Reports.CashSummaryDto
                {
                    TodayTotalCash = netCashOnHand - openingCash
                },
                SalesSummary = new BillingManagementSystem.Application.Dtos.Reports.SalesSummaryDto
                {
                    TotalSales = totalSales,
                    TotalReturn = totalReturn,
                    TotalCharges = 0m, // Can be enhanced if charges are tracked separately
                    TotalDiscount = totalDiscount,
                    TotalTaxAmount = totalTax,
                    TotalRoundOff = totalRoundOff,
                    NetSales = netSales,
                    TotalRoomRevenue = totalRoomRevenue
                },
                CashFlowSummary = new BillingManagementSystem.Application.Dtos.Reports.CashFlowSummaryDto
                {
                    OpeningCash = openingCash,
                    SalesInCash = salesInCash,
                    SalesInCredit = salesInCredit,
                    SalesInCard = salesInCard,
                    SalesInUpi = salesInUpi,
                    SalesReturnCash = salesReturnCash,
                    SalesReturnCard = salesReturnCard,
                    SalesReturnCreditNote = salesReturnCreditNote,
                    SalesOrderAdvanceCash = 0m, // Can be enhanced if sales orders are tracked
                    SalesOrderAdvanceCard = 0m,
                    PurchaseCash = purchaseCash,
                    PurchaseCredit = purchaseCredit,
                    PurchaseBank = purchaseBank,
                    PurchaseUpi = purchaseUpi,
                    PurchaseReturnCash = purchaseReturnCash,
                    PurchaseReturnCredit = purchaseReturnCredit,
                    ReceiptInCash = receiptInCash,
                    PaymentInCash = paymentInCash,
                    ReceiptInBank = receiptInBank,
                    PaymentInBank = paymentInBank,
                    RoomRevenueInCash = roomRevenueInCash,
                    RoomRevenueInCard = roomRevenueInCard,
                    RoomRevenueInUpi = roomRevenueInUpi,
                    NetCashOnHand = netCashOnHand
                }
            };

            return Ok(report);
        }

        /// <summary>
        /// Save day end closing - transfers cash to a selected ledger and closes the day
        /// </summary>
        [HttpPost("DayEndClosing")]
        public async Task<ActionResult<BillingManagementSystem.Application.Dtos.Reports.DayEndClosingDto>> SaveDayEndClosing(
            [FromBody] BillingManagementSystem.Application.Dtos.Reports.SaveDayEndClosingRequest request)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userId = User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;
            var userName = User.Identity?.Name ?? "Unknown";

            // Check CLOSE_DAY_END permission
            if (!string.IsNullOrEmpty(userId))
            {
                var hasPermission = await _permissionService.HasPermissionAsync(userId, "CLOSE_DAY_END", request.BranchId);
                if (!hasPermission)
                    return Forbid("You do not have permission to close day end");
            }

            // Validate branch exists
            var branch = await _db.Branches.FindAsync(request.BranchId);
            if (branch == null || branch.StoreId != storeId)
                return BadRequest("Invalid branch");

            var closingDate = request.ClosingDate.Date;
            var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            // Validation 1: Cannot close future dates
            if (closingDate > today)
                return BadRequest("Cannot close a future date");

            // Validation 2: Cannot close dates more than 7 days old (configurable)
            if (closingDate < today.AddDays(-7))
                return BadRequest("Cannot close dates older than 7 days. Please contact admin.");

            // Validation 3: Next day opening balance cannot be negative
            if (request.NextDayOpeningBalance < 0)
                return BadRequest("Next day opening balance cannot be negative");

            // Validation 4: Validate the transfer ledger exists
            var transferLedger = await _db.Ledgers.FindAsync(request.TransferLedgerId);
            if (transferLedger == null)
                return BadRequest("Invalid transfer ledger");

            // ================= SHOP TIME VALIDATION =================
            // Fetch shop times for this branch
            var branchSettings = await _db.GeneralSettings
                .Where(gs => gs.StoreId == storeId && gs.BranchId == request.BranchId)
                .FirstOrDefaultAsync();

            var branchOpeningTime = branchSettings?.ShopOpeningTime;

            // Calculate business day window: opening time to next day's opening time (full 24 hours)
            DateTime closingBusinessDayStart, closingBusinessDayEnd;

            if (branchOpeningTime.HasValue)
            {
                closingBusinessDayStart = closingDate.Add(branchOpeningTime.Value);
                closingBusinessDayEnd = closingDate.AddDays(1).Add(branchOpeningTime.Value).AddTicks(-1);
            }
            else
            {
                // No shop times configured - use midnight to midnight
                closingBusinessDayStart = closingDate;
                closingBusinessDayEnd = closingDate.AddDays(1).AddTicks(-1);
            }

            // Validation: Cannot close day end before the business day window has elapsed
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            if (now <= closingBusinessDayEnd)
            {
                var windowEndsAt = closingBusinessDayEnd.AddTicks(1); // next day's opening time
                var timeStr = windowEndsAt.ToString("hh:mm tt");
                var dateStr = windowEndsAt.ToString("yyyy-MM-dd");
                return BadRequest($"Cannot close day end yet. The business day ends at {timeStr} on {dateStr}. Please try again after that time.");
            }

            // Check if already closed for this date and branch
            var existing = await _db.DayEndClosings
                .FirstOrDefaultAsync(c => c.StoreId == storeId && c.BranchId == request.BranchId && c.ClosingDate.Date == closingDate);

            if (existing != null)
                return BadRequest($"Day end closing already exists for {closingDate:yyyy-MM-dd}.");

            // Validation 5: Check if previous day was closed (for sequential closing)
            var previousDay = closingDate.AddDays(-1);
            var previousDayClosing = await _db.DayEndClosings
                .FirstOrDefaultAsync(c => c.StoreId == storeId && c.BranchId == request.BranchId && c.ClosingDate.Date == previousDay);
            
            var hasAnyClosing = await _db.DayEndClosings
                .AnyAsync(c => c.StoreId == storeId && c.BranchId == request.BranchId);

            if (hasAnyClosing && previousDayClosing == null && closingDate != today)
            {
                var hasLaterClosing = await _db.DayEndClosings
                    .AnyAsync(c => c.StoreId == storeId && c.BranchId == request.BranchId && c.ClosingDate > previousDay);
                
                if (!hasLaterClosing)
                {
                    var lastClosed = await _db.DayEndClosings
                        .Where(c => c.StoreId == storeId && c.BranchId == request.BranchId)
                        .OrderByDescending(c => c.ClosingDate)
                        .Select(c => c.ClosingDate)
                        .FirstOrDefaultAsync();

                    if (lastClosed != default && lastClosed.Date < previousDay)
                    {
                        return BadRequest($"Please close the previous day ({previousDay:yyyy-MM-dd}) first. Last closed date: {lastClosed:yyyy-MM-dd}");
                    }
                }
            }

            // Calculate opening cash
            decimal openingCash = 0m;
            var previousClosing = await _db.DayEndClosings
                .Where(c => c.StoreId == storeId && c.BranchId == request.BranchId && c.ClosingDate < closingDate)
                .OrderByDescending(c => c.ClosingDate)
                .FirstOrDefaultAsync();

            if (previousClosing != null)
            {
                // Start with the last closed day's remaining cash
                openingCash = previousClosing.RemainingCash;

                // If there are unclosed days between last closing and today,
                // accumulate their cash transactions into opening cash
                var lastClosedBizEnd = branchOpeningTime.HasValue
                    ? previousClosing.ClosingDate.Date.AddDays(1).Add(branchOpeningTime.Value).AddTicks(-1)
                    : previousClosing.ClosingDate.Date.AddDays(1).AddTicks(-1);

                var gapStart = lastClosedBizEnd.AddTicks(1);
                var gapEnd = closingBusinessDayStart.AddTicks(-1);

                if (gapEnd >= gapStart)
                {
                    var gapCash = await CalculateGapDaysCash(storeId, request.BranchId, gapStart, gapEnd);
                    openingCash += gapCash;
                }
            }
            else
            {
                openingCash = await CalculateHistoricalOpeningCash(storeId, request.BranchId, closingBusinessDayStart);
            }

            // Calculate today's cash transactions
            var salesCash = await CalculateDaySalesCash(storeId, request.BranchId, closingBusinessDayStart, closingBusinessDayEnd);
            var returnsCash = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(sr => sr.BranchId == request.BranchId && sr.ReturnDate >= closingBusinessDayStart && sr.ReturnDate <= closingBusinessDayEnd)
                .Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                .SumAsync(sr => sr.TotalAmount);
            var purchaseCash = await _db.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Where(p => p.BranchId == request.BranchId && p.InvoiceDate >= closingBusinessDayStart && p.InvoiceDate <= closingBusinessDayEnd)
                .Where(p => p.PaymentType.ToLower() == "cash")
                .SumAsync(p => p.GrandTotal);
            var purchaseReturnCash = await _db.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Where(pr => pr.BranchId == request.BranchId && pr.ReturnDate >= closingBusinessDayStart && pr.ReturnDate <= closingBusinessDayEnd)
                .Where(pr => pr.PaymentType.ToLower() == "cash")
                .SumAsync(pr => pr.GrandTotal);
            var receiptCash = await _db.ReceiptVouchers
                .Where(rv => rv.StoreId == storeId && rv.BranchId == request.BranchId)
                .Where(rv => rv.VoucherDate >= closingBusinessDayStart && rv.VoucherDate <= closingBusinessDayEnd)
                .Where(rv => rv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(rv => rv.TotalAmount);
            var paymentCash = await _db.PaymentVouchers
                .Where(pv => pv.StoreId == storeId && pv.BranchId == request.BranchId)
                .Where(pv => pv.VoucherDate >= closingBusinessDayStart && pv.VoucherDate <= closingBusinessDayEnd)
                .Where(pv => pv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(pv => pv.TotalAmount);

            // Net cash on hand = Opening + Inflows - Outflows
            var netCashOnHand = openingCash + salesCash + purchaseReturnCash + receiptCash - returnsCash - purchaseCash - paymentCash;

            // Handle negative net cash vs normal flow
            decimal transferAmount;
            decimal remainingCash;

            if (netCashOnHand < 0)
            {
                // Net cash is negative — outflows exceeded inflows (e.g. large cash refunds/purchases)
                // Nothing to transfer to bank, deficit carries forward as next day's opening cash
                transferAmount = 0;
                remainingCash = netCashOnHand; // negative value carries forward
            }
            else
            {
                // Normal flow — net cash is positive, user splits between transfer and next day opening
                if (request.NextDayOpeningBalance > netCashOnHand)
                    return BadRequest($"Next day opening balance ({request.NextDayOpeningBalance:N2}) exceeds net cash on hand ({netCashOnHand:N2})");

                transferAmount = netCashOnHand - request.NextDayOpeningBalance;
                remainingCash = request.NextDayOpeningBalance;
            }

            // ================= ALL WRITES IN A TRANSACTION =================
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                // Create a Payment Voucher for the cash transfer to the selected ledger
                int? paymentVoucherId = null;
                if (transferAmount > 0)
                {
                    var lastVoucherNo = await _db.PaymentVouchers
                        .Where(pv => pv.StoreId == storeId)
                        .OrderByDescending(pv => pv.PaymentVoucherId)
                        .Select(pv => pv.VoucherNo)
                        .FirstOrDefaultAsync();

                    var nextNum = 1;
                    if (!string.IsNullOrEmpty(lastVoucherNo))
                    {
                        var numPart = new string(lastVoucherNo.Where(char.IsDigit).ToArray());
                        if (int.TryParse(numPart, out var parsed))
                            nextNum = parsed + 1;
                    }
                    var voucherNo = $"PV-{nextNum:D5}";

                    // Find the Cash ledger for this branch (exact match on title and account group)
                    var cashLedger = await _db.Ledgers
                        .Include(l => l.AccountGroup)
                        .Where(l => l.StoreId == storeId && l.BranchId == request.BranchId
                            && l.Title == "Cash"
                            && l.AccountGroup != null && l.AccountGroup.GroupName == "Cash")
                        .FirstOrDefaultAsync();

                    if (cashLedger == null)
                        return BadRequest("Cash ledger not found for this branch. Please ensure a 'Cash' ledger exists under the 'Cash' account group.");

                    var paymentVoucher = new Domain.Models.PaymentVoucher
                    {
                        StoreId = storeId ?? 0,
                        BranchId = request.BranchId,
                        VoucherNo = voucherNo,
                        VoucherDate = closingDate,
                        PaymentMethod = "CASH",
                        TransactionType = "Debit",
                        PaymentLedgerId = cashLedger.Id,
                        TotalAmount = transferAmount,
                        Remarks = $"Day End Closing - Cash transfer to {transferLedger.Title}. {request.Notes ?? ""}".Trim(),
                        CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        CreatedByUserId = userId,
                        Entries = new List<Domain.Models.PaymentVoucherEntry>
                        {
                            new Domain.Models.PaymentVoucherEntry
                            {
                                LedgerId = request.TransferLedgerId,
                                Narration = $"Day End Closing cash transfer for {closingDate:yyyy-MM-dd}",
                                Amount = transferAmount
                            }
                        }
                    };

                    _db.PaymentVouchers.Add(paymentVoucher);
                    await _db.SaveChangesAsync();
                    paymentVoucherId = paymentVoucher.PaymentVoucherId;

                    // Create Journal Entry for the cash transfer so it reflects in ledgers
                    var journalEntry = new Domain.Models.JournalEntry
                    {
                        StoreId = storeId,
                        BranchId = request.BranchId,
                        VoucherNo = voucherNo,
                        VoucherDate = closingDate,
                        Description = $"Day End Closing - Cash transfer to {transferLedger.Title}",
                        ReferenceType = "Payment",
                        ReferenceId = paymentVoucher.PaymentVoucherId,
                        CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        CreatedByUserId = userId,
                        Details = new List<Domain.Models.JournalEntryDetail>
                        {
                            // Debit the transfer ledger (Bank) - money coming in (asset increase)
                            new Domain.Models.JournalEntryDetail
                            {
                                LedgerId = request.TransferLedgerId,
                                DebitAmount = transferAmount,
                                CreditAmount = 0,
                                Narration = $"Cash deposited from Day End Closing {closingDate:yyyy-MM-dd}"
                            },
                            // Credit the Cash ledger - money going out (asset decrease)
                            new Domain.Models.JournalEntryDetail
                            {
                                LedgerId = cashLedger.Id,
                                DebitAmount = 0,
                                CreditAmount = transferAmount,
                                Narration = $"Cash transferred to {transferLedger.Title}"
                            }
                        }
                    };

                    _db.JournalEntries.Add(journalEntry);
                    await _db.SaveChangesAsync();
                }

                var closing = new Domain.Models.DayEndClosing
                {
                    ClosingDate = closingDate,
                    StoreId = storeId,
                    BranchId = request.BranchId,
                    OpeningCash = openingCash,
                    NetCashOnHand = netCashOnHand,
                    TransferLedgerId = request.TransferLedgerId,
                    TransferLedgerName = transferLedger.Title,
                    TransferAmount = transferAmount,
                    RemainingCash = remainingCash,
                    PaymentVoucherId = paymentVoucherId,
                    TotalSalesCash = salesCash,
                    TotalReturnsCash = returnsCash,
                    TotalPurchasesCash = purchaseCash,
                    TotalPurchaseReturnsCash = purchaseReturnCash,
                    TotalReceiptsCash = receiptCash,
                    TotalPaymentsCash = paymentCash,
                    Notes = request.Notes,
                    ClosedByUserId = userId,
                    ClosedByName = userName,
                    ClosedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    Status = "Closed"
                };

                _db.DayEndClosings.Add(closing);
                await _db.SaveChangesAsync();

                await transaction.CommitAsync();

                return Ok(new BillingManagementSystem.Application.Dtos.Reports.DayEndClosingDto
                {
                    Id = closing.Id,
                    ClosingDate = closing.ClosingDate,
                    BranchId = closing.BranchId,
                    BranchName = branch.BranchName,
                    OpeningCash = closing.OpeningCash,
                    NetCashOnHand = closing.NetCashOnHand,
                    TransferLedgerId = closing.TransferLedgerId,
                    TransferLedgerName = closing.TransferLedgerName,
                    TransferAmount = closing.TransferAmount,
                    RemainingCash = closing.RemainingCash,
                    PaymentVoucherId = closing.PaymentVoucherId,
                    TotalSalesCash = closing.TotalSalesCash,
                    TotalReturnsCash = closing.TotalReturnsCash,
                    TotalPurchasesCash = closing.TotalPurchasesCash,
                    TotalPurchaseReturnsCash = closing.TotalPurchaseReturnsCash,
                    TotalReceiptsCash = closing.TotalReceiptsCash,
                    TotalPaymentsCash = closing.TotalPaymentsCash,
                    Notes = closing.Notes,
                    ClosedByName = closing.ClosedByName,
                    ClosedAt = closing.ClosedAt,
                    Status = closing.Status
                });
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        /// <summary>
        /// Get day end closing history for a branch
        /// </summary>
        [HttpGet("DayEndClosings")]
        public async Task<ActionResult<List<BillingManagementSystem.Application.Dtos.Reports.DayEndClosingDto>>> GetDayEndClosings(
            [FromQuery] int branchId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var query = _db.DayEndClosings
                .Include(c => c.Branch)
                .Where(c => c.StoreId == storeId && c.BranchId == branchId);

            if (fromDate.HasValue)
                query = query.Where(c => c.ClosingDate >= fromDate.Value.Date);
            if (toDate.HasValue)
                query = query.Where(c => c.ClosingDate <= toDate.Value.Date);

            var closings = await query
                .OrderByDescending(c => c.ClosingDate)
                .Select(c => new BillingManagementSystem.Application.Dtos.Reports.DayEndClosingDto
                {
                    Id = c.Id,
                    ClosingDate = c.ClosingDate,
                    BranchId = c.BranchId,
                    BranchName = c.Branch != null ? c.Branch.BranchName : null,
                    OpeningCash = c.OpeningCash,
                    NetCashOnHand = c.NetCashOnHand,
                    TransferLedgerId = c.TransferLedgerId,
                    TransferLedgerName = c.TransferLedgerName,
                    TransferAmount = c.TransferAmount,
                    RemainingCash = c.RemainingCash,
                    PaymentVoucherId = c.PaymentVoucherId,
                    TotalSalesCash = c.TotalSalesCash,
                    TotalReturnsCash = c.TotalReturnsCash,
                    TotalPurchasesCash = c.TotalPurchasesCash,
                    TotalPurchaseReturnsCash = c.TotalPurchaseReturnsCash,
                    TotalReceiptsCash = c.TotalReceiptsCash,
                    TotalPaymentsCash = c.TotalPaymentsCash,
                    Notes = c.Notes,
                    ClosedByName = c.ClosedByName,
                    ClosedAt = c.ClosedAt,
                    Status = c.Status
                })
                .ToListAsync();

            return Ok(closings);
        }

        #region Private Helper Methods for Day End

        /// <summary>
        /// Calculate net cash flow for a date range (used for unclosed gap days between last closing and current report date).
        /// Returns: salesCash + purchaseReturnCash + receiptCash - returnsCash - purchaseCash - paymentCash
        /// </summary>
        private async Task<decimal> CalculateGapDaysCash(int? storeId, int branchId, DateTime from, DateTime to)
        {
            var salesCash = await CalculateDaySalesCash(storeId, branchId, from, to);

            var returnsCash = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(sr => sr.BranchId == branchId && sr.ReturnDate >= from && sr.ReturnDate <= to)
                .Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                .SumAsync(sr => sr.TotalAmount);

            var purchaseCash = await _db.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Where(p => p.BranchId == branchId && p.InvoiceDate >= from && p.InvoiceDate <= to)
                .Where(p => p.PaymentType.ToLower() == "cash")
                .SumAsync(p => p.GrandTotal);

            var purchaseReturnCash = await _db.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Where(pr => pr.BranchId == branchId && pr.ReturnDate >= from && pr.ReturnDate <= to)
                .Where(pr => pr.PaymentType.ToLower() == "cash")
                .SumAsync(pr => pr.GrandTotal);

            var receiptCash = await _db.ReceiptVouchers
                .Where(rv => rv.StoreId == storeId && rv.BranchId == branchId)
                .Where(rv => rv.VoucherDate >= from && rv.VoucherDate <= to)
                .Where(rv => rv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(rv => rv.TotalAmount);

            var paymentCash = await _db.PaymentVouchers
                .Where(pv => pv.StoreId == storeId && pv.BranchId == branchId)
                .Where(pv => pv.VoucherDate >= from && pv.VoucherDate <= to)
                .Where(pv => pv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(pv => pv.TotalAmount);

            return salesCash + purchaseReturnCash + receiptCash - returnsCash - purchaseCash - paymentCash;
        }

        private async Task<decimal> CalculateHistoricalOpeningCash(int? storeId, int branchId, DateTime cutoffDate)
        {
            var salesWithPayments = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => s.BranchId == branchId)
                .Where(s => ((s.BillDates != null && s.BillDates > MinValidSaleDate) ? s.BillDates.Value
                            : (s.InvoiceDate != null && s.InvoiceDate > MinValidSaleDate) ? s.InvoiceDate.Value
                            : s.CreatedAt) < cutoffDate)
                .Where(s => s.Status != Domain.Enums.InvoiceStatus.FullyReturned)
                .Where(s => s.PaymentStatus != Domain.Enums.PaymentStatus.Unpaid)
                .Select(s => new
                {
                    Total = s.Total ?? 0m,
                    PaymentMethod = s.PaymentMethod ?? "Cash",
                    PaymentDetails = s.PaymentDetails!.Select(pd => new { pd.PaymentMethod, pd.Amount }).ToList()
                })
                .ToListAsync();

            decimal salesCash = 0;
            foreach (var sale in salesWithPayments)
            {
                if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails.Any())
                {
                    salesCash += sale.PaymentDetails
                        .Where(pd => (pd.PaymentMethod?.ToLower() ?? "cash") == "cash")
                        .Sum(pd => pd.Amount);
                }
                else if ((sale.PaymentMethod?.ToLower() ?? "cash") == "cash")
                {
                    salesCash += sale.Total;
                }
            }

            var returnsCash = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(sr => sr.BranchId == branchId && sr.ReturnDate < cutoffDate)
                .Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                .SumAsync(sr => sr.TotalAmount);

            var purchaseCash = await _db.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Where(p => p.BranchId == branchId && p.InvoiceDate < cutoffDate && p.PaymentType.ToLower() == "cash")
                .SumAsync(p => p.GrandTotal);

            var purchaseReturnCash = await _db.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Where(pr => pr.BranchId == branchId && pr.ReturnDate < cutoffDate && pr.PaymentType.ToLower() == "cash")
                .SumAsync(pr => pr.GrandTotal);

            var receiptCash = await _db.ReceiptVouchers
                .Where(rv => rv.StoreId == storeId && rv.BranchId == branchId)
                .Where(rv => rv.VoucherDate < cutoffDate && rv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(rv => rv.TotalAmount);

            var paymentCash = await _db.PaymentVouchers
                .Where(pv => pv.StoreId == storeId && pv.BranchId == branchId)
                .Where(pv => pv.VoucherDate < cutoffDate && pv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(pv => pv.TotalAmount);

            return salesCash + purchaseReturnCash + receiptCash - returnsCash - purchaseCash - paymentCash;
        }

        private async Task<decimal> CalculateHistoricalOpeningCashAllBranches(int? storeId, DateTime cutoffDate)
        {
            var salesWithPayments = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => ((s.BillDates != null && s.BillDates > MinValidSaleDate) ? s.BillDates.Value
                            : (s.InvoiceDate != null && s.InvoiceDate > MinValidSaleDate) ? s.InvoiceDate.Value
                            : s.CreatedAt) < cutoffDate)
                .Where(s => s.Status != Domain.Enums.InvoiceStatus.FullyReturned)
                .Where(s => s.PaymentStatus != Domain.Enums.PaymentStatus.Unpaid)
                .Select(s => new
                {
                    Total = s.Total ?? 0m,
                    PaymentMethod = s.PaymentMethod ?? "Cash",
                    PaymentDetails = s.PaymentDetails!.Select(pd => new { pd.PaymentMethod, pd.Amount }).ToList()
                })
                .ToListAsync();

            decimal salesCash = 0;
            foreach (var sale in salesWithPayments)
            {
                if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails.Any())
                {
                    salesCash += sale.PaymentDetails
                        .Where(pd => (pd.PaymentMethod?.ToLower() ?? "cash") == "cash")
                        .Sum(pd => pd.Amount);
                }
                else if ((sale.PaymentMethod?.ToLower() ?? "cash") == "cash")
                {
                    salesCash += sale.Total;
                }
            }

            var returnsCash = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(sr => sr.ReturnDate < cutoffDate)
                .Where(sr => sr.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                .SumAsync(sr => sr.TotalAmount);

            var purchaseCash = await _db.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Where(p => p.InvoiceDate < cutoffDate && p.PaymentType.ToLower() == "cash")
                .SumAsync(p => p.GrandTotal);

            var purchaseReturnCash = await _db.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Where(pr => pr.ReturnDate < cutoffDate && pr.PaymentType.ToLower() == "cash")
                .SumAsync(pr => pr.GrandTotal);

            var receiptCash = await _db.ReceiptVouchers
                .Where(rv => rv.StoreId == storeId)
                .Where(rv => rv.VoucherDate < cutoffDate && rv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(rv => rv.TotalAmount);

            var paymentCash = await _db.PaymentVouchers
                .Where(pv => pv.StoreId == storeId)
                .Where(pv => pv.VoucherDate < cutoffDate && pv.PaymentMethod.ToUpper() == "CASH")
                .SumAsync(pv => pv.TotalAmount);

            return salesCash + purchaseReturnCash + receiptCash - returnsCash - purchaseCash - paymentCash;
        }

        private async Task<decimal> CalculateDaySalesCash(int? storeId, int branchId, DateTime reportDate, DateTime reportDayEnd)
        {
            var salesWithPayments = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => s.BranchId == branchId)
                .Where(s => ((s.BillDates != null && s.BillDates > MinValidSaleDate) ? s.BillDates.Value
                            : (s.InvoiceDate != null && s.InvoiceDate > MinValidSaleDate) ? s.InvoiceDate.Value
                            : s.CreatedAt) >= reportDate
                         && ((s.BillDates != null && s.BillDates > MinValidSaleDate) ? s.BillDates.Value
                            : (s.InvoiceDate != null && s.InvoiceDate > MinValidSaleDate) ? s.InvoiceDate.Value
                            : s.CreatedAt) <= reportDayEnd)
                .Where(s => s.Status != Domain.Enums.InvoiceStatus.FullyReturned)
                .Where(s => s.PaymentStatus != Domain.Enums.PaymentStatus.Unpaid)
                .Select(s => new
                {
                    Total = s.Total ?? 0m,
                    PaymentMethod = s.PaymentMethod ?? "Cash",
                    PaymentDetails = s.PaymentDetails!.Select(pd => new { pd.PaymentMethod, pd.Amount }).ToList()
                })
                .ToListAsync();

            decimal salesCash = 0;
            foreach (var sale in salesWithPayments)
            {
                if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails.Any())
                {
                    salesCash += sale.PaymentDetails
                        .Where(pd => (pd.PaymentMethod?.ToLower() ?? "cash") == "cash")
                        .Sum(pd => pd.Amount);
                }
                else if ((sale.PaymentMethod?.ToLower() ?? "cash") == "cash")
                {
                    salesCash += sale.Total;
                }
            }

            return salesCash;
        }

        #endregion

        /// <summary>
        /// Area wise report: item-wise sales and quotation data grouped by customer location (area).
        /// </summary>
        [HttpGet("AreaWise")]
        public async Task<ActionResult<AreaWiseReportDto>> GetAreaWiseReport(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] int? categoryId,
            [FromQuery] string? area,
            [FromQuery] string? saleType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            if (endDate.TimeOfDay == TimeSpan.Zero)
                endDate = endDate.Date.AddDays(1).AddTicks(-1);

            // --- Sales items with customer location ---
            var salesQuery = _db.SalesItems
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                .Include(si => si.Variant)
                .Where(si => si.SalesHeader.StoreId == storeId)
                .Where(si => si.SalesHeader.CustomerId.HasValue)
                .Where(si => effectiveBranchId == null || si.SalesHeader.BranchId == effectiveBranchId)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate);

            if (categoryId.HasValue)
                salesQuery = salesQuery.Where(si => si.Item != null && si.Item.CategoryId == categoryId.Value);

            // Filter by saleType if provided
            if (!string.IsNullOrEmpty(saleType))
            {
                var normalizedSaleType = saleType.ToLower();
                if (normalizedSaleType != "all")
                {
                    salesQuery = salesQuery.Where(si => si.SalesHeader.SaleType == normalizedSaleType);
                }
            }

            // Get customer IDs from sales
            var salesCustomerIds = await salesQuery
                .Select(si => si.SalesHeader.CustomerId!.Value)
                .Distinct()
                .ToListAsync();

            // Load customer map — only customers who have a location set
            var customerQuery = _db.Customers
                .Where(c => c.StoreId == storeId && salesCustomerIds.Contains(c.Id))
                .Where(c => c.Location != null && c.Location != "");
            if (!string.IsNullOrWhiteSpace(area))
                customerQuery = customerQuery.Where(c => c.Location == area.Trim());
            var customerMap = await customerQuery
                .ToDictionaryAsync(c => c.Id, c => new { Location = c.Location ?? "Unknown", c.Name, c.MobileNumber });

            // Restrict sales to customers with location
            var filteredCustomerIds = customerMap.Keys.ToHashSet();
            salesQuery = salesQuery.Where(si => filteredCustomerIds.Contains(si.SalesHeader.CustomerId!.Value));

            var salesData = await salesQuery
                .Select(si => new
                {
                    CustomerId = si.SalesHeader.CustomerId!.Value,
                    ItemId = si.ItemId ?? 0,
                    ItemName = si.Item != null ? si.Item.ItemName : si.CustomItemName ?? "Unknown",
                    HSNCode = si.Item != null ? si.Item.HSNCode : null,
                    si.VariantId,
                    VariantName = si.VariantName ?? (si.Variant != null ? si.Variant.Name : null),
                    InvoiceNo = si.SalesHeader.BillNo ?? si.SalesHeader.InvoiceNumber ?? "",
                    Quantity = (decimal)si.Quantity,
                    si.Amount
                })
                .ToListAsync();

            // Group by area → customer → item
            var areaGroups = salesData
                .GroupBy(s => customerMap.TryGetValue(s.CustomerId, out var c) ? c.Location : "Unknown")
                .OrderBy(g => g.Key)
                .Select(areaGroup =>
                {
                    var customers = areaGroup
                        .GroupBy(s => s.CustomerId)
                        .Select(custGroup =>
                        {
                            var custInfo = customerMap.TryGetValue(custGroup.Key, out var ci) ? ci : null;
                            var items = custGroup
                                .GroupBy(s => new { s.ItemId, s.VariantId })
                                .Select(ig => new AreaReportItem
                                {
                                    ItemId = ig.First().ItemId,
                                    ItemName = ig.First().ItemName,
                                    HSNCode = ig.First().HSNCode,
                                    VariantId = ig.First().VariantId,
                                    VariantName = ig.First().VariantName,
                                    InvoiceNo = string.Join(", ", ig.Select(x => x.InvoiceNo).Distinct()),
                                    Qty = ig.Sum(x => x.Quantity),
                                    Amount = Math.Round(ig.Sum(x => x.Amount), 2)
                                })
                                .OrderBy(i => i.ItemName)
                                .ToList();

                            return new AreaReportCustomerDetail
                            {
                                CustomerId = custGroup.Key,
                                CustomerName = custInfo?.Name ?? "Unknown",
                                MobileNumber = custInfo?.MobileNumber,
                                Items = items,
                                TotalQty = items.Sum(i => i.Qty),
                                TotalAmount = Math.Round(items.Sum(i => i.Amount), 2)
                            };
                        })
                        .OrderBy(c => c.CustomerName)
                        .ToList();

                    return new AreaReportGroup
                    {
                        AreaName = areaGroup.Key,
                        Customers = customers,
                        TotalQty = customers.Sum(c => c.TotalQty),
                        TotalAmount = Math.Round(customers.Sum(c => c.TotalAmount), 2)
                    };
                }).ToList();

            return Ok(new AreaWiseReportDto
            {
                Areas = areaGroups,
                GrandTotalQty = areaGroups.Sum(a => a.TotalQty),
                GrandTotalAmount = Math.Round(areaGroups.Sum(a => a.TotalAmount), 2)
            });
        }

        /// <summary>
        /// Area wise summary report: item-wise total quantity and amount grouped by area (no customer breakdown).
        /// </summary>
        [HttpGet("AreaWiseSummary")]
        public async Task<ActionResult<AreaWiseSummaryReportDto>> GetAreaWiseSummaryReport(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] int? categoryId,
            [FromQuery] string? area,
            [FromQuery] string? saleType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            if (endDate.TimeOfDay == TimeSpan.Zero)
                endDate = endDate.Date.AddDays(1).AddTicks(-1);

            // Sales for customers with location
            var salesQuery = _db.SalesItems
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                .Include(si => si.Variant)
                .Where(si => si.SalesHeader.StoreId == storeId)
                .Where(si => si.SalesHeader.CustomerId.HasValue)
                .Where(si => effectiveBranchId == null || si.SalesHeader.BranchId == effectiveBranchId)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate);

            if (categoryId.HasValue)
                salesQuery = salesQuery.Where(si => si.Item != null && si.Item.CategoryId == categoryId.Value);

            // Filter by saleType if provided
            if (!string.IsNullOrEmpty(saleType))
            {
                var normalizedSaleType = saleType.ToLower();
                if (normalizedSaleType != "all")
                {
                    salesQuery = salesQuery.Where(si => si.SalesHeader.SaleType == normalizedSaleType);
                }
            }

            var salesCustomerIds = await salesQuery
                .Select(si => si.SalesHeader.CustomerId!.Value)
                .Distinct()
                .ToListAsync();

            // Only customers with location set
            var customerQuery = _db.Customers
                .Where(c => c.StoreId == storeId && salesCustomerIds.Contains(c.Id))
                .Where(c => c.Location != null && c.Location != "");
            if (!string.IsNullOrWhiteSpace(area))
                customerQuery = customerQuery.Where(c => c.Location == area.Trim());
            var customerLocationMap = await customerQuery
                .ToDictionaryAsync(c => c.Id, c => c.Location ?? "Unknown");

            var filteredCustomerIds = customerLocationMap.Keys.ToHashSet();
            salesQuery = salesQuery.Where(si => filteredCustomerIds.Contains(si.SalesHeader.CustomerId!.Value));

            var salesData = await salesQuery
                .Select(si => new
                {
                    CustomerId = si.SalesHeader.CustomerId!.Value,
                    ItemId = si.ItemId ?? 0,
                    ItemName = si.Item != null ? si.Item.ItemName : si.CustomItemName ?? "Unknown",
                    HSNCode = si.Item != null ? si.Item.HSNCode : null,
                    si.VariantId,
                    VariantName = si.VariantName ?? (si.Variant != null ? si.Variant.Name : null),
                    Quantity = (decimal)si.Quantity,
                    si.Amount
                })
                .ToListAsync();

            // Group by area → item (aggregate across all customers)
            var areaGroups = salesData
                .GroupBy(s => customerLocationMap.TryGetValue(s.CustomerId, out var loc) ? loc : "Unknown")
                .OrderBy(g => g.Key)
                .Select(areaGroup =>
                {
                    var items = areaGroup
                        .GroupBy(s => new { s.ItemId, s.VariantId })
                        .Select(ig => new AreaSummaryItem
                        {
                            ItemId = ig.First().ItemId,
                            ItemName = ig.First().ItemName,
                            HSNCode = ig.First().HSNCode,
                            VariantId = ig.First().VariantId,
                            VariantName = ig.First().VariantName,
                            Qty = ig.Sum(x => x.Quantity)
                        })
                        .OrderBy(i => i.ItemName)
                        .ToList();

                    return new AreaSummaryGroup
                    {
                        AreaName = areaGroup.Key,
                        Items = items,
                        TotalQty = items.Sum(i => i.Qty)
                    };
                }).ToList();

            return Ok(new AreaWiseSummaryReportDto
            {
                FromDate = startDate,
                ToDate = endDate,
                Areas = areaGroups,
                GrandTotalQty = areaGroups.Sum(a => a.TotalQty)
            });
        }

        /// <summary>
        /// Get Sales Return Detail Report - flat denormalized report with header and item details
        /// </summary>
        [HttpGet("SalesReturnDetail")]
        public async Task<ActionResult<SalesReturnDetailResponse>> GetSalesReturnDetail(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] string? saleType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();

            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Build query
            var query = _db.SalesReturnHeaders
                .Include(h => h.Customer)
                .Include(h => h.Invoice)
                .Include(h => h.Items).ThenInclude(i => i.Item)
                .Include(h => h.Items).ThenInclude(i => i.Variant)
                .AsNoTracking()
                .Where(h => h.StoreId == storeId)
                .Where(h => effectiveBranchId == null || h.BranchId == effectiveBranchId)
                .Where(h => h.ReturnDate >= startDate && h.ReturnDate <= endDate);

            // Apply sale type filter through linked invoice
            var normalizedSaleType = saleType?.Trim().ToLower();
            if (!string.IsNullOrEmpty(normalizedSaleType) && normalizedSaleType != "all")
            {
                if (normalizedSaleType == "sale")
                    query = query.Where(h => h.Invoice == null || h.Invoice.SaleType == "sale" || h.Invoice.SaleType == null);
                else if (normalizedSaleType == "localsale")
                    query = query.Where(h => h.Invoice != null && h.Invoice.SaleType == "localsale");
            }

            var returns = await query.OrderBy(h => h.ReturnDate).ToListAsync();

            var rows = new List<SalesReturnDetailRowDto>();

            foreach (var header in returns)
            {
                foreach (var item in header.Items)
                {
                    var gstPercent = item.Item?.Tax ?? 0m;
                    var grossAmount = item.Rate * item.Quantity;
                    var discount = grossAmount - (item.Amount + item.Tax > 0 ? item.Amount - item.Tax + item.Tax : item.Amount);
                    var taxableAmount = grossAmount - (discount > 0 ? discount : 0);
                    var taxAmount = item.Tax;
                    var netAmount = item.Amount;

                    rows.Add(new SalesReturnDetailRowDto
                    {
                        // Header-level
                        InvoiceDate = header.ReturnDate,
                        InvoiceType = "Sales Return",
                        InvoiceNo = header.ReturnNumber,
                        MOP = header.RefundMethod.ToString(),
                        Customer = header.Customer?.Name ?? "",
                        TaxType = header.TaxType ?? "GST",
                        ContactNo = header.Customer?.MobileNumber ?? "",
                        Address = header.Customer?.Location ?? "",
                        GrossAmount = header.TotalAmount + header.Discount - header.RoundOff,
                        Discount = header.Discount,
                        TaxableAmount = header.TaxableAmount,
                        CgstAmount = header.CgstAmount,
                        SgstAmount = header.SgstAmount,
                        IgstAmount = header.TaxType == "VAT" ? 0m : header.IgstAmount,
                        VatAmount = header.TaxType == "VAT" ? header.IgstAmount : 0m,
                        RoundOff = header.RoundOff,
                        BillAmount = header.TotalAmount,

                        // Item-level
                        ProductCode = item.Item?.ItemCode ?? "",
                        ProductName = item.Item?.ItemName ?? "",
                        VariantName = item.Variant?.Name
                            ?? (item.Item != null && item.Item.NetWeight != null && item.Item.Unit != null
                                ? item.Item.NetWeight.Value.ToString("0.##") + item.Item.Unit
                                : null),
                        Barcode = item.Item?.Barcode ?? "",
                        Quantity = item.Quantity,
                        Unit = item.Item?.Unit ?? "",
                        Price = item.Rate,
                        Cost = item.CostRate,
                        GstPercent = gstPercent,
                        Amount = Math.Round(grossAmount, 2),
                        ItemDiscount = Math.Round(discount > 0 ? discount : 0, 2),
                        Taxable = Math.Round(taxableAmount, 2),
                        Tax = Math.Round(taxAmount, 2),
                        NetAmount = Math.Round(netAmount, 2)
                    });
                }
            }

            var total = new SalesReturnDetailTotalDto
            {
                GrossAmount = Math.Round(rows.Sum(r => r.GrossAmount), 2),
                Discount = Math.Round(rows.Sum(r => r.Discount), 2),
                TaxableAmount = Math.Round(rows.Sum(r => r.TaxableAmount), 2),
                CgstAmount = Math.Round(rows.Sum(r => r.CgstAmount), 2),
                SgstAmount = Math.Round(rows.Sum(r => r.SgstAmount), 2),
                IgstAmount = Math.Round(rows.Sum(r => r.IgstAmount), 2),
                VatAmount = Math.Round(rows.Sum(r => r.VatAmount), 2),
                RoundOff = Math.Round(rows.Sum(r => r.RoundOff), 2),
                BillAmount = Math.Round(rows.Sum(r => r.BillAmount), 2),
                TotalQuantity = rows.Sum(r => r.Quantity),
                TotalAmount = Math.Round(rows.Sum(r => r.NetAmount), 2),
                TotalTaxable = Math.Round(rows.Sum(r => r.Taxable), 2),
                TotalTax = Math.Round(rows.Sum(r => r.Tax), 2)
            };

            return Ok(new SalesReturnDetailResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                SaleType = saleType ?? "all",
                Rows = rows,
                Total = total
            });
        }

        /// <summary>
        /// Get Purchase Return Detail Report - flat denormalized report with header and item details
        /// </summary>
        [HttpGet("PurchaseReturnDetail")]
        public async Task<ActionResult<PurchaseReturnDetailResponse>> GetPurchaseReturnDetail(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] string? purchaseType = "all")
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();

            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Build query
            var query = _db.PurchaseReturns
                .Include(h => h.Vendor)
                .Include(h => h.PurchaseHeader)
                .Include(h => h.PurchaseReturnItems).ThenInclude(i => i.Item)
                .Include(h => h.PurchaseReturnItems).ThenInclude(i => i.Variant)
                .AsNoTracking()
                .Where(h => h.StoreId == storeId)
                .Where(h => effectiveBranchId == null || h.BranchId == effectiveBranchId)
                .Where(h => h.ReturnDate >= startDate && h.ReturnDate <= endDate);

            if (!string.IsNullOrWhiteSpace(purchaseType) && !purchaseType.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(h => h.PurchaseHeader != null && h.PurchaseHeader.PurchaseType == purchaseType);
            }

            var returns = await query.OrderBy(h => h.ReturnDate).ToListAsync();

            var rows = new List<PurchaseReturnDetailRowDto>();

            foreach (var header in returns)
            {
                foreach (var item in header.PurchaseReturnItems)
                {
                    var grossAmount = item.Rate * item.Quantity;
                    var discountAmt = item.DiscountAmount;
                    var taxableAmount = grossAmount - discountAmt;
                    var taxAmount = item.TaxAmount;
                    var netAmount = item.LineTotal;

                    // Return tax type follows the source purchase; fall back to the stored value.
                    var taxType = !string.IsNullOrWhiteSpace(header.PurchaseHeader?.TaxType)
                        ? header.PurchaseHeader!.TaxType
                        : (header.TaxType ?? "GST");

                    // Split tax into CGST/SGST for GST type; IGST and VAT stay as single amounts
                    var halfTax = Math.Round(taxAmount / 2, 2);
                    var cgst = taxType == "GST" ? halfTax : 0m;
                    var sgst = taxType == "GST" ? halfTax : 0m;
                    var igst = taxType == "IGST" ? taxAmount : 0m;
                    var vat = taxType == "VAT" ? taxAmount : 0m;

                    rows.Add(new PurchaseReturnDetailRowDto
                    {
                        // Header-level
                        InvoiceDate = header.ReturnDate,
                        InvoiceType = "Purchase Return",
                        InvoiceNo = header.ReturnNumber,
                        PurchaseInvoiceNo = header.PurchaseHeader?.InvoiceNumber ?? "",
                        MOP = header.PaymentType,
                        Vendor = header.Vendor?.VendorName ?? "",
                        TaxType = taxType,
                        ContactNo = header.Vendor?.MobileNumber ?? "",
                        Address = header.Vendor?.Address ?? "",
                        GrossAmount = header.SubTotal,
                        Discount = header.SubTotal - (header.GrandTotal - header.TaxAmount),
                        TaxableAmount = header.GrandTotal - header.TaxAmount,
                        CgstAmount = cgst,
                        SgstAmount = sgst,
                        IgstAmount = igst,
                        VatAmount = vat,
                        RoundOff = 0m,
                        BillAmount = header.GrandTotal,

                        // Item-level
                        ProductCode = item.Item?.ItemCode ?? "",
                        ProductName = item.Item?.ItemName ?? "",
                        VariantName = item.Variant?.Name
                            ?? (item.Item != null && item.Item.NetWeight != null && item.Item.Unit != null
                                ? item.Item.NetWeight.Value.ToString("0.##") + item.Item.Unit
                                : null),
                        Barcode = item.Item?.Barcode ?? "",
                        Quantity = item.Quantity,
                        Unit = item.Item?.Unit ?? "",
                        Price = item.Rate,
                        GstPercent = item.TaxPercent,
                        Amount = Math.Round(grossAmount, 2),
                        ItemDiscount = Math.Round(discountAmt, 2),
                        Taxable = Math.Round(taxableAmount, 2),
                        Tax = Math.Round(taxAmount, 2),
                        NetAmount = Math.Round(netAmount, 2)
                    });
                }
            }

            var total = new PurchaseReturnDetailTotalDto
            {
                GrossAmount = Math.Round(rows.Sum(r => r.GrossAmount), 2),
                Discount = Math.Round(rows.Sum(r => r.Discount), 2),
                TaxableAmount = Math.Round(rows.Sum(r => r.TaxableAmount), 2),
                CgstAmount = Math.Round(rows.Sum(r => r.CgstAmount), 2),
                SgstAmount = Math.Round(rows.Sum(r => r.SgstAmount), 2),
                IgstAmount = Math.Round(rows.Sum(r => r.IgstAmount), 2),
                VatAmount = Math.Round(rows.Sum(r => r.VatAmount), 2),
                RoundOff = Math.Round(rows.Sum(r => r.RoundOff), 2),
                BillAmount = Math.Round(rows.Sum(r => r.BillAmount), 2),
                TotalQuantity = rows.Sum(r => r.Quantity),
                TotalAmount = Math.Round(rows.Sum(r => r.NetAmount), 2),
                TotalTaxable = Math.Round(rows.Sum(r => r.Taxable), 2),
                TotalTax = Math.Round(rows.Sum(r => r.Tax), 2)
            };

            return Ok(new PurchaseReturnDetailResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                Rows = rows,
                Total = total
            });
        }

        /// <summary>
        /// Get Sales Item Summary Report - showing item-wise quantity and total amount
        /// with filters for date range, branch, and sale type
        /// </summary>
        [HttpGet("SalesItemSummary")]
        public async Task<ActionResult<SalesItemSummaryResponse>> GetSalesItemSummary(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] string? saleType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();

            // If user is branch-level, they can only see their branch
            var effectiveBranchId = userBranchId ?? branchId;

            // Set default dates if not provided
            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            // Adjust toDate to end of day
            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            // Build sales query
            var salesQuery = _db.SalesItems
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                    .ThenInclude(i => i!.Category)
                .Include(si => si.Item)
                    .ThenInclude(i => i!.Manufacturer)
                .Include(si => si.Variant)
                .AsNoTracking()
                .Where(si => si.SalesHeader.StoreId == storeId)
                .Where(si => si.SalesHeader.Status == Domain.Enums.InvoiceStatus.Active
                          || si.SalesHeader.Status == Domain.Enums.InvoiceStatus.PartiallyReturned)
                .Where(si => effectiveBranchId == null || si.SalesHeader.BranchId == effectiveBranchId)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate);

            // Apply sale type filter
            var normalizedSaleType = saleType?.Trim().ToLower();
            if (!string.IsNullOrEmpty(normalizedSaleType) && normalizedSaleType != "all")
            {
                if (normalizedSaleType == "sale")
                    salesQuery = salesQuery.Where(si => si.SalesHeader.SaleType == "sale" || si.SalesHeader.SaleType == null);
                else if (normalizedSaleType == "localsale")
                    salesQuery = salesQuery.Where(si => si.SalesHeader.SaleType == "localsale");
            }

            var salesItems = await salesQuery
                .Select(si => new
                {
                    ItemId = si.ItemId ?? 0,
                    ItemCode = si.Item != null ? si.Item.ItemCode ?? "" : "",
                    ItemName = si.Item != null ? si.Item.ItemName ?? "" : si.CustomItemName ?? "",
                    VariantName = si.VariantName ?? (si.Variant != null ? si.Variant.Name : null)
                        ?? (si.Item != null && si.Item.NetWeight != null && si.Item.Unit != null
                            ? si.Item.NetWeight.Value.ToString("0.##") + si.Item.Unit
                            : (string?)null),
                    CategoryName = si.Item != null && si.Item.Category != null ? si.Item.Category.CategoryName : "DEFAULT",
                    ManufacturerName = si.Item != null && si.Item.Manufacturer != null ? si.Item.Manufacturer.Name : "NONE",
                    si.Rate,
                    Quantity = (decimal)si.Quantity,
                    si.Amount
                })
                .ToListAsync();

            // Group by item+variant and calculate totals
            var itemGroups = salesItems
                .GroupBy(i => new { i.ItemId, i.ItemCode, i.ItemName, i.VariantName, i.CategoryName, i.ManufacturerName, i.Rate })
                .Select(g => new SalesItemSummaryDto
                {
                    ItemCode = g.Key.ItemCode,
                    ItemName = g.Key.ItemName,
                    VariantName = g.Key.VariantName,
                    Category = g.Key.CategoryName,
                    Manufacturer = g.Key.ManufacturerName,
                    Price = g.Key.Rate,
                    Quantity = g.Sum(x => x.Quantity),
                    TotalAmount = g.Sum(x => x.Amount)
                })
                .OrderBy(i => i.ItemName)
                .ThenBy(i => i.VariantName)
                .ToList();

            // Calculate totals
            var total = new SalesItemSummaryTotalDto
            {
                TotalQuantity = itemGroups.Sum(i => i.Quantity),
                TotalAmount = Math.Round(itemGroups.Sum(i => i.TotalAmount), 2)
            };

            return Ok(new SalesItemSummaryResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                SaleType = saleType ?? "all",
                Items = itemGroups,
                Total = total
            });
        }

        [HttpGet("SalesCustomerItemWise")]
        public async Task<ActionResult<SalesCustomerItemWiseResponse>> GetSalesCustomerItemWise(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] int? customerId,
            [FromQuery] int? vendorId,
            [FromQuery] string? saleType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            var salesQuery = _db.SalesItems
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                .Include(si => si.Variant)
                .AsNoTracking()
                .Where(si => si.SalesHeader.StoreId == storeId)
                .Where(si => si.SalesHeader.Status == Domain.Enums.InvoiceStatus.Active
                          || si.SalesHeader.Status == Domain.Enums.InvoiceStatus.PartiallyReturned)
                .Where(si => effectiveBranchId == null || si.SalesHeader.BranchId == effectiveBranchId)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate);

            if (customerId.HasValue)
            {
                salesQuery = salesQuery.Where(si => si.SalesHeader.CustomerId == customerId.Value);
            }

            if (vendorId.HasValue && vendorId.Value > 0)
            {
                salesQuery = salesQuery.Where(si => si.SalesHeader.VendorId == vendorId.Value);
            }

            var normalizedSaleType = saleType?.Trim().ToLower();
            if (!string.IsNullOrEmpty(normalizedSaleType) && normalizedSaleType != "all")
            {
                if (normalizedSaleType == "sale")
                    salesQuery = salesQuery.Where(si => si.SalesHeader.SaleType == "sale" || si.SalesHeader.SaleType == null);
                else if (normalizedSaleType == "localsale")
                    salesQuery = salesQuery.Where(si => si.SalesHeader.SaleType == "localsale");
            }

            var salesItems = await salesQuery
                .Select(si => new
                {
                    CustomerId = si.SalesHeader.CustomerId,
                    VendorId = si.SalesHeader.VendorId,
                    InvoiceNo = si.SalesHeader.BillNo ?? si.SalesHeader.InvoiceNumber ?? "",
                    InvoiceDate = si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt,
                    ItemId = si.ItemId ?? 0,
                    ItemCode = si.Item != null ? si.Item.ItemCode ?? "" : "",
                    ItemName = si.Item != null ? si.Item.ItemName ?? "" : si.CustomItemName ?? "",
                    VariantName = si.VariantName ?? (si.Variant != null ? si.Variant.Name : null)
                        ?? (si.Item != null && si.Item.NetWeight != null && si.Item.Unit != null
                            ? si.Item.NetWeight.Value.ToString("0.##") + si.Item.Unit
                            : (string?)null),
                    si.Rate,
                    Quantity = (decimal)si.Quantity,
                    si.Amount,
                    si.TaxPercent,
                    GstType = si.GstType ?? (si.Item != null ? si.Item.GSTType : null) ?? "Exclusive",
                    si.DiscountPercent
                })
                .ToListAsync();

            var customerIds = salesItems.Where(s => s.CustomerId.HasValue).Select(s => s.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.MobileNumber })
                .ToDictionaryAsync(c => c.Id);

            var itemWiseVendors = await GetVendorPartiesAsync(salesItems.Select(s => s.VendorId));

            var rows = salesItems.Select(si =>
            {
                var custName = si.CustomerId.HasValue && customers.TryGetValue(si.CustomerId.Value, out var c)
                    ? (string)c.Name
                    : VendorOf(itemWiseVendors, si.VendorId)?.Name ?? "Walk-in Customer";

                decimal discount = 0;
                if (si.DiscountPercent > 0)
                {
                    var baseAmt = si.Rate * si.Quantity;
                    if (si.GstType.Equals(GstTypeInclusive, StringComparison.OrdinalIgnoreCase) && si.TaxPercent > 0)
                        baseAmt = Math.Round(baseAmt / (1 + si.TaxPercent / 100m), 2);
                    discount = Math.Round(baseAmt * (si.DiscountPercent / 100m), 2);
                }

                return new SalesCustomerItemWiseRowDto
                {
                    CustomerName = custName,
                    CustomerId = si.CustomerId,
                    InvoiceNo = si.InvoiceNo,
                    InvoiceDate = si.InvoiceDate,
                    ItemCode = si.ItemCode,
                    ItemName = si.ItemName,
                    VariantName = si.VariantName,
                    Rate = si.Rate,
                    Quantity = si.Quantity,
                    Discount = discount,
                    TaxPercent = si.TaxPercent,
                    Amount = si.Amount
                };
            })
            .OrderBy(r => r.CustomerName)
            .ThenBy(r => r.InvoiceDate)
            .ThenBy(r => r.ItemName)
            .ToList();

            return Ok(new SalesCustomerItemWiseResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                TotalQuantity = rows.Sum(r => r.Quantity),
                TotalDiscount = Math.Round(rows.Sum(r => r.Discount), 2),
                TotalAmount = Math.Round(rows.Sum(r => r.Amount), 2),
                Rows = rows
            });
        }

        [HttpGet("GstItemWiseSummary")]
        public async Task<ActionResult<GstItemWiseSummaryResponse>> GetGstItemWiseSummary(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] int? customerId,
            [FromQuery] int? vendorId,
            [FromQuery] string? saleType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? (branchId.HasValue && branchId.Value > 0 ? branchId : null);

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            if (endDate.TimeOfDay == TimeSpan.Zero)
                endDate = endDate.Date.AddDays(1).AddTicks(-1);

            var query = _db.SalesItems
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                .AsNoTracking()
                .Where(si => si.SalesHeader.StoreId == storeId)
                .Where(si => si.SalesHeader.Status == Domain.Enums.InvoiceStatus.Active
                          || si.SalesHeader.Status == Domain.Enums.InvoiceStatus.PartiallyReturned)
                .Where(si => effectiveBranchId == null || si.SalesHeader.BranchId == effectiveBranchId)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) >= startDate)
                .Where(si => (si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt) <= endDate);

            if (customerId.HasValue)
                query = query.Where(si => si.SalesHeader.CustomerId == customerId.Value);

            if (vendorId.HasValue && vendorId.Value > 0)
                query = query.Where(si => si.SalesHeader.VendorId == vendorId.Value);

            var normalizedSaleType = saleType?.Trim().ToLower();
            if (!string.IsNullOrEmpty(normalizedSaleType) && normalizedSaleType != "all")
            {
                if (normalizedSaleType == "sale")
                    query = query.Where(si => si.SalesHeader.SaleType == "sale" || si.SalesHeader.SaleType == null);
                else if (normalizedSaleType == "localsale")
                    query = query.Where(si => si.SalesHeader.SaleType == "localsale");
            }

            var lines = await query
                .Select(si => new
                {
                    CustomerId = si.SalesHeader.CustomerId,
                    VendorId = si.SalesHeader.VendorId,
                    BranchId = si.SalesHeader.BranchId,
                    InvoiceNo = si.SalesHeader.BillNo ?? si.SalesHeader.InvoiceNumber ?? "",
                    InvoiceDate = si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt,
                    TaxType = si.SalesHeader.TaxType,
                    SaleType = si.SalesHeader.SaleType,
                    ItemName = si.Item != null ? si.Item.ItemName ?? "" : si.CustomItemName ?? "",
                    Unit = si.Item != null ? (si.Item.Unit ?? si.Item.BaseUnit) : null,
                    Hsn = si.Item != null ? (si.Item.HSNCode ?? si.Item.SACCode) : null,
                    si.Rate,
                    Quantity = (decimal)si.Quantity,
                    si.TaxPercent,
                    si.DiscountPercent,
                    GstType = si.GstType ?? (si.Item != null ? si.Item.GSTType : null) ?? "Exclusive"
                })
                .ToListAsync();

            var customerIds = lines.Where(l => l.CustomerId.HasValue).Select(l => l.CustomerId!.Value).Distinct().ToList();
            var customers = await _db.Customers
                .Where(c => customerIds.Contains(c.Id))
                .Select(c => new { c.Id, c.Name, c.GSTIN })
                .ToDictionaryAsync(c => c.Id);

            var branchIds = lines.Where(l => l.BranchId.HasValue).Select(l => l.BranchId!.Value).Distinct().ToList();
            var branches = await _db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .Select(b => new { b.Id, b.BranchName })
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            var gstItemVendors = await GetVendorPartiesAsync(lines.Select(l => l.VendorId));

            var rows = lines.Select(l =>
            {
                var custName = l.CustomerId.HasValue && customers.TryGetValue(l.CustomerId.Value, out var c)
                    ? (string)c.Name
                    : VendorOf(gstItemVendors, l.VendorId)?.Name ?? "Walk-in Customer";
                var gstin = l.CustomerId.HasValue && customers.TryGetValue(l.CustomerId.Value, out var c2)
                    ? c2.GSTIN
                    : VendorOf(gstItemVendors, l.VendorId)?.GstNumber;

                var gross = Math.Round(l.Rate * l.Quantity, 2);
                var baseExcl = gross;
                if (l.GstType.Equals(GstTypeInclusive, StringComparison.OrdinalIgnoreCase) && l.TaxPercent > 0)
                    baseExcl = Math.Round(gross / (1 + l.TaxPercent / 100m), 2);

                var discountAmt = l.DiscountPercent > 0 ? Math.Round(baseExcl * (l.DiscountPercent / 100m), 2) : 0m;
                var taxable = baseExcl - discountAmt;
                var taxAmt = Math.Round(taxable * l.TaxPercent / 100m, 2);

                decimal igst = 0, cgst = 0, sgst = 0;
                if (taxAmt > 0)
                {
                    if (string.Equals(l.TaxType, "IGST", StringComparison.OrdinalIgnoreCase))
                        igst = taxAmt;
                    else if (string.Equals(l.TaxType, "GST", StringComparison.OrdinalIgnoreCase))
                    {
                        cgst = Math.Round(taxAmt / 2m, 2);
                        sgst = taxAmt - cgst;
                    }
                }

                return new GstReportRowDto
                {
                    InvoiceNo = l.InvoiceNo,
                    InvoiceDate = l.InvoiceDate,
                    BranchId = l.BranchId,
                    BranchName = l.BranchId.HasValue && branches.ContainsKey(l.BranchId.Value)
                        ? branches[l.BranchId.Value] ?? string.Empty
                        : string.Empty,
                    PartyAcName = custName,
                    PartyGstin = gstin ?? "",
                    State = GetStateFromGstin(gstin),
                    ItemName = l.ItemName,
                    Unit = l.Unit ?? "",
                    HsnSac = l.Hsn ?? "",
                    GstPercent = l.TaxPercent,
                    Quantity = l.Quantity,
                    Rate = l.Rate,
                    Amount = gross,
                    TaxableAmount = taxable,
                    IgstAmount = igst,
                    CgstAmount = cgst,
                    SgstAmount = sgst,
                    Total = taxable + taxAmt,
                    InvoiceTypeName = string.Equals(l.SaleType, "localsale", StringComparison.OrdinalIgnoreCase) ? "Local Sales" : "Sales"
                };
            })
            .OrderBy(r => r.InvoiceDate)
            .ThenBy(r => r.InvoiceNo)
            .ThenBy(r => r.ItemName)
            .ToList();

            return Ok(new GstItemWiseSummaryResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                TotalTaxableAmount = Math.Round(rows.Sum(r => r.TaxableAmount), 2),
                TotalIgstAmount = Math.Round(rows.Sum(r => r.IgstAmount), 2),
                TotalCgstAmount = Math.Round(rows.Sum(r => r.CgstAmount), 2),
                TotalSgstAmount = Math.Round(rows.Sum(r => r.SgstAmount), 2),
                TotalAmount = Math.Round(rows.Sum(r => r.Total), 2),
                Rows = rows
            });
        }

        // Derives the party state from the first two digits (state code) of a GSTIN.
        private static string GetStateFromGstin(string? gstin)
        {
            if (string.IsNullOrWhiteSpace(gstin) || gstin.Length < 2)
                return "";
            return GstStateCodes.TryGetValue(gstin.Substring(0, 2), out var state) ? state : "";
        }

        private static readonly Dictionary<string, string> GstStateCodes = new()
        {
            ["01"] = "Jammu and Kashmir", ["02"] = "Himachal Pradesh", ["03"] = "Punjab",
            ["04"] = "Chandigarh", ["05"] = "Uttarakhand", ["06"] = "Haryana",
            ["07"] = "Delhi", ["08"] = "Rajasthan", ["09"] = "Uttar Pradesh",
            ["10"] = "Bihar", ["11"] = "Sikkim", ["12"] = "Arunachal Pradesh",
            ["13"] = "Nagaland", ["14"] = "Manipur", ["15"] = "Mizoram",
            ["16"] = "Tripura", ["17"] = "Meghalaya", ["18"] = "Assam",
            ["19"] = "West Bengal", ["20"] = "Jharkhand", ["21"] = "Odisha",
            ["22"] = "Chhattisgarh", ["23"] = "Madhya Pradesh", ["24"] = "Gujarat",
            ["25"] = "Daman and Diu", ["26"] = "Dadra and Nagar Haveli", ["27"] = "Maharashtra",
            ["28"] = "Andhra Pradesh (Old)", ["29"] = "Karnataka", ["30"] = "Goa",
            ["31"] = "Lakshadweep", ["32"] = "Kerala", ["33"] = "Tamil Nadu",
            ["34"] = "Puducherry", ["35"] = "Andaman and Nicobar Islands", ["36"] = "Telangana",
            ["37"] = "Andhra Pradesh", ["38"] = "Ladakh", ["97"] = "Other Territory"
        };

        [HttpGet("PurchaseVendorItemWise")]
        public async Task<ActionResult<PurchaseVendorItemWiseResponse>> GetPurchaseVendorItemWise(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] int? vendorId,
            [FromQuery] string? purchaseType)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = fromDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date.AddMonths(-1);
            var endDate = toDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            if (endDate.TimeOfDay == TimeSpan.Zero)
            {
                endDate = endDate.Date.AddDays(1).AddTicks(-1);
            }

            var query = _db.PurchaseItems
                .Include(pi => pi.PurchaseHeader)
                .Include(pi => pi.Item)
                .Include(pi => pi.Variant)
                .AsNoTracking()
                .Where(pi => pi.PurchaseHeader != null && pi.PurchaseHeader.StoreId == storeId)
                .Where(pi => effectiveBranchId == null || pi.PurchaseHeader!.BranchId == effectiveBranchId)
                .Where(pi => pi.PurchaseHeader!.InvoiceDate >= startDate && pi.PurchaseHeader!.InvoiceDate <= endDate);

            if (vendorId.HasValue)
            {
                query = query.Where(pi => pi.PurchaseHeader!.VendorId == vendorId.Value);
            }

            var normalizedType = purchaseType?.Trim().ToLower();
            if (!string.IsNullOrEmpty(normalizedType) && normalizedType != "all")
            {
                query = query.Where(pi => pi.PurchaseHeader!.PurchaseType == normalizedType);
            }

            var items = await query
                .Select(pi => new
                {
                    pi.PurchaseHeader!.VendorId,
                    VendorName = pi.PurchaseHeader.Vendor != null ? pi.PurchaseHeader.Vendor.VendorName : "",
                    InvoiceNo = pi.PurchaseHeader.InvoiceNumber,
                    InvoiceDate = pi.PurchaseHeader.InvoiceDate,
                    ItemCode = pi.Item != null ? pi.Item.ItemCode ?? "" : "",
                    ItemName = pi.Item != null ? pi.Item.ItemName ?? "" : "",
                    VariantName = pi.Variant != null ? pi.Variant.Name : (string?)null,
                    pi.Rate,
                    pi.Quantity,
                    pi.DiscountPercent,
                    pi.DiscountAmount,
                    pi.TaxPercent,
                    pi.LineTotal
                })
                .ToListAsync();

            var rows = items.Select(pi => new PurchaseVendorItemWiseRowDto
            {
                VendorName = pi.VendorName,
                VendorId = pi.VendorId,
                InvoiceNo = pi.InvoiceNo,
                InvoiceDate = pi.InvoiceDate,
                ItemCode = pi.ItemCode,
                ItemName = pi.ItemName,
                VariantName = pi.VariantName,
                Rate = pi.Rate,
                Quantity = pi.Quantity,
                Discount = pi.DiscountAmount,
                TaxPercent = pi.TaxPercent,
                Amount = pi.LineTotal
            })
            .OrderBy(r => r.VendorName)
            .ThenBy(r => r.InvoiceDate)
            .ThenBy(r => r.ItemName)
            .ToList();

            return Ok(new PurchaseVendorItemWiseResponse
            {
                FromDate = startDate,
                ToDate = endDate,
                BranchId = effectiveBranchId,
                TotalQuantity = rows.Sum(r => r.Quantity),
                TotalDiscount = Math.Round(rows.Sum(r => r.Discount), 2),
                TotalAmount = Math.Round(rows.Sum(r => r.Amount), 2),
                Rows = rows
            });
        }

        [HttpGet("CancellationReport")]
        public async Task<IActionResult> GetCancellationReport(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int? branchId,
            [FromQuery] string? type)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = userBranchId ?? branchId;

            var startDate = (fromDate ?? DateTime.Today).Date;
            var endDate = (toDate ?? DateTime.Today).Date.AddDays(1);

            var query = _db.Set<Domain.Models.CancellationLog>()
                .Where(c => c.StoreId == storeId)
                .Where(c => c.CancelledAt >= startDate && c.CancelledAt < endDate);

            if (effectiveBranchId.HasValue)
                query = query.Where(c => c.BranchId == effectiveBranchId.Value);

            if (!string.IsNullOrEmpty(type) && !type.Equals("All", StringComparison.OrdinalIgnoreCase))
                query = query.Where(c => c.Type == type);

            var userIds = await query
                .Where(c => c.CancelledByUserId != null)
                .Select(c => c.CancelledByUserId!)
                .Distinct()
                .ToListAsync();

            var userNames = await _db.Users
                .Where(u => userIds.Contains(u.Id))
                .Select(u => new { u.Id, u.FullName, u.UserName })
                .ToDictionaryAsync(u => u.Id, u => u.FullName ?? u.UserName ?? u.Id);

            var logs = await query
                .OrderByDescending(c => c.CancelledAt)
                .Select(c => new CancellationReportItemDto
                {
                    Date = c.CancelledAt,
                    Type = c.Type,
                    InvoiceNumber = c.InvoiceNumber,
                    KotNo = c.KotNo,
                    ItemName = c.ItemName,
                    CancelQuantity = c.CancelQuantity,
                    Amount = c.Amount,
                    Reason = c.Reason,
                    CancelledBy = c.CancelledByUserId
                })
                .ToListAsync();

            foreach (var log in logs)
            {
                if (log.CancelledBy != null && userNames.TryGetValue(log.CancelledBy, out var name))
                    log.CancelledBy = name;
            }

            return Ok(logs);
        }
    }

    // Stock History Report DTOs
    public class StockHistoryResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int ProductId { get; set; }
        public string ProductCode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public int? BranchId { get; set; }
        public List<StockHistoryDetailDto> Details { get; set; } = new();
        public StockHistoryTotalDto Total { get; set; } = new();
    }

    public class StockHistoryDetailDto
    {
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
        public decimal QuantityIn { get; set; }
        public decimal QuantityOut { get; set; }
    }

    public class StockHistoryTotalDto
    {
        public decimal TotalQuantityIn { get; set; }
        public decimal TotalQuantityOut { get; set; }
    }

    // Stock Category-wise Report DTOs
    public class StockCategoryResponse
    {
        public DateTime ToDate { get; set; }
        public int? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public int? BranchId { get; set; }
        public List<StockCategoryDetailDto> Details { get; set; } = new();
        public StockCategoryTotalDto Total { get; set; } = new();
    }

    public class StockCategoryDetailDto
    {
        public int SlNo { get; set; }
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public decimal Quantity { get; set; }
        public string Unit { get; set; } = string.Empty;
        public decimal PRate { get; set; }
        public decimal StockValue { get; set; }
    }

    public class StockCategoryTotalDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalPRate { get; set; }
        public decimal TotalStockValue { get; set; }
    }

    // Stock Manufacturer-wise Report DTOs
    public class StockManufacturerResponse
    {
        public DateTime ToDate { get; set; }
        public int? ManufacturerId { get; set; }
        public string? ManufacturerName { get; set; }
        public int? BranchId { get; set; }
        public List<StockManufacturerDetailDto> Details { get; set; } = new();
        public StockManufacturerTotalDto Total { get; set; } = new();
    }

    public class StockManufacturerDetailDto
    {
        public int SlNo { get; set; }
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public decimal Quantity { get; set; }
        public string Unit { get; set; } = string.Empty;
        public decimal PRate { get; set; }
        public decimal StockValue { get; set; }
    }

    public class StockManufacturerTotalDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalPRate { get; set; }
        public decimal TotalStockValue { get; set; }
    }

    // Closing Stock Report DTOs
    public class ClosingStockResponse
    {
        public DateTime ToDate { get; set; }
        public int? ProductId { get; set; }
        public int? CategoryId { get; set; }
        public int? ManufacturerId { get; set; }
        public int? BranchId { get; set; }
        public List<ClosingStockDetailDto> Details { get; set; } = new();
        public ClosingStockTotalDto Total { get; set; } = new();
    }

    public class ClosingStockDetailDto
    {
        public int SlNo { get; set; }
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; } // For Feature variants
        public string Unit { get; set; } = string.Empty;
        public decimal MRP { get; set; }
        public decimal Quantity { get; set; }
        public decimal PRate { get; set; }
        public decimal StockValue { get; set; }
    }

    public class ClosingStockTotalDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalPRate { get; set; }
        public decimal TotalStockValue { get; set; }
    }

    // Purchase Tax Split Report DTOs
    public class PurchaseTaxSplitResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public string Country { get; set; } = string.Empty;
        public string CurrencyCode { get; set; } = string.Empty;
        public string TaxType { get; set; } = "GST";
        public List<PurchaseTaxSplitDetailDto> Details { get; set; } = new();
        public PurchaseTaxSplitTotalDto Total { get; set; } = new();
    }

    public class PurchaseTaxSplitDetailDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
        public string MOP { get; set; } = string.Empty;
        public string GSTIN { get; set; } = string.Empty;
        public string TaxType { get; set; } = "GST";

        // GST buckets (Amount/Sgst/Cgst) appear for GST stores; VAT buckets (VatAmount/Vat) for VAT stores.
        // The irrelevant group is null and omitted from JSON.

        // 0%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat0 { get; set; }

        // 1%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat1 { get; set; }

        // 3%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat3 { get; set; }

        // 5%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat5 { get; set; }

        // 10%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat10 { get; set; }

        // 12%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat12 { get; set; }

        // 15%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat15 { get; set; }

        // 18%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat18 { get; set; }

        // 20%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat20 { get; set; }

        // 40%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat40 { get; set; }

        public decimal CashDiscount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal Total { get; set; }
    }

    public class PurchaseTaxSplitTotalDto
    {
        // 0%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat0 { get; set; }

        // 1%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat1 { get; set; }

        // 3%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat3 { get; set; }

        // 5%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat5 { get; set; }

        // 10%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat10 { get; set; }

        // 12%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat12 { get; set; }

        // 15%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat15 { get; set; }

        // 18%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat18 { get; set; }

        // 20%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat20 { get; set; }

        // 40%
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat40 { get; set; }

        public decimal CashDiscount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal Total { get; set; }
    }

    // Sales Tax Split Report DTOs
    public class SalesTaxSplitResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public string Country { get; set; } = string.Empty;
        public string CurrencyCode { get; set; } = string.Empty;
        public string TaxType { get; set; } = "GST";
        public List<SalesTaxSplitDetailDto> Details { get; set; } = new();
        public SalesTaxSplitTotalDto Total { get; set; } = new();
    }

    public class SalesTaxSplitDetailDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
        public string MOP { get; set; } = string.Empty;
        public string GSTIN { get; set; } = string.Empty;
        public string TaxType { get; set; } = "GST";

        // GST buckets (Amount/Sgst/Cgst) for GST stores; VAT buckets (VatAmount/Vat) for VAT stores.
        // Buckets outside the country's rates and the non-active regime are null and omitted.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat0 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat1 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat3 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat5 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat10 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat12 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat15 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat18 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat20 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat40 { get; set; }

        public decimal CashDiscount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal Total { get; set; }
    }

    public class SalesTaxSplitTotalDto
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat0 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat1 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat3 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat5 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat10 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat12 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat15 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat18 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat20 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Sgst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Cgst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat40 { get; set; }

        public decimal CashDiscount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal Total { get; set; }
    }

    // Sales Tax Split Summary DTOs
    public class SalesTaxSplitSummaryResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public string Country { get; set; } = string.Empty;
        public string CurrencyCode { get; set; } = string.Empty;
        public string TaxType { get; set; } = "GST";
        public List<SalesTaxSplitSummaryDetailDto> Details { get; set; } = new();
        public SalesTaxSplitSummaryTotalDto Total { get; set; } = new();
    }

    public class SalesTaxSplitSummaryDetailDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public string InvoiceType { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string TaxType { get; set; } = "GST";

        // GST buckets (Amount/Gst) for GST stores; VAT buckets (VatAmount/Vat) for VAT stores.
        // Buckets outside the country's rates and the non-active regime are null and omitted.
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat0 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat1 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat3 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat5 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat10 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat12 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat15 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat18 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat20 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat40 { get; set; }
    }

    public class SalesTaxSplitSummaryTotalDto
    {
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount0 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat0 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount1 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat1 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount3 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat3 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount5 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat5 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount10 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat10 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount12 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat12 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount15 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat15 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount18 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat18 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount20 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat20 { get; set; }

        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Amount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Gst40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? VatAmount40 { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] public decimal? Vat40 { get; set; }
    }

    // GSTR1 DTOs
    public class Gstr1B2BDetailDto
    {
        public int No { get; set; }
        public string GSTIN { get; set; } = string.Empty;
        public string ReceiverName { get; set; } = string.Empty;
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public decimal InvoiceValue { get; set; }
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string PlaceOfSupply { get; set; } = string.Empty;
        public string ReverseCharge { get; set; } = "N";
        public string InvoiceType { get; set; } = string.Empty;
        public string ECommerceGSTIN { get; set; } = string.Empty;
        public decimal Rate { get; set; }
        public decimal TaxableValue { get; set; }
        public decimal IntegratedTax { get; set; }
        public decimal CentralTax { get; set; }
        public decimal StateUTTax { get; set; }
        public decimal CessAmount { get; set; }
        public decimal TotalTaxAmt { get; set; }
    }

    public class Gstr1B2CDetailDto
    {
        public int No { get; set; }
        public string InvoiceNumber { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public decimal InvoiceValue { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string InvoiceType { get; set; } = string.Empty;
        public string PlaceOfSupply { get; set; } = string.Empty;
        public decimal Rate { get; set; }
        public decimal TaxableValue { get; set; }
        public decimal IntegratedTax { get; set; }
        public decimal CentralTax { get; set; }
        public decimal StateUTTax { get; set; }
        public decimal CessAmount { get; set; }
        public decimal TotalTaxAmt { get; set; }
        public string ECommerceGSTIN { get; set; } = string.Empty;
    }

    public class Gstr1HsnDetailDto
    {
        public int No { get; set; }
        public string HSN { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string UQC { get; set; } = string.Empty;
        public decimal TotalQuantity { get; set; }
        public decimal TotalValue { get; set; }
        public decimal TaxableValue { get; set; }
        public decimal GstPercent { get; set; }
        public decimal IntegratedTax { get; set; }
        public decimal CentralTax { get; set; }
        public decimal StateUTTax { get; set; }
        public decimal CessAmount { get; set; }
        public decimal TotalTaxAmt { get; set; }
    }

    // Purchase Register DTOs
    public class PurchaseRegisterResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public int? VendorId { get; set; }
        public List<PurchaseRegisterDetailDto> Details { get; set; } = new();
        public PurchaseRegisterTotalDto Total { get; set; } = new();
    }

    public class PurchaseRegisterDetailDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string RefNo { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
        public string Narration { get; set; } = string.Empty;
        public string GSTIN { get; set; } = string.Empty;
        public decimal TaxableAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class PurchaseRegisterTotalDto
    {
        public decimal TotalTaxableAmount { get; set; }
        public decimal TotalTaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    // Sales Register DTOs
    public class SalesRegisterResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }
        public List<SalesRegisterDetailDto> Details { get; set; } = new();
        public SalesRegisterTotalDto Total { get; set; } = new();
    }

    public class SalesRegisterDetailDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string RefNo { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
        public string Narration { get; set; } = string.Empty;
        public string GSTIN { get; set; } = string.Empty;
        public decimal TaxableAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class SalesRegisterTotalDto
    {
        public decimal TotalTaxableAmount { get; set; }
        public decimal TotalTaxAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    // Sales Profit Analysis Detail DTOs
    public class SalesProfitAnalysisDetailResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public int? CategoryId { get; set; }
        public int? ItemId { get; set; }
        public List<SalesProfitAnalysisDetailDto> Details { get; set; } = new();
        public SalesProfitAnalysisDetailTotalDto Total { get; set; } = new();
    }

    public class SalesProfitAnalysisDetailDto
    {
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Price { get; set; }
        public decimal Taxable { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal NetAmount { get; set; }
        public decimal CostValue { get; set; }
        public decimal SaleValue { get; set; }
        public decimal Profit { get; set; }
    }

    public class SalesProfitAnalysisDetailTotalDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalTaxable { get; set; }
        public decimal TotalTaxAmount { get; set; }
        public decimal TotalNetAmount { get; set; }
        public decimal TotalCostValue { get; set; }
        public decimal TotalSaleValue { get; set; }
        public decimal TotalProfit { get; set; }
    }

    // Invoice Wise Profit DTOs
    public class InvoiceWiseProfitResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }
        public List<InvoiceWiseProfitDto> Invoices { get; set; } = new();
        public InvoiceWiseProfitTotalDto Total { get; set; } = new();
    }

    public class InvoiceWiseProfitDto
    {
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public string Customer { get; set; } = string.Empty;
        public decimal GrossAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal InvoiceDiscount { get; set; }
        public decimal CashDiscount { get; set; }
        public decimal BillAmount { get; set; }
        public decimal CostValue { get; set; }
        public decimal SaleValue { get; set; }
        public decimal BillProfit { get; set; }
    }

    public class InvoiceWiseProfitTotalDto
    {
        public decimal TotalGrossAmount { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalTaxableAmount { get; set; }
        public decimal TotalTaxAmount { get; set; }
        public decimal TotalRoundOff { get; set; }
        public decimal TotalInvoiceDiscount { get; set; }
        public decimal TotalCashDiscount { get; set; }
        public decimal TotalBillAmount { get; set; }
        public decimal TotalCostValue { get; set; }
        public decimal TotalSaleValue { get; set; }
        public decimal TotalBillProfit { get; set; }
    }

    // Sales Category Wise Profit DTOs
    public class SalesCategoryWiseProfitResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; } // null means all branches
        public int? CategoryId { get; set; } // null means all categories
        public List<SalesCategoryWiseProfitDto> Categories { get; set; } = new();
        public SalesCategoryWiseProfitTotalDto Total { get; set; } = new();
    }

    public class SalesCategoryWiseProfitDto
    {
        public int CategoryId { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string SubCategory { get; set; } = string.Empty; // CategoryName displayed as SubCategory
        public decimal Quantity { get; set; }
        public decimal CostValue { get; set; }
        public decimal SaleValue { get; set; }
        public decimal Profit { get; set; }
        public decimal ProfitMargin { get; set; } // Profit margin percentage
    }

    public class SalesCategoryWiseProfitTotalDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalCostValue { get; set; }
        public decimal TotalSaleValue { get; set; }
        public decimal TotalProfit { get; set; }
        public decimal TotalProfitMargin { get; set; } // Overall profit margin percentage
    }

    // Report Category DTO for dropdowns/filters
    public class ReportCategoryDto
    {
        public int Id { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
    }

    // Day Book DTOs
    public class DayBookResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; } // null means all branches
        public DayBookSummaryDto Summary { get; set; } = new();
        public List<DayBookTransactionDto> Transactions { get; set; } = new();
    }

    public class DayBookSummaryDto
    {
        public decimal TotalGrossAmount { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalTaxableAmount { get; set; }
        public decimal TotalExempted { get; set; }
        public decimal TotalTaxAmount { get; set; }
        public decimal TotalRoundOff { get; set; }
        public decimal TotalCashDiscount { get; set; }
        public decimal TotalCashAmount { get; set; }
        public decimal TotalCardAmount { get; set; }
        public decimal TotalUpiAmount { get; set; }
        public decimal TotalCreditAmount { get; set; }
        public decimal TotalBillAmount { get; set; }
        public int TotalSales { get; set; }
        public int TotalReturns { get; set; }
        public int TotalTransactions { get; set; }
        public int TotalRoomPayments { get; set; }
        public decimal TotalRoomAmount { get; set; }
    }

    public class DayBookTransactionDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string InvoiceTime { get; set; } = string.Empty;
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public string MOP { get; set; } = string.Empty; // Mode of Payment
        public string Party { get; set; } = string.Empty;
        public string GSTIN { get; set; } = string.Empty;
        public string TaxType { get; set; } = string.Empty;
        public string ContactNo { get; set; } = string.Empty;
        public decimal GrossAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal Exempted { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal CashDiscount { get; set; }
        public decimal CashAmount { get; set; }
        public decimal CardAmount { get; set; }
        public decimal UpiAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public decimal BillAmount { get; set; }
        public decimal IncentiveAmount { get; set; }
    }

    public class StatementOfAccountResponse
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerCode { get; set; } = string.Empty;
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal ClosingBalance { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public List<StatementTransactionDto> Transactions { get; set; } = new();
    }

    public class StatementTransactionDto
    {
        public DateTime Date { get; set; }
        public string TransactionType { get; set; } = string.Empty;
        public string ReferenceNo { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public decimal Balance { get; set; }
    }

    public class OutstandingCustomersListResponse
    {
        public decimal TotalCreditAmount { get; set; }
        public decimal TotalOutstandingAmount { get; set; }
        public List<OutstandingCustomerListDto> Customers { get; set; } = new();
    }

    public class OutstandingCustomerListDto
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerCode { get; set; } = string.Empty;
        public string CustomerNumber { get; set; } = string.Empty;
        public decimal TotalCreditAmount { get; set; }
        public decimal TotalOutstandingAmount { get; set; }
    }

    public class OutstandingCustomerTransactionDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public decimal BalanceAmount { get; set; }
    }

    public class OutstandingCustomerReportResponse
    {
        public decimal TotalCreditAmount { get; set; }
        public decimal TotalOutstandingAmount { get; set; }
        public int TotalCustomers { get; set; }
        public List<OutstandingCustomerTransactionDto> Transactions { get; set; } = new();
    }

    public class AgingReportResponse
    {
        public AgingSummaryDto Summary { get; set; } = new();
        public List<AgingDetailDto> Details { get; set; } = new();
    }

    public class AgingSummaryDto
    {
        public decimal Days0To30 { get; set; }
        public decimal Days31To60 { get; set; }
        public decimal Days61To90 { get; set; }
        public decimal Days90Plus { get; set; }
        public decimal TotalOutstanding { get; set; }
    }

    public class AgingDetailDto
    {
        public int No { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerCode { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public decimal InvoiceAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal BalanceAmount { get; set; }
        public int DaysOutstanding { get; set; }
        public string AgingBucket { get; set; } = string.Empty;
    }

    public class CustomerUnpaidInvoicesResponse
    {
        public int CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string CustomerCode { get; set; } = string.Empty;
        public decimal TotalOutstanding { get; set; }
        public List<CustomerUnpaidInvoiceDto> Invoices { get; set; } = new();
    }

    public class CustomerUnpaidInvoiceDto
    {
        public int InvoiceId { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public decimal InvoiceAmount { get; set; }
        public decimal PaidAmount { get; set; }
        public decimal BalanceAmount { get; set; }
    }

    public class SalesByItemsResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; } // null means all branches
        public List<SalesByItemDto> Items { get; set; } = new();
        public SalesByItemsTotalDto Total { get; set; } = new();
    }

    public class SalesByItemDto
    {
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; } // For Feature variants
        public decimal Quantity { get; set; }
        public decimal CostValue { get; set; }
        public decimal SaleValue { get; set; }
        public decimal Profit { get; set; }
        public decimal ProfitMargin { get; set; } // Profit margin percentage
    }

    public class SalesByItemsTotalDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalCostValue { get; set; }
        public decimal TotalSaleValue { get; set; }
        public decimal TotalProfit { get; set; }
        public decimal TotalProfitMargin { get; set; } // Overall profit margin percentage
    }

    // Daily Summary Report DTOs
    public class DailySummaryResponse
    {
        public DailySummaryItemDto Income { get; set; } = new();
        public DailySummaryItemDto Expense { get; set; } = new();
        public DailySummaryItemDto RoomRevenue { get; set; } = new();
    }

    public class DailySummaryItemDto
    {
        public decimal Amount { get; set; }
        public decimal Percentage { get; set; }
        public bool Uptrend { get; set; }
    }

    // ── Bill FIFO Settlement Report DTOs ──────────────────────────────────────

    public class BillFifoSettlementResponse
    {
        public string PartyName { get; set; } = string.Empty;
        public string? PartyNumber { get; set; }
        public int CreditDays { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public decimal TotalSettled { get; set; }
        public decimal TotalUnsettled { get; set; }
        public int DelayBillCount { get; set; }
        public decimal DelayBillAmount { get; set; }
        public List<BillFifoRowDto> Rows { get; set; } = new();
    }

    public class BillFifoRowDto
    {
        public string VchType { get; set; } = string.Empty;
        public DateTime VchDate { get; set; }
        public string Party { get; set; } = string.Empty;
        public string Area { get; set; } = string.Empty;
        public string BillNo { get; set; } = string.Empty;
        public int BillAgeing { get; set; }
        public int CreditDays { get; set; }
        public int DelayDays { get; set; }
        public decimal AmountD { get; set; }
        public decimal AmountC { get; set; }
        public decimal SettledAmount { get; set; }
        public decimal UnsettledAmount { get; set; }
        public decimal LedgerBalance { get; set; }
    }

    // Voucher History Report DTOs
    public class VoucherHistoryResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public string VoucherType { get; set; } = "All";
        public string PaymentMethod { get; set; } = "All";
        public int? LedgerId { get; set; }
        public string? LedgerName { get; set; }
        public decimal TotalPaymentAmount { get; set; }
        public decimal TotalReceiptAmount { get; set; }
        public List<VoucherHistoryRowDto> Rows { get; set; } = new();
    }

    public class VoucherHistoryRowDto
    {
        public int SlNo { get; set; }
        public string VoucherType { get; set; } = string.Empty;  // PaymentVoucher | ReceiptVoucher
        public int VoucherId { get; set; }
        public string VoucherNo { get; set; } = string.Empty;
        public DateTime VoucherDate { get; set; }
        public string PaymentMethod { get; set; } = string.Empty; // CASH | BANK | CHEQUE | UPI
        public string BranchName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal OutstandingBalance { get; set; }
        public string? Remarks { get; set; }
        [System.Text.Json.Serialization.JsonIgnore]
        public List<int> EntryLedgerIds { get; set; } = new();
        public List<VoucherEntryDto> Entries { get; set; } = new();
    }

    public class VoucherEntryDto
    {
        public string LedgerName { get; set; } = string.Empty;
        public string? Narration { get; set; }
        public decimal Amount { get; set; }
    }

    public class VoucherDetailResponse
    {
        public int VoucherId { get; set; }
        public string VoucherType { get; set; } = string.Empty;
        public string VoucherNo { get; set; } = string.Empty;
        public DateTime VoucherDate { get; set; }
        public string PaymentMethod { get; set; } = string.Empty;
        public string TransactionType { get; set; } = string.Empty;
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public int PaymentLedgerId { get; set; }
        public string PaymentLedgerName { get; set; } = string.Empty;
        public decimal TotalAmount { get; set; }
        public decimal OutstandingBalance { get; set; }
        public string? Remarks { get; set; }
        public DateTime CreatedDate { get; set; }
        public List<VoucherDetailEntryDto> Entries { get; set; } = new();
    }

    public class VoucherDetailEntryDto
    {
        public int EntryId { get; set; }
        public int LedgerId { get; set; }
        public string LedgerName { get; set; } = string.Empty;
        public string? Narration { get; set; }
        public decimal Amount { get; set; }
    }

    // Negative Stock Report DTOs
    public class NegativeStockResponse
    {
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public int TotalItems { get; set; }
        public List<NegativeStockRowDto> Rows { get; set; } = new();
    }

    public class NegativeStockRowDto
    {
        public int SlNo { get; set; }
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public string Unit { get; set; } = string.Empty;
        public string? Category { get; set; }
        public decimal Stock { get; set; }
        public decimal SaleRate { get; set; }
        public decimal PurchaseRate { get; set; }
    }

    // Sales Item Summary Report DTOs
    public class SalesItemSummaryResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public string SaleType { get; set; } = "all";
        public List<SalesItemSummaryDto> Items { get; set; } = new();
        public SalesItemSummaryTotalDto Total { get; set; } = new();
    }

    public class SalesItemSummaryDto
    {
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public string Category { get; set; } = string.Empty;
        public string Manufacturer { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal Quantity { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class SalesItemSummaryTotalDto
    {
        public decimal TotalQuantity { get; set; }
        public decimal TotalAmount { get; set; }
    }

    // Sales Return Detail Report DTOs
    public class SalesReturnDetailResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public string SaleType { get; set; } = "all";
        public List<SalesReturnDetailRowDto> Rows { get; set; } = new();
        public SalesReturnDetailTotalDto Total { get; set; } = new();
    }

    public class SalesReturnDetailRowDto
    {
        // Header-level
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public string MOP { get; set; } = string.Empty;
        public string Customer { get; set; } = string.Empty;
        public string TaxType { get; set; } = string.Empty;
        public string ContactNo { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public decimal GrossAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal BillAmount { get; set; }

        // Item-level
        public string ProductCode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public string Unit { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal Cost { get; set; }
        public decimal GstPercent { get; set; }
        public decimal Amount { get; set; }
        public decimal ItemDiscount { get; set; }
        public decimal Taxable { get; set; }
        public decimal Tax { get; set; }
        public decimal NetAmount { get; set; }
    }

    public class SalesReturnDetailTotalDto
    {
        public decimal GrossAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal BillAmount { get; set; }
        public decimal TotalQuantity { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal TotalTaxable { get; set; }
        public decimal TotalTax { get; set; }
    }

    // Purchase Return Detail Report DTOs
    public class PurchaseReturnDetailResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public List<PurchaseReturnDetailRowDto> Rows { get; set; } = new();
        public PurchaseReturnDetailTotalDto Total { get; set; } = new();
    }

    public class PurchaseReturnDetailRowDto
    {
        // Header-level
        public DateTime InvoiceDate { get; set; }
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public string PurchaseInvoiceNo { get; set; } = string.Empty;
        public string MOP { get; set; } = string.Empty;
        public string Vendor { get; set; } = string.Empty;
        public string TaxType { get; set; } = string.Empty;
        public string ContactNo { get; set; } = string.Empty;
        public string Address { get; set; } = string.Empty;
        public decimal GrossAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal BillAmount { get; set; }

        // Item-level
        public string ProductCode { get; set; } = string.Empty;
        public string ProductName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public string Barcode { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public string Unit { get; set; } = string.Empty;
        public decimal Price { get; set; }
        public decimal GstPercent { get; set; }
        public decimal Amount { get; set; }
        public decimal ItemDiscount { get; set; }
        public decimal Taxable { get; set; }
        public decimal Tax { get; set; }
        public decimal NetAmount { get; set; }
    }

    public class PurchaseReturnDetailTotalDto
    {
        public decimal GrossAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal BillAmount { get; set; }
        public decimal TotalQuantity { get; set; }
        public decimal TotalAmount { get; set; }
        public decimal TotalTaxable { get; set; }
        public decimal TotalTax { get; set; }
    }

    // Order Type Wise Day Book DTOs
    public class OrderTypeWiseDayBookResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public string OrderType { get; set; } = "All";
        public DayBookSummaryDto Summary { get; set; } = new();
        public List<OrderTypeWiseDayBookTransactionDto> Transactions { get; set; } = new();
    }

    public class OrderTypeWiseDayBookTransactionDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string InvoiceTime { get; set; } = string.Empty;
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNo { get; set; } = string.Empty;
        public string OrderType { get; set; } = string.Empty;
        public string MOP { get; set; } = string.Empty;
        public string Party { get; set; } = string.Empty;
        public string GSTIN { get; set; } = string.Empty;
        public string TaxType { get; set; } = string.Empty;
        public string ContactNo { get; set; } = string.Empty;
        public decimal GrossAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal Exempted { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal RoundOff { get; set; }
        public decimal CashDiscount { get; set; }
        public decimal CashAmount { get; set; }
        public decimal CardAmount { get; set; }
        public decimal UpiAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public decimal BillAmount { get; set; }
    }

    public class SalesmanSalesReportResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public string? SalesmanId { get; set; }
        public string SalesmanName { get; set; } = string.Empty;
        public decimal IncentivePercentage { get; set; }
        public decimal IncentiveAmount { get; set; }
        public DayBookSummaryDto Summary { get; set; } = new();
        public List<DayBookTransactionDto> Transactions { get; set; } = new();
    }

    public class SalesmanSummaryReportResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public List<SalesmanSummaryItemDto> Salesmen { get; set; } = new();
    }

    public class SalesmanSummaryItemDto
    {
        public string SalesmanId { get; set; } = string.Empty;
        public string SalesmanName { get; set; } = string.Empty;
        public decimal IncentivePercentage { get; set; }
        public int TotalSalesCount { get; set; }
        public decimal TotalSalesAmount { get; set; }
        public decimal TotalIncentiveAmount { get; set; }
    }

    public class StaffActivityReportResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public int TotalActivities { get; set; }
        public List<StaffActivityItemDto> Activities { get; set; } = new();
    }

    public class StaffActivityItemDto
    {
        public long Id { get; set; }
        public DateTime Date { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string EntityType { get; set; } = string.Empty;
        public string EntityId { get; set; } = string.Empty;
    }

    public class InvoiceBasedStaffActivityReportResponse
    {
        public string InvoiceNo { get; set; } = string.Empty;
        public int TotalActivities { get; set; }
        public List<InvoiceBasedStaffActivityItemDto> Activities { get; set; } = new();
    }

    public class InvoiceBasedStaffActivityItemDto
    {
        public long Id { get; set; }
        public DateTime Date { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string Name { get; set; } = string.Empty;
        public string Role { get; set; } = string.Empty;
        public string Action { get; set; } = string.Empty;
        public string Description { get; set; } = string.Empty;
        public string Changes { get; set; } = string.Empty;
        public decimal? InvoiceAmountBefore { get; set; }
        public decimal? InvoiceAmountAfter { get; set; }
    }

    public class InvoiceDiscountReportResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public decimal TotalInvoiceAmount { get; set; }
        public decimal TotalCashDiscount { get; set; }
        public decimal TotalInvoiceDiscount { get; set; }
        public decimal TotalFinalAmount { get; set; }
        public List<InvoiceDiscountItemDto> Invoices { get; set; } = new();
    }

    public class InvoiceDiscountItemDto
    {
        public DateTime InvoiceDate { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public decimal InvoiceAmount { get; set; }
        public decimal CashDiscount { get; set; }
        public decimal InvoiceDiscount { get; set; }
        public decimal FinalAmount { get; set; }
    }

    public class SalesCustomerItemWiseResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public decimal TotalQuantity { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalAmount { get; set; }
        public List<SalesCustomerItemWiseRowDto> Rows { get; set; } = new();
    }

    public class SalesCustomerItemWiseRowDto
    {
        public string CustomerName { get; set; } = string.Empty;
        public int? CustomerId { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public decimal Rate { get; set; }
        public decimal Quantity { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Amount { get; set; }
    }

    public class GstItemWiseSummaryResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public decimal TotalTaxableAmount { get; set; }
        public decimal TotalIgstAmount { get; set; }
        public decimal TotalCgstAmount { get; set; }
        public decimal TotalSgstAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public List<GstReportRowDto> Rows { get; set; } = new();
    }

    public class GstReportRowDto
    {
        public string InvoiceNo { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public int? BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string PartyAcName { get; set; } = string.Empty;
        public string PartyGstin { get; set; } = string.Empty;
        public string State { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string Unit { get; set; } = string.Empty;
        public string HsnSac { get; set; } = string.Empty;
        public decimal GstPercent { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Amount { get; set; }
        public decimal TaxableAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal Total { get; set; }
        public string InvoiceTypeName { get; set; } = string.Empty;
    }

    public class PurchaseVendorItemWiseResponse
    {
        public DateTime FromDate { get; set; }
        public DateTime ToDate { get; set; }
        public int? BranchId { get; set; }
        public decimal TotalQuantity { get; set; }
        public decimal TotalDiscount { get; set; }
        public decimal TotalAmount { get; set; }
        public List<PurchaseVendorItemWiseRowDto> Rows { get; set; } = new();
    }

    public class PurchaseVendorItemWiseRowDto
    {
        public string VendorName { get; set; } = string.Empty;
        public int VendorId { get; set; }
        public string InvoiceNo { get; set; } = string.Empty;
        public DateTime InvoiceDate { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public decimal Rate { get; set; }
        public decimal Quantity { get; set; }
        public decimal Discount { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Amount { get; set; }
    }
}
