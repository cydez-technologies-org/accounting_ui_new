using BillingManagementSystem.Application.Dtos.Ledger;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class LedgerService : ILedgerService
    {
        private const string EmployeeGroupName = "Employee";

        private readonly ILedgerRepository _repository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _db;

        public LedgerService(ILedgerRepository repository, ITenantService tenantService, ApplicationDbContext db)
        {
            _repository = repository;
            _tenantService = tenantService;
            _db = db;
        }

        public async Task<LedgerDto> CreateAsync(CreateLedgerDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

            // Check for duplicate ledger with same title in the same store and branch
            var existingLedger = await _db.Ledgers
                .Where(l => l.Title == dto.Title && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            if (existingLedger != null)
            {
                throw new InvalidOperationException($"A ledger with the title '{dto.Title}' already exists in this branch.");
            }

            var ledgerCode = await GenerateLedgerCodeAsync(storeId);

            var entity = new Ledger
            {
                LedgerCode = ledgerCode,
                StoreId = storeId,
                BranchId = branchId,
                Title = dto.Title,
                AccountGroupId = dto.AccountGroupId
            };

            await _repository.AddAsync(entity);

            return new LedgerDto
            {
                Id = entity.Id,
                LedgerCode = entity.LedgerCode,
                Title = entity.Title,
                AccountGroupId = entity.AccountGroupId
            };
        }

        private async Task<string> GenerateLedgerCodeAsync(int? storeId)
        {
            var allCodes = await _db.Ledgers
                .Where(l => l.StoreId == storeId && l.LedgerCode != null && l.LedgerCode.StartsWith("LEDG"))
                .Select(l => l.LedgerCode)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var code in allCodes)
            {
                if (code != null && code.Length > 4 && int.TryParse(code.Substring(4), out int num) && num > maxNumber)
                    maxNumber = num;
            }

            return $"LEDG{maxNumber + 1:D4}";
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            await _repository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<LedgerDto>> GetAllAsync(int? branchId = null, string? search = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var query = _db.Ledgers
                .Include(l => l.AccountGroup)
                .Include(l => l.Store)
                .Include(l => l.Branch)
                .AsQueryable();

            if (storeId.HasValue)
                query = query.Where(l => l.StoreId == storeId.Value || l.StoreId == null);

            if (branchId.HasValue && branchId.Value > 0)
                query = query.Where(l => l.BranchId == branchId.Value || l.BranchId == null);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(l => l.Title.Contains(term)
                    || (l.LedgerCode != null && l.LedgerCode.Contains(term)));
            }

            var list = await query
                .OrderBy(l => l.Title)
                .ToListAsync();

            return list.Select(l => new LedgerDto
            {
                Id = l.Id,
                LedgerCode = l.LedgerCode,
                Title = l.Title,
                AccountGroupId = l.AccountGroupId,
                AccountGroupName = l.AccountGroup?.GroupName,
                StoreId = l.StoreId,
                StoreName = l.Store?.StoreName,
                BranchId = l.BranchId,
                BranchName = l.Branch?.BranchName
            });
        }

        public async Task<IEnumerable<LedgerDto>> GetByBranchIdAsync(int branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var list = await _db.Ledgers
                .Include(l => l.AccountGroup)
                .Include(l => l.Store)
                .Include(l => l.Branch)
                .Where(l => (l.StoreId == storeId || l.StoreId == null) && (l.BranchId == branchId || l.BranchId == null))
                .ToListAsync();

            return list.Select(l => new LedgerDto
            {
                Id = l.Id,
                LedgerCode = l.LedgerCode,
                Title = l.Title,
                AccountGroupId = l.AccountGroupId,
                AccountGroupName = l.AccountGroup?.GroupName,
                StoreId = l.StoreId,
                StoreName = l.Store?.StoreName,
                BranchId = l.BranchId,
                BranchName = l.Branch?.BranchName
            });
        }

        public async Task<IEnumerable<LedgerDto>> FilterAsync(int branchId, string? type)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var query = _db.Ledgers
                .Include(l => l.AccountGroup)
                .Include(l => l.Store)
                .Include(l => l.Branch)
                .Where(l => l.StoreId == storeId || l.StoreId == null);

            // Apply type filter
            if (!string.IsNullOrEmpty(type) && !type.Equals("All", StringComparison.OrdinalIgnoreCase))
            {
                if (type.Equals("Customer", StringComparison.OrdinalIgnoreCase))
                {
                    // Customers are branch-level, must match exact branchId
                    query = query.Where(l => l.BranchId == branchId && l.AccountGroup != null && l.AccountGroup.GroupName == "Customer");
                }
                else if (type.Equals("Vendor", StringComparison.OrdinalIgnoreCase))
                {
                    // Vendors are store-level, list ALL vendors regardless of branch
                    query = query.Where(l => l.AccountGroup != null && 
                        (l.AccountGroup.GroupName == "Supplier" || l.AccountGroup.GroupName == "Vendor" || l.AccountGroup.GroupName == "Sundry Creditors"));
                }
                else
                {
                    // Custom type: match by accountGroupName with branch filter
                    query = query.Where(l => (l.BranchId == branchId || l.BranchId == null) && l.AccountGroup != null && l.AccountGroup.GroupName == type);
                }
            }
            else
            {
                // All: branch-level ledgers for this branch + ALL vendors (no branch check)
                query = query.Where(l => l.BranchId == branchId || l.BranchId == null);
            }

            var list = await query.ToListAsync();

            // Calculate balances from JournalEntryDetails
            var ledgerIds = list.Select(l => l.Id).ToList();
            var balances = await _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => ledgerIds.Contains(jed.LedgerId) && jed.JournalEntry!.StoreId == storeId)
                .GroupBy(jed => jed.LedgerId)
                .Select(g => new { LedgerId = g.Key, Balance = g.Sum(jed => jed.DebitAmount - jed.CreditAmount) })
                .ToDictionaryAsync(x => x.LedgerId, x => x.Balance);

            return list.Select(l =>
            {
                var balance = balances.GetValueOrDefault(l.Id, 0m);
                return new LedgerDto
                {
                    Id = l.Id,
                    LedgerCode = l.LedgerCode,
                    Title = l.Title,
                    AccountGroupId = l.AccountGroupId,
                    AccountGroupName = l.AccountGroup?.GroupName,
                    StoreId = l.StoreId,
                    StoreName = l.Store?.StoreName,
                    BranchId = l.BranchId,
                    BranchName = l.Branch?.BranchName,
                    BalanceAmount = balance > 0 ? balance : 0,
                    ExcessAmount = balance < 0 ? Math.Abs(balance) : 0
                };
            });
        }

        public async Task<LedgerDto?> GetByIdAsync(int id)
        {
            var l = await _repository.GetByIdAsync(id);
            if (l == null) return null;

            return new LedgerDto
            {
                Id = l.Id,
                LedgerCode = l.LedgerCode,
                Title = l.Title,
                AccountGroupId = l.AccountGroupId,
                AccountGroupName = l.AccountGroup?.GroupName,
                StoreId = l.StoreId,
                StoreName = l.Store?.StoreName,
                BranchId = l.BranchId,
                BranchName = l.Branch?.BranchName
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateLedgerDto dto)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            existing.Title = dto.Title;
            existing.AccountGroupId = dto.AccountGroupId;

            await _repository.UpdateAsync(existing);
            return true;
        }

        public async Task<LedgerTransactionResponse> GetTransactionsAsync(int id, DateTime? fromDate, DateTime? toDate, string? saleType = null, string? userId = null)
        {
            var ledger = await _db.Ledgers
                .Include(l => l.AccountGroup)
                .FirstOrDefaultAsync(l => l.Id == id);

            if (ledger == null)
            {
                throw new ArgumentException($"Ledger with ID {id} not found.");
            }

            // Employee ledger: when a userId is supplied, return attendance-derived salary rows.
            bool isEmployeeLedger = ledger.Title == EmployeeGroupName
                || ledger.AccountGroup?.GroupName == EmployeeGroupName;
            if (isEmployeeLedger && !string.IsNullOrEmpty(userId))
            {
                return await GetEmployeeSalaryTransactionsAsync(ledger, userId, fromDate, toDate);
            }

            // If saleType filter is provided, get the matching SalesHeader IDs
            List<int>? filteredSaleIds = null;
            bool filterOnlySales = false;
            if (!string.IsNullOrEmpty(saleType))
            {
                var normalizedSaleType = saleType.ToLower();
                filterOnlySales = true;
                if (normalizedSaleType == "all")
                {
                    // "all" = both sale and localsale
                    filteredSaleIds = await _db.SalesHeaders
                        .Select(s => s.Id)
                        .ToListAsync();
                }
                else
                {
                    filteredSaleIds = await _db.SalesHeaders
                        .Where(s => s.SaleType == normalizedSaleType)
                        .Select(s => s.Id)
                        .ToListAsync();
                }
            }

            var transactions = new List<LedgerTransactionDto>();
            decimal openingBalance = 0;
            decimal runningBalance = 0;
            int rowNumber = 1;

            // Determine balance calculation based on account group category
            // Asset & Expense: Debit - Credit (normal debit balance)
            // Liability & Income: Credit - Debit (normal credit balance)
            var category = ledger.AccountGroup?.Category;
            bool isCreditBalance = category == Domain.Enums.AccountGroupCategory.Liability 
                                || category == Domain.Enums.AccountGroupCategory.Income;

            // Calculate opening balance (all transactions before fromDate)
            if (fromDate.HasValue)
            {
                var openingQuery = _db.JournalEntryDetails
                    .Include(jed => jed.JournalEntry)
                    .Where(jed => jed.LedgerId == id && jed.JournalEntry.VoucherDate < fromDate.Value);

                // Apply saleType filter to opening balance
                if (filterOnlySales && filteredSaleIds != null)
                {
                    openingQuery = openingQuery.Where(jed =>
                        jed.JournalEntry.ReferenceType == "Sales" && jed.JournalEntry.ReferenceId.HasValue
                        && filteredSaleIds.Contains(jed.JournalEntry.ReferenceId.Value));
                }

                var openingEntries = await openingQuery.ToListAsync();

                foreach (var entry in openingEntries)
                {
                    if (isCreditBalance)
                        openingBalance += entry.CreditAmount - entry.DebitAmount;
                    else
                        openingBalance += entry.DebitAmount - entry.CreditAmount;
                }

                runningBalance = openingBalance;
            }

            // Get all journal entry details for this ledger within date range
            // Adjust toDate to end of day if time is 00:00:00 (date-only)
            DateTime? adjustedToDate = toDate;
            if (toDate.HasValue && toDate.Value.TimeOfDay == TimeSpan.Zero)
            {
                adjustedToDate = toDate.Value.Date.AddDays(1).AddTicks(-1); // 23:59:59.9999999
            }

            var journalQuery = _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => jed.LedgerId == id)
                .Where(jed => !fromDate.HasValue || jed.JournalEntry.VoucherDate >= fromDate.Value)
                .Where(jed => !adjustedToDate.HasValue || jed.JournalEntry.VoucherDate <= adjustedToDate.Value);

            // Apply saleType filter
            if (filterOnlySales && filteredSaleIds != null)
            {
                journalQuery = journalQuery.Where(jed =>
                    jed.JournalEntry.ReferenceType == "Sales" && jed.JournalEntry.ReferenceId.HasValue
                    && filteredSaleIds.Contains(jed.JournalEntry.ReferenceId.Value));
            }

            var journalDetails = await journalQuery
                .OrderBy(jed => jed.JournalEntry.VoucherDate)
                .ThenBy(jed => jed.JournalEntry.Id)
                .Select(jed => new
                {
                    Date = jed.JournalEntry.VoucherDate,
                    Particular = jed.Narration ?? jed.JournalEntry.Description ?? "",
                    Type = jed.JournalEntry.ReferenceType == "Sales" && jed.JournalEntry.ReferenceId.HasValue
                        ? _db.SalesHeaders.Where(s => s.Id == jed.JournalEntry.ReferenceId.Value).Select(s => s.SaleType).FirstOrDefault() == "localsale" ? "Local Sale" : "Sale"
                        : jed.JournalEntry.ReferenceType ?? "Journal Entry",
                    Number = jed.JournalEntry.ReferenceType == "Sales" && jed.JournalEntry.ReferenceId.HasValue
                        ? _db.SalesHeaders.Where(s => s.Id == jed.JournalEntry.ReferenceId.Value).Select(s => s.BillNo).FirstOrDefault() ?? jed.JournalEntry.VoucherNo
                        : jed.JournalEntry.VoucherNo,
                    Debit = jed.DebitAmount,
                    Credit = jed.CreditAmount
                })
                .ToListAsync();

            foreach (var txn in journalDetails)
            {
                if (isCreditBalance)
                    runningBalance += txn.Credit - txn.Debit;
                else
                    runningBalance += txn.Debit - txn.Credit;

                transactions.Add(new LedgerTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = txn.Date,
                    Particular = txn.Particular,
                    InvoiceType = txn.Type,
                    InvoiceNumber = txn.Number,
                    DebitAmount = txn.Debit,
                    CreditAmount = txn.Credit,
                    BalanceAmount = runningBalance
                });
            }

            return new LedgerTransactionResponse
            {
                LedgerId = ledger.Id,
                LedgerTitle = ledger.Title,
                AccountGroupName = ledger.AccountGroup?.GroupName ?? "",
                OpeningBalance = openingBalance,
                ClosingBalance = runningBalance,
                Transactions = transactions
            };
        }

        // Builds ledger rows from a user's attendance records, one row per attendance day.
        // Salary is an expense (debit balance): earned amount is posted as a debit.
        private async Task<LedgerTransactionResponse> GetEmployeeSalaryTransactionsAsync(
            Ledger ledger, string userId, DateTime? fromDate, DateTime? toDate)
        {
            var storeId = ledger.StoreId;

            var salaryInfo = await _db.UserSalaryInfos
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.UserId == userId);

            decimal perDayRate = 0m;
            if (salaryInfo?.Salary != null && salaryInfo.DaysCount is int days && days > 0)
                perDayRate = salaryInfo.Salary.Value / days;

            var from = fromDate?.Date;
            var to = toDate?.Date;

            decimal openingBalance = 0m;
            if (from.HasValue)
            {
                var priorRecords = await _db.UserAttendances
                    .Where(a => a.StoreId == storeId && a.UserId == userId && a.Date < from.Value)
                    .ToListAsync();
                foreach (var r in priorRecords)
                    openingBalance += EarnedForDay(r, perDayRate);
            }

            var records = await _db.UserAttendances
                .Where(a => a.StoreId == storeId && a.UserId == userId
                    && (!from.HasValue || a.Date >= from.Value)
                    && (!to.HasValue || a.Date <= to.Value))
                .OrderBy(a => a.Date)
                .ToListAsync();

            var transactions = new List<LedgerTransactionDto>();
            decimal runningBalance = openingBalance;
            int rowNumber = 1;
            foreach (var r in records)
            {
                var earned = EarnedForDay(r, perDayRate);
                runningBalance += earned;
                transactions.Add(new LedgerTransactionDto
                {
                    No = rowNumber++,
                    InvoiceDate = r.Date,
                    Particular = AttendanceLabel(r),
                    InvoiceType = "Salary",
                    InvoiceNumber = string.Empty,
                    DebitAmount = earned,
                    CreditAmount = 0m,
                    BalanceAmount = runningBalance
                });
            }

            return new LedgerTransactionResponse
            {
                LedgerId = ledger.Id,
                LedgerTitle = ledger.Title,
                AccountGroupName = ledger.AccountGroup?.GroupName ?? EmployeeGroupName,
                OpeningBalance = openingBalance,
                ClosingBalance = runningBalance,
                Transactions = transactions
            };
        }

        private static decimal EarnedForDay(UserAttendance a, decimal perDayRate)
        {
            if (a.FullDay) return Math.Round(perDayRate, 2);
            if (a.HalfDay) return Math.Round(perDayRate * 0.5m, 2);
            return 0m;
        }

        private static string AttendanceLabel(UserAttendance a)
        {
            if (a.FullDay) return "Full Day";
            if (a.HalfDay) return "Half Day";
            if (a.Leave) return "Leave";
            return "Absent";
        }

        public async Task EnsureEmployeeLedgerAsync(int storeId, int branchId)
        {
            var accountGroup = await _db.AccountGroups
                .FirstOrDefaultAsync(ag => ag.GroupName == EmployeeGroupName
                    && (ag.StoreId == null || ag.StoreId == storeId));

            if (accountGroup == null)
            {
                accountGroup = new AccountGroup
                {
                    StoreId = storeId,
                    GroupCode = "GRPEMP",
                    GroupName = EmployeeGroupName,
                    BaseGroupId = 8,
                    Category = Domain.Enums.AccountGroupCategory.Expense
                };
                _db.AccountGroups.Add(accountGroup);
                await _db.SaveChangesAsync();
            }

            var ledgerExists = await _db.Ledgers
                .AnyAsync(l => l.Title == EmployeeGroupName && l.StoreId == storeId && l.BranchId == branchId);

            if (!ledgerExists)
            {
                _db.Ledgers.Add(new Ledger
                {
                    LedgerCode = $"EMPLOYEE{branchId:D3}",
                    StoreId = storeId,
                    BranchId = branchId,
                    Title = EmployeeGroupName,
                    AccountGroupId = accountGroup.Id
                });
                await _db.SaveChangesAsync();
            }
        }

        public async Task EnsureAllEmployeeLedgersAsync()
        {
            var branches = await _db.Branches
                .Where(b => b.StoreId != null)
                .Select(b => new { b.Id, b.StoreId })
                .ToListAsync();

            foreach (var br in branches)
            {
                await EnsureEmployeeLedgerAsync(br.StoreId!.Value, br.Id);
            }
        }
    }
}
