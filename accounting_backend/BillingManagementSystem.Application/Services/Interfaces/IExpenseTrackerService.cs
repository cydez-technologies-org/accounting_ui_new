using BillingManagementSystem.Application.Dtos.ExpenseTracker;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IExpenseTrackerService
    {
        Task<ExpenseTrackerEntryDto> CreateAsync(SaveExpenseTrackerEntryDto dto);
        Task<ExpenseTrackerEntryDto?> GetByIdAsync(int id);
        Task<ExpenseTrackerReportDto> GetReportAsync(DateTime? fromDate, DateTime? toDate);
        Task<ExpenseTrackerEntryDto?> UpdateAsync(int id, SaveExpenseTrackerEntryDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
