using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class BranchRepository(ApplicationDbContext context, ITenantService tenantService) : IBranchRepository
    {
        public async Task<IEnumerable<Branch>> GetAllAsync()
        {
            return await context.Branches
                .FilterByTenant(tenantService)
                .ToListAsync();
        }

        public async Task<Branch?> GetByIdAsync(int id)
        {
            return await context.Branches
                .FilterByTenant(tenantService)
                .FirstOrDefaultAsync(b => b.Id == id);
        }

        public async Task<IEnumerable<Branch>> GetByAdminIdAsync(string adminId)
        {
            return await context.Branches
                .FilterByTenant(tenantService)
                .ToListAsync();
        }

        public async Task AddAsync(Branch entity)
        {
            context.Branches.Add(entity);
            await context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Branch entity)
        {
            context.Branches.Update(entity);
            await context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var entity = await GetByIdAsync(id);
            if (entity != null)
            {
                context.Branches.Remove(entity);
                await context.SaveChangesAsync();
            }
        }
    }
}
