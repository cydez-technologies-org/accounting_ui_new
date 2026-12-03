using BillingManagementSystem.Application.Dtos.StatementOfAccount;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IStatementOfAccountService
    {
        Task<StatementOfAccountResponse> GetStatementAsync(int? customerId, int? vendorId, DateTime? fromDate, DateTime? toDate, int? branchId = null);
    }
}
