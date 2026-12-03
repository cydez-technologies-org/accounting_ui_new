using BillingManagementSystem.Application.Dtos.StatementOfAccount;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class StatementOfAccountService : IStatementOfAccountService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public StatementOfAccountService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<StatementOfAccountResponse> GetStatementAsync(int? customerId, int? vendorId, DateTime? fromDate, DateTime? toDate, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                throw new ArgumentException("Store not found.");

            var tenantBranchId = _tenantService.GetCurrentBranchId();
            var effectiveBranchId = (branchId.HasValue && branchId.Value > 0) ? branchId : tenantBranchId;

            int ledgerId;
            decimal entityOpeningBalance;
            string entityCode;
            string entityName;
            int entityId;
            bool isVendor = vendorId.HasValue && vendorId.Value > 0;
            Domain.Enums.AccountGroupCategory? category;

            if (isVendor)
            {
                var vendor = await _db.Vendors
                    .Where(v => v.StoreId == storeId.Value)
                    .Include(v => v.Ledger)
                        .ThenInclude(l => l!.AccountGroup)
                    .FirstOrDefaultAsync(v => v.Id == vendorId.Value);

                if (vendor == null)
                    throw new ArgumentException($"Vendor with ID {vendorId} not found.");
                if (!vendor.LedgerId.HasValue)
                    throw new ArgumentException($"Vendor with ID {vendorId} does not have a ledger configured.");

                ledgerId = vendor.LedgerId.Value;
                entityOpeningBalance = vendor.OpeningBalance;
                entityCode = vendor.VendorCode ?? "";
                entityName = vendor.VendorName;
                entityId = vendor.Id;
                category = vendor.Ledger?.AccountGroup?.Category;
            }
            else
            {
                var customerQuery = _db.Customers.Where(c => c.StoreId == storeId.Value);
                if (effectiveBranchId.HasValue)
                    customerQuery = customerQuery.Where(c => c.BranchId == effectiveBranchId.Value);

                var customer = await customerQuery
                    .Include(c => c.Ledger)
                        .ThenInclude(l => l!.AccountGroup)
                    .FirstOrDefaultAsync(c => c.Id == customerId!.Value);

                if (customer == null)
                    throw new ArgumentException($"Customer with ID {customerId} not found.");
                if (!customer.LedgerId.HasValue)
                    throw new ArgumentException($"Customer with ID {customerId} does not have a ledger configured.");

                ledgerId = customer.LedgerId.Value;
                entityOpeningBalance = customer.OpeningBalance;
                entityCode = customer.CustomersId ?? "";
                entityName = customer.Name;
                entityId = customer.Id;
                category = customer.Ledger?.AccountGroup?.Category;
            }

            bool isCreditBalance = category == Domain.Enums.AccountGroupCategory.Liability
                                || category == Domain.Enums.AccountGroupCategory.Income;

            DateTime? adjustedToDate = toDate;
            if (toDate.HasValue && toDate.Value.TimeOfDay == TimeSpan.Zero)
            {
                adjustedToDate = toDate.Value.Date.AddDays(1).AddTicks(-1);
            }

            var baseQuery = _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => jed.LedgerId == ledgerId && jed.JournalEntry.ReferenceType != "OpeningBalance");

            decimal openingBalance = entityOpeningBalance;

            if (fromDate.HasValue)
            {
                var priorEntries = await baseQuery
                    .Where(jed => jed.JournalEntry.VoucherDate < fromDate.Value)
                    .Select(jed => new { jed.DebitAmount, jed.CreditAmount })
                    .ToListAsync();

                foreach (var entry in priorEntries)
                {
                    openingBalance += isCreditBalance
                        ? entry.CreditAmount - entry.DebitAmount
                        : entry.DebitAmount - entry.CreditAmount;
                }
            }

            DateTime? openingBalanceEntryDate = await _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => jed.LedgerId == ledgerId && jed.JournalEntry.ReferenceType == "OpeningBalance")
                .Select(jed => (DateTime?)jed.JournalEntry.VoucherDate)
                .FirstOrDefaultAsync();

            var rangeQuery = baseQuery
                .Where(jed => !fromDate.HasValue || jed.JournalEntry.VoucherDate >= fromDate.Value)
                .Where(jed => !adjustedToDate.HasValue || jed.JournalEntry.VoucherDate <= adjustedToDate.Value);

            var journalDetails = await rangeQuery
                .OrderBy(jed => jed.JournalEntry.VoucherDate)
                .ThenBy(jed => jed.JournalEntry.Id)
                .Select(jed => new
                {
                    Date = jed.JournalEntry.VoucherDate,
                    ReferenceType = jed.JournalEntry.ReferenceType,
                    ReferenceId = jed.JournalEntry.ReferenceId,
                    Description = jed.JournalEntry.Description,
                    VoucherNo = jed.JournalEntry.VoucherNo,
                    Narration = jed.Narration,
                    Debit = jed.DebitAmount,
                    Credit = jed.CreditAmount
                })
                .ToListAsync();

            var transactions = new List<StatementOfAccountTransactionDto>();
            decimal runningBalance = openingBalance;
            decimal totalDebit = 0;
            decimal totalCredit = 0;
            int rowNumber = 1;

            var openingBalanceDate = fromDate
                ?? openingBalanceEntryDate
                ?? (journalDetails.Count > 0 ? journalDetails[0].Date : DateTime.UtcNow.Date);

            decimal openingDebit = 0, openingCredit = 0;
            if (isCreditBalance)
            {
                if (openingBalance >= 0) openingCredit = openingBalance; else openingDebit = -openingBalance;
            }
            else
            {
                if (openingBalance >= 0) openingDebit = openingBalance; else openingCredit = -openingBalance;
            }

            transactions.Add(new StatementOfAccountTransactionDto
            {
                No = rowNumber++,
                TransactionDate = openingBalanceDate,
                Particulars = "By Opening Balance",
                VoucherType = "Opening",
                VoucherNo = entityCode,
                Narration = "Opening Balance",
                DebitAmount = openingDebit,
                CreditAmount = openingCredit,
                BalanceAmount = runningBalance
            });

            // Pre-fetch sale/purchase details for reference lookups
            var salesRefIds = journalDetails.Where(t => t.ReferenceType == "Sales" && t.ReferenceId.HasValue).Select(t => t.ReferenceId!.Value).Distinct().ToList();
            var purchaseRefIds = journalDetails.Where(t => t.ReferenceType == "Purchase" && t.ReferenceId.HasValue).Select(t => t.ReferenceId!.Value).Distinct().ToList();

            var salesLookup = new Dictionary<int, (string SaleType, string? BillNo)>();
            if (salesRefIds.Count > 0)
            {
                salesLookup = await _db.SalesHeaders
                    .Where(s => salesRefIds.Contains(s.Id))
                    .ToDictionaryAsync(s => s.Id, s => (s.SaleType, (string?)s.BillNo));
            }
            var purchaseLookup = new Dictionary<int, (string PurchaseType, string InvoiceNumber)>();
            if (purchaseRefIds.Count > 0)
            {
                purchaseLookup = await _db.PurchaseHeaders
                    .Where(p => purchaseRefIds.Contains(p.PurchaseId))
                    .ToDictionaryAsync(p => p.PurchaseId, p => (p.PurchaseType, p.InvoiceNumber));
            }

            foreach (var txn in journalDetails)
            {
                runningBalance += isCreditBalance
                    ? txn.Credit - txn.Debit
                    : txn.Debit - txn.Credit;

                totalDebit += txn.Debit;
                totalCredit += txn.Credit;

                string particulars, voucherType, voucherNo;
                switch (txn.ReferenceType)
                {
                    case "Sales" when txn.ReferenceId.HasValue && salesLookup.TryGetValue(txn.ReferenceId.Value, out var sale):
                        particulars = "Sales Invoice";
                        voucherType = sale.SaleType == "localsale" ? "Local Sale" : "Sale";
                        voucherNo = sale.BillNo ?? txn.VoucherNo;
                        break;
                    case "Sales":
                        particulars = "Sales Invoice";
                        voucherType = "Sale";
                        voucherNo = txn.VoucherNo;
                        break;
                    case "Purchase" when txn.ReferenceId.HasValue && purchaseLookup.TryGetValue(txn.ReferenceId.Value, out var purchase):
                        particulars = "Purchase Invoice";
                        voucherType = purchase.PurchaseType == "localpurchase" ? "Local Purchase" : "Purchase";
                        voucherNo = purchase.InvoiceNumber ?? txn.VoucherNo;
                        break;
                    case "Purchase":
                        particulars = "Purchase Invoice";
                        voucherType = "Purchase";
                        voucherNo = txn.VoucherNo;
                        break;
                    case "PurchaseReturn":
                        particulars = "Purchase Return";
                        voucherType = "Purchase Return";
                        voucherNo = txn.VoucherNo;
                        break;
                    case "Receipt":
                        particulars = "Receipt Voucher";
                        voucherType = "Receipt";
                        voucherNo = txn.VoucherNo;
                        break;
                    case "Payment":
                        particulars = "Payment Voucher";
                        voucherType = "Payment";
                        voucherNo = txn.VoucherNo;
                        break;
                    default:
                        particulars = txn.Description ?? "Journal Entry";
                        voucherType = txn.ReferenceType ?? "Journal";
                        voucherNo = txn.VoucherNo;
                        break;
                }

                transactions.Add(new StatementOfAccountTransactionDto
                {
                    No = rowNumber++,
                    TransactionDate = txn.Date,
                    Particulars = particulars,
                    VoucherType = voucherType,
                    VoucherNo = voucherNo,
                    Narration = txn.Narration,
                    DebitAmount = txn.Debit,
                    CreditAmount = txn.Credit,
                    BalanceAmount = runningBalance
                });
            }

            var response = new StatementOfAccountResponse
            {
                FromDate = fromDate,
                ToDate = toDate,
                OpeningBalance = openingBalance,
                TotalDebit = totalDebit,
                TotalCredit = totalCredit,
                ClosingBalance = runningBalance,
                Transactions = transactions
            };

            if (isVendor)
            {
                response.VendorId = entityId;
                response.VendorName = entityName;
            }
            else
            {
                response.CustomerId = entityId;
                response.CustomerName = entityName;
            }

            return response;
        }
    }
}
