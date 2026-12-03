using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IUserModuleRepository
    {
        Task<IEnumerable<UserModule>> GetByUserIdAndStoreIdAsync(string userId, int storeId);
        Task<IEnumerable<UserModule>> GetByStoreIdAsync(int storeId);
        Task<UserModule?> GetByIdAsync(int id);
        Task<UserModule?> GetByUserIdStoreIdAndModuleIdAsync(string userId, int storeId, int moduleId);
        Task<UserModule> AddAsync(UserModule userModule);
        Task DeleteAsync(int id);
    }
}
