using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class StoreRepository : IStoreRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public StoreRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<Store>> GetAllAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId.HasValue)
            {
                // Users can only see their own store
                return await _context.Stores
                    .Where(s => s.Id == storeId.Value)
                    .ToListAsync();
            }
            // If no storeId (shouldn't happen for authenticated users), return empty
            return Enumerable.Empty<Store>();
        }

        public async Task<Store?> GetByIdAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId.HasValue && storeId.Value != id)
            {
                // User trying to access a different store - deny
                return null;
            }
            return await _context.Stores.FindAsync(id);
        }

        public async Task<Store> AddAsync(Store store)
        {
            store.CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            store.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            _context.Stores.Add(store);
            await _context.SaveChangesAsync();
            return store;
        }

        public async Task<bool> UpdateAsync(Store store)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId.HasValue && storeId.Value != store.Id)
            {
                // User trying to update a different store - deny
                return false;
            }

            var existing = await _context.Stores.FindAsync(store.Id);
            if (existing == null) return false;

            existing.AdminId = store.AdminId;
            existing.StoreName = store.StoreName;
            existing.BusinessType = store.BusinessType;
            existing.Phone = store.Phone;
            existing.Email = store.Email;
            existing.Address = store.Address;
            existing.City = store.City;
            existing.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId.HasValue && storeId.Value != id)
            {
                // User trying to delete a different store - deny
                return false;
            }

            var store = await _context.Stores.FindAsync(id);
            if (store == null) return false;

            _context.Stores.Remove(store);
            await _context.SaveChangesAsync();
            return true;
        }
    }
}
