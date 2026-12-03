using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class CustomerAreaRepository : ICustomerAreaRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public CustomerAreaRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<CustomerArea>> GetAllAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _context.CustomerAreas
                .Where(a => a.StoreId == storeId)
                .OrderBy(a => a.AreaName)
                .ToListAsync();
        }

        public async Task<CustomerArea?> GetByIdAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _context.CustomerAreas
                .FirstOrDefaultAsync(a => a.Id == id && a.StoreId == storeId);
        }

        public async Task<CustomerArea?> GetByNameAsync(string areaName)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            return await _context.CustomerAreas
                .FirstOrDefaultAsync(a => a.AreaName == areaName && a.StoreId == storeId);
        }

        public async Task AddAsync(CustomerArea customerArea)
        {
            _context.CustomerAreas.Add(customerArea);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(CustomerArea customerArea)
        {
            _context.CustomerAreas.Update(customerArea);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var entity = await _context.CustomerAreas.FindAsync(id);
            if (entity != null)
            {
                _context.CustomerAreas.Remove(entity);
                await _context.SaveChangesAsync();
            }
        }
    }
}
