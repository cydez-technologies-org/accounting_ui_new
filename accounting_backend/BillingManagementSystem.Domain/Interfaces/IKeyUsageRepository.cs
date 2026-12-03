using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IKeyUsageRepository
    {
        Task<IEnumerable<KeyUsage>> GetAllAsync();
        Task<KeyUsage?> GetByIdAsync(int id);
        Task<IEnumerable<KeyUsage>> GetByDealerIdAsync(int dealerId);
        Task<int> GetTotalKeysUsedByDealerIdAsync(int dealerId);
        Task AddAsync(KeyUsage usage);
        Task DeleteAsync(int id);
    }
}
