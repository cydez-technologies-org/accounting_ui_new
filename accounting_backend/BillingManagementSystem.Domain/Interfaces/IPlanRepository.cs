using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IPlanRepository
    {
        Task<IEnumerable<Plan>> GetAllAsync();
        Task<IEnumerable<Plan>> GetByDistributorIdAsync(int distributorId);
        Task<Plan?> GetByIdAsync(int id);
        Task<Plan?> GetByIdAndDistributorIdAsync(int id, int distributorId);
        Task<Plan> AddAsync(Plan plan);
        Task UpdateAsync(Plan plan);
        Task DeleteAsync(int id);
        Task<IEnumerable<Plan>> SearchAsync(string searchQuery);
        Task<IEnumerable<Plan>> SearchByDistributorIdAsync(string searchQuery, int distributorId);
        Task<IEnumerable<Plan>> GetByProductTypeAsync(string productType);
        Task<IEnumerable<Plan>> GetByProductTypeAndDistributorIdAsync(string productType, int distributorId);
    }
}
