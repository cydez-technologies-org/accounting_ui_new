using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IKeyTransactionRepository
    {
        Task<IEnumerable<KeyTransaction>> GetAllAsync();
        Task<KeyTransaction?> GetByIdAsync(int id);
        Task<IEnumerable<KeyTransaction>> GetByDealerIdAsync(int dealerId);
        Task<IEnumerable<KeyTransaction>> GetByDistributorIdAsync(int distributorId);
        Task<int> GetTotalKeysByDealerIdAsync(int dealerId);
        Task AddAsync(KeyTransaction transaction);
        Task UpdateAsync(KeyTransaction transaction);
        Task DeleteAsync(int id);
    }
}
