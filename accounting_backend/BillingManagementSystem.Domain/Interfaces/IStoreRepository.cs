using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IStoreRepository
    {
        Task<IEnumerable<Store>> GetAllAsync();
        Task<Store?> GetByIdAsync(int id);
        Task<Store> AddAsync(Store store);
        Task<bool> UpdateAsync(Store store);
        Task<bool> DeleteAsync(int id);
    }
}
