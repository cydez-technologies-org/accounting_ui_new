using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IBranchRepository
    {
        Task<IEnumerable<Branch>> GetAllAsync();
        Task<Branch?> GetByIdAsync(int id);
        Task<IEnumerable<Branch>> GetByAdminIdAsync(string adminId);
        Task AddAsync(Branch entity);
        Task UpdateAsync(Branch entity);
        Task DeleteAsync(int id);
    }
}
