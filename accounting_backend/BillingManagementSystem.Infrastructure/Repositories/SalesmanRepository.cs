using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class SalesmanRepository : ISalesmanRepository
    {
        private readonly ApplicationDbContext context;
        private readonly ITenantService _tenantService;

        public SalesmanRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            this.context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<Salesman>> GetAllAsync()
        {
            return await context.Salesmen
                .FilterByTenant(_tenantService)
                .ToListAsync();
        }

        public async Task<Salesman?> GetByIdAsync(int id)
        {
            return await context.Salesmen
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(s => s.Id == id);
        }

        public async Task<Salesman?> GetBySalesmanIdAsync(string salesmanId)
        {
            return await context.Salesmen
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(s => s.SalesmanId == salesmanId);
        }

        public async Task AddAsync(Salesman salesman)
        {
            context.Salesmen.Add(salesman);
            await context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Salesman salesman)
        {
            context.Salesmen.Update(salesman);
            await context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var s = await GetByIdAsync(id);
            if (s != null)
            {
                context.Salesmen.Remove(s);
                await context.SaveChangesAsync();
            }
        }
    }
}
