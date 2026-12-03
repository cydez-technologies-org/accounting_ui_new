using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class SalesReturnRepository : ISalesReturnRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public SalesReturnRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<SalesReturn>> GetAllAsync()
        {
            return await _context.SalesReturns
                .FilterByTenant(_tenantService)
                .Include(x => x.Customer)
                .Include(x => x.Item)
                .ToListAsync();
        }

        public async Task<SalesReturn?> GetByIdAsync(int id)
        {
            return await _context.SalesReturns
                .FilterByTenant(_tenantService)
                .Include(x => x.Customer)
                .Include(x => x.Item)
                .FirstOrDefaultAsync(x => x.Id == id);
        }

        public async Task<SalesReturn?> GetByReturnNumberAsync(string returnNumber)
        {
            return await _context.SalesReturns
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(x => x.ReturnNumber == returnNumber);
        }

        public async Task AddAsync(SalesReturn salesReturn)
        {
            await _context.SalesReturns.AddAsync(salesReturn);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(SalesReturn salesReturn)
        {
            _context.SalesReturns.Update(salesReturn);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var entity = await GetByIdAsync(id);
            if (entity != null)
            {
                _context.SalesReturns.Remove(entity);
                await _context.SaveChangesAsync();
            }
        }
    }
}
