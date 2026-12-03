using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface ISubscriptionRepository
    {
        Task<Subscription> AddAsync(Subscription subscription);
        Task UpdateAsync(Subscription subscription);
        Task<Subscription?> GetByIdAsync(int id);
        Task<Subscription?> GetActiveByUserIdAsync(string userId);
        Task<Subscription?> GetQueuedByUserIdAsync(string userId);
        Task<IEnumerable<Subscription>> GetAllByUserIdAsync(string userId);
        Task<IEnumerable<Subscription>> GetExpiredActiveSubscriptionsAsync();
        Task<IEnumerable<Subscription>> GetQueuedSubscriptionsReadyToActivateAsync();

        // Store-based subscription lookups
        Task<Subscription?> GetActiveByStoreIdAsync(int storeId);
        Task<Subscription?> GetQueuedByStoreIdAsync(int storeId);
        Task<IEnumerable<Subscription>> GetAllByStoreIdAsync(int storeId);

        // Branch-based subscription lookups
        Task<Subscription?> GetActiveByBranchIdAsync(int branchId);
        Task<Subscription?> GetQueuedByBranchIdAsync(int branchId);
        Task<IEnumerable<Subscription>> GetAllByBranchIdAsync(int branchId);
    }
}
