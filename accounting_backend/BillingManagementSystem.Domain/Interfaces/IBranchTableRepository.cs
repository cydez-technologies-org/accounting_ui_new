using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IBranchTableRepository
    {
        Task<IEnumerable<BranchTable>> GetByBranchIdAsync(int branchId);
        Task<BranchTable?> GetByIdAsync(int id);
        Task<BranchTable> AddAsync(BranchTable table);
        Task UpdateAsync(BranchTable table);
        Task DeleteAsync(BranchTable table);
    }
}
