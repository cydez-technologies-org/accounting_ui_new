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

        private static string NormalizeType(string? type)
        {
            return type?.Trim().ToUpperInvariant() switch
            {
                "INCOME" => INCOME,
                "EXPENSE" => EXPENSE,
                _ => throw new ArgumentException("Type must be 'income' or 'expense'.", nameof(type))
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
            Note = e.Note
        };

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

            // Balance carried in from everything before fromDate
            var openingIncome = await scoped
                .Where(x => x.Date < from && x.Type == INCOME)
                .SumAsync(x => (decimal?)x.Amount) ?? 0m;
            var openingExpense = await scoped
                .Where(x => x.Date < from && x.Type == EXPENSE)
                .SumAsync(x => (decimal?)x.Amount) ?? 0m;
            var openingBalance = openingIncome - openingExpense;

            var entries = await scoped
                .Where(x => x.Date >= from && x.Date <= to)
                .OrderBy(x => x.Date)
                .ThenBy(x => x.Id)
                .ToListAsync();

            var report = new ExpenseTrackerReportDto
            {
                FromDate = from,
                ToDate = to,
                OpeningBalance = openingBalance
            };

            var balance = openingBalance;
            foreach (var e in entries)
            {
                var income = e.Type == INCOME ? e.Amount : 0m;
                var expense = e.Type == EXPENSE ? e.Amount : 0m;
                balance += income - expense;

                report.TotalIncome += income;
                report.TotalExpense += expense;
                report.Entries.Add(new ExpenseTrackerReportRowDto
                {
                    Id = e.Id,
                    Date = e.Date,
                    Type = e.Type,
                    Note = e.Note,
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
