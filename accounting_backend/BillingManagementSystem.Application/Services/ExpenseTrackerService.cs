using BillingManagementSystem.Application.Dtos.ExpenseTracker;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class ExpenseTrackerService(ApplicationDbContext db, ITenantService tenantService) : IExpenseTrackerService
    {
        private const string INCOME = "Income";
        private const string EXPENSE = "Expense";

        private const string CASH = "Cash";
        private const string BANK = "Bank";

        private const string ACTUAL = "Actual";
        private const string PLANNED = "Planned";

        private static string NormalizeType(string? type)
        {
            return type?.Trim().ToUpperInvariant() switch
            {
                "INCOME" => INCOME,
                "EXPENSE" => EXPENSE,
                _ => throw new ArgumentException("Type must be 'income' or 'expense'.", nameof(type))
            };
        }

        private static string NormalizePaymentMethod(string? paymentMethod)
        {
            if (string.IsNullOrWhiteSpace(paymentMethod))
                return CASH;

            return paymentMethod.Trim().ToUpperInvariant() switch
            {
                "CASH" => CASH,
                "BANK" => BANK,
                _ => throw new ArgumentException("PaymentMethod must be 'cash' or 'bank'.", nameof(paymentMethod))
            };
        }

        private static string NormalizeStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return ACTUAL;

            return status.Trim().ToUpperInvariant() switch
            {
                "ACTUAL" => ACTUAL,
                "PLANNED" => PLANNED,
                _ => throw new ArgumentException("Status must be 'actual' or 'planned'.", nameof(status))
            };
        }

        /// <summary>
        /// Entries of the current store; limited to the current branch when the user has one
        /// (administrators without a branch see the whole store).
        /// </summary>
        private IQueryable<ExpenseTrackerEntry> Scoped()
        {
            var storeId = tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return db.ExpenseTrackerEntries.Where(x => false);

            var query = db.ExpenseTrackerEntries.Where(x => x.StoreId == storeId.Value);

            var branchId = tenantService.GetCurrentBranchId();
            if (branchId.HasValue)
                query = query.Where(x => x.BranchId == branchId.Value);

            return query;
        }

        private static ExpenseTrackerEntryDto ToDto(ExpenseTrackerEntry e) => new()
        {
            Id = e.Id,
            Type = e.Type,
            Amount = e.Amount,
            Date = e.Date,
            Note = e.Note,
            PaymentMethod = e.PaymentMethod,
            Status = e.Status
        };

        /// <summary>Signed effect on the balance: +amount for income, -amount for expense.</summary>
        private static decimal SignedAmount(ExpenseTrackerEntry e) =>
            e.Type == INCOME ? e.Amount : -e.Amount;

        public async Task<ExpenseTrackerEntryDto> CreateAsync(SaveExpenseTrackerEntryDto dto)
        {
            if (dto.Amount <= 0)
                throw new ArgumentException("Amount must be greater than zero.", nameof(dto.Amount));

            var now = DateTimeHelper.Now(tenantService.GetCountryCode());
            var entity = new ExpenseTrackerEntry
            {
                Type = NormalizeType(dto.Type),
                Amount = dto.Amount,
                Date = dto.Date.Date,
                Note = dto.Note?.Trim(),
                PaymentMethod = NormalizePaymentMethod(dto.PaymentMethod),
                Status = NormalizeStatus(dto.Status),
                StoreId = tenantService.GetCurrentStoreId(),
                BranchId = tenantService.GetCurrentBranchId(),
                CreatedBy = tenantService.GetCurrentUserId(),
                CreatedAt = now,
                UpdatedAt = now
            };

            db.ExpenseTrackerEntries.Add(entity);
            await db.SaveChangesAsync();
            return ToDto(entity);
        }

        public async Task<ExpenseTrackerEntryDto?> GetByIdAsync(int id)
        {
            var entity = await Scoped().AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
            return entity == null ? null : ToDto(entity);
        }

        public async Task<ExpenseTrackerReportDto> GetReportAsync(DateTime? fromDate, DateTime? toDate)
        {
            // Default: the current month in the store's local time
            var today = DateTimeHelper.Now(tenantService.GetCountryCode()).Date;
            var from = (fromDate ?? new DateTime(today.Year, today.Month, 1)).Date;
            var to = (toDate ?? from.AddMonths(1).AddDays(-1)).Date;
            if (to < from)
                throw new ArgumentException("toDate must be on or after fromDate.");

            var scoped = Scoped().AsNoTracking();

            // Only Actual entries move money. Totals per type and payment method up to toDate.
            var actualTotals = await scoped
                .Where(x => x.Status == ACTUAL && x.Date <= to)
                .GroupBy(x => new { BeforeRange = x.Date < from, x.Type, x.PaymentMethod })
                .Select(g => new { g.Key.BeforeRange, g.Key.Type, g.Key.PaymentMethod, Total = g.Sum(x => x.Amount) })
                .ToListAsync();

            decimal Signed(string type, decimal total) => type == INCOME ? total : -total;

            var openingBalance = actualTotals.Where(t => t.BeforeRange).Sum(t => Signed(t.Type, t.Total));
            var cashBalance = actualTotals.Where(t => t.PaymentMethod == CASH).Sum(t => Signed(t.Type, t.Total));
            var bankBalance = actualTotals.Where(t => t.PaymentMethod == BANK).Sum(t => Signed(t.Type, t.Total));

            var entries = await scoped
                .Where(x => x.Date >= from && x.Date <= to)
                .OrderBy(x => x.Date)
                .ThenBy(x => x.Id)
                .ToListAsync();

            var report = new ExpenseTrackerReportDto
            {
                FromDate = from,
                ToDate = to,
                OpeningBalance = openingBalance,
                CashBalance = cashBalance,
                BankBalance = bankBalance
            };

            var balance = openingBalance;
            foreach (var e in entries)
            {
                var isActual = e.Status == ACTUAL;
                var income = isActual && e.Type == INCOME ? e.Amount : 0m;
                var expense = isActual && e.Type == EXPENSE ? e.Amount : 0m;

                if (isActual)
                {
                    balance += SignedAmount(e);
                    report.TotalIncome += income;
                    report.TotalExpense += expense;
                }
                else if (e.Type == INCOME)
                {
                    report.PlannedIncome += e.Amount;
                }
                else
                {
                    report.PlannedExpense += e.Amount;
                }

                report.Entries.Add(new ExpenseTrackerReportRowDto
                {
                    Id = e.Id,
                    Date = e.Date,
                    Type = e.Type,
                    Note = e.Note,
                    PaymentMethod = e.PaymentMethod,
                    Status = e.Status,
                    Amount = e.Amount,
                    Income = income,
                    Expense = expense,
                    Balance = balance
                });
            }

            report.ClosingBalance = balance;
            return report;
        }

        public async Task<ExpenseTrackerEntryDto?> UpdateAsync(int id, SaveExpenseTrackerEntryDto dto)
        {
            if (dto.Amount <= 0)
                throw new ArgumentException("Amount must be greater than zero.", nameof(dto.Amount));

            var entity = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null) return null;

            entity.Type = NormalizeType(dto.Type);
            entity.Amount = dto.Amount;
            entity.Date = dto.Date.Date;
            entity.Note = dto.Note?.Trim();
            // Omitted fields keep their current value
            if (!string.IsNullOrWhiteSpace(dto.PaymentMethod))
                entity.PaymentMethod = NormalizePaymentMethod(dto.PaymentMethod);
            if (!string.IsNullOrWhiteSpace(dto.Status))
                entity.Status = NormalizeStatus(dto.Status);
            entity.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await db.SaveChangesAsync();
            return ToDto(entity);
        }

        public async Task<ExpenseTrackerEntryDto?> UpdateStatusAsync(int id, string status)
        {
            var entity = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null) return null;

            entity.Status = NormalizeStatus(status);
            entity.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await db.SaveChangesAsync();
            return ToDto(entity);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var entity = await Scoped().FirstOrDefaultAsync(x => x.Id == id);
            if (entity == null) return false;

            db.ExpenseTrackerEntries.Remove(entity);
            await db.SaveChangesAsync();
            return true;
        }
    }
}
