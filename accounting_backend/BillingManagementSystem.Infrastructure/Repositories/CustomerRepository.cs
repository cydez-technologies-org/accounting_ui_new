using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class CustomerRepository : ICustomerRepository
    {
        private readonly ApplicationDbContext context;
        private readonly ITenantService _tenantService;

        public CustomerRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            this.context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<Customer>> GetAllAsync()
        {
            return await context.Customers
                .Include(c => c.Branch)
                .FilterByTenant(_tenantService)
                .ToListAsync();
        }

        public async Task<Customer?> GetByIdAsync(int id)
        {
            return await context.Customers
                .Include(c => c.Branch)
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<IEnumerable<Customer>> GetByCustomersIdAsync(string customersId)
        {
            return await context.Customers
                .FilterByTenant(_tenantService)
                .Where(i => i.CustomersId == customersId)
                .ToListAsync();
        }

        public async Task AddAsync(Customer item)
        {
            context.Customers.Add(item);
            await context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Customer item)
        {
            context.Customers.Update(item);
            await context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var item = await GetByIdAsync(id);
            if (item != null)
            {
                context.Customers.Remove(item);
                await context.SaveChangesAsync();
            }
        }
    }
}