using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ManufacturerRepository : IManufacturerRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public ManufacturerRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<Manufacturer>> GetAllAsync()
        {
            return await _context.Manufacturers
                .FilterByTenant(_tenantService)
                .ToListAsync();
        }

        public async Task<Manufacturer> GetByIdAsync(int id)
        {
            return await _context.Manufacturers
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(m => m.Id == id);
        }

        public async Task<Manufacturer> GetByCodeAsync(string code)
        {
            return await _context.Manufacturers
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(m => m.Code == code);
        }

        public async Task<Manufacturer?> GetByNameAsync(string name)
        {
            return await _context.Manufacturers
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(m => m.Name.ToLower() == name.ToLower());
        }

        public async Task AddAsync(Manufacturer manufacturer)
        {
            _context.Manufacturers.Add(manufacturer);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Manufacturer manufacturer)
        {
            _context.Manufacturers.Update(manufacturer);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var manufacturer = await GetByIdAsync(id);
            if (manufacturer != null)
            {
                _context.Manufacturers.Remove(manufacturer);
                await _context.SaveChangesAsync();
            }
        }
    }
}
