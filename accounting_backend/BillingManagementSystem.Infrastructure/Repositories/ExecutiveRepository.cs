using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;
using BillingManagementSystem.Infrastructure;
using System.Linq;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ExecutiveRepository : IExecutiveRepository
    {
        private readonly ApplicationDbContext context;

        public ExecutiveRepository(ApplicationDbContext context)
        {
            this.context = context;
        }

        public async Task<IEnumerable<Executive>> GetAllAsync()
        {
            return await context.Executives.ToListAsync();
        }

        public async Task<IEnumerable<Executive>> GetByDealerIdAsync(int dealerId)
        {
            return await context.Executives
                .Where(e => e.DealerId == dealerId)
                .ToListAsync();
        }

        public async Task<Executive?> GetByIdAsync(int id)
        {
            return await context.Executives
                .FirstOrDefaultAsync(e => e.Id == id);
        }

        public async Task AddAsync(Executive executive)
        {
            context.Executives.Add(executive);
            await context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Executive executive)
        {
            context.Executives.Update(executive);
            await context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var existing = await GetByIdAsync(id);
            if (existing != null)
            {
                context.Executives.Remove(existing);
                await context.SaveChangesAsync();
            }
        }
    }
}
