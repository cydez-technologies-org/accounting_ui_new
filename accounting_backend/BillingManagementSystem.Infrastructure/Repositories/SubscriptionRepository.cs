using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class SubscriptionRepository : ISubscriptionRepository
    {
        private readonly ApplicationDbContext _context;

        public SubscriptionRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<Subscription> AddAsync(Subscription subscription)
        {
            _context.Subscriptions.Add(subscription);
            await _context.SaveChangesAsync();
            return subscription;
        }

        public async Task UpdateAsync(Subscription subscription)
        {
            _context.Subscriptions.Update(subscription);
            await _context.SaveChangesAsync();
        }

        public async Task<Subscription?> GetByIdAsync(int id)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .Include(s => s.User)
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        public async Task<Subscription?> GetActiveByUserIdAsync(string userId)
        {
            // Prioritize "active" over "trial" so a real subscription is returned when both exist
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .Where(s => s.UserId == userId && (s.Status == "active" || s.Status == "trial"))
                .OrderByDescending(s => s.Status == "active" ? 1 : 0)
                .ThenByDescending(s => s.Id)
                .FirstOrDefaultAsync();
        }

        public async Task<Subscription?> GetQueuedByUserIdAsync(string userId)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .FirstOrDefaultAsync(s => s.UserId == userId && s.Status == "queued");
        }

        public async Task<IEnumerable<Subscription>> GetAllByUserIdAsync(string userId)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .Where(s => s.UserId == userId)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();
        }

        public async Task<IEnumerable<Subscription>> GetExpiredActiveSubscriptionsAsync()
        {
            var now = DateTimeHelper.IndianNow;
            return await _context.Subscriptions
                .Where(s => (s.Status == "active" || s.Status == "trial") && s.EndDate <= now)
                .ToListAsync();
        }

        public async Task<IEnumerable<Subscription>> GetQueuedSubscriptionsReadyToActivateAsync()
        {
            var now = DateTimeHelper.IndianNow;
            return await _context.Subscriptions
                .Where(s => s.Status == "queued" && s.StartDate <= now)
                .ToListAsync();
        }

        // ── Store-based lookups ──

        public async Task<Subscription?> GetActiveByStoreIdAsync(int storeId)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .Include(s => s.User)
                .Where(s => s.StoreId == storeId && (s.Status == "active" || s.Status == "trial"))
                .OrderByDescending(s => s.Status == "active" ? 1 : 0)
                .ThenByDescending(s => s.Id)
                .FirstOrDefaultAsync();
        }

        public async Task<Subscription?> GetQueuedByStoreIdAsync(int storeId)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.Status == "queued");
        }

        public async Task<IEnumerable<Subscription>> GetAllByStoreIdAsync(int storeId)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .Include(s => s.User)
                .Where(s => s.StoreId == storeId)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();
        }

        // ── Branch-based lookups ──

        public async Task<Subscription?> GetActiveByBranchIdAsync(int branchId)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .Include(s => s.User)
                .Include(s => s.Branch)
                .Where(s => s.BranchId == branchId && (s.Status == "active" || s.Status == "trial"))
                .OrderByDescending(s => s.Status == "active" ? 1 : 0)
                .ThenByDescending(s => s.Id)
                .FirstOrDefaultAsync();
        }

        public async Task<Subscription?> GetQueuedByBranchIdAsync(int branchId)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .FirstOrDefaultAsync(s => s.BranchId == branchId && s.Status == "queued");
        }

        public async Task<IEnumerable<Subscription>> GetAllByBranchIdAsync(int branchId)
        {
            return await _context.Subscriptions
                .Include(s => s.Plan)
                .Include(s => s.User)
                .Include(s => s.Branch)
                .Where(s => s.BranchId == branchId)
                .OrderByDescending(s => s.CreatedAt)
                .ToListAsync();
        }
    }
}
