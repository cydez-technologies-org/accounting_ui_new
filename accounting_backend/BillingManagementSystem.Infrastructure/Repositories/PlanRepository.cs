using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class PlanRepository : IPlanRepository
    {
        private readonly ApplicationDbContext _context;

        public PlanRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Plan>> GetAllAsync()
        {
            return await _context.Plans
                .Where(p => p.IsActive)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<Plan>> GetByDistributorIdAsync(int distributorId)
        {
            return await _context.Plans
                .Where(p => p.IsActive && p.DistributorId == distributorId)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<Plan?> GetByIdAsync(int id)
        {
            return await _context.Plans
                .FirstOrDefaultAsync(p => p.Id == id && p.IsActive);
        }

        public async Task<Plan?> GetByIdAndDistributorIdAsync(int id, int distributorId)
        {
            return await _context.Plans
                .FirstOrDefaultAsync(p => p.Id == id && p.IsActive && p.DistributorId == distributorId);
        }

        public async Task<Plan> AddAsync(Plan plan)
        {
            _context.Plans.Add(plan);
            await _context.SaveChangesAsync();
            return plan;
        }

        public async Task UpdateAsync(Plan plan)
        {
            plan.UpdatedDate = DateTimeHelper.IndianNow;
            _context.Plans.Update(plan);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var plan = await _context.Plans.FindAsync(id);
            if (plan != null)
            {
                plan.IsActive = false;
                plan.UpdatedDate = DateTimeHelper.IndianNow;
                await _context.SaveChangesAsync();
            }
        }

        public async Task<IEnumerable<Plan>> SearchAsync(string searchQuery)
        {
            if (string.IsNullOrWhiteSpace(searchQuery))
            {
                return await GetAllAsync();
            }

            var query = searchQuery.ToLower();
            return await _context.Plans
                .Where(p => p.IsActive && 
                       (p.PlanName.ToLower().Contains(query) ||
                        p.Description.ToLower().Contains(query) || 
                        p.Id.ToString().Contains(query)))
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<Plan>> GetByProductTypeAsync(string productType)
        {
            return await _context.Plans
                .Where(p => p.IsActive && p.ProductType == productType)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<Plan>> GetByProductTypeAndDistributorIdAsync(string productType, int distributorId)
        {
            return await _context.Plans
                .Where(p => p.IsActive && p.ProductType == productType && p.DistributorId == distributorId)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<Plan>> SearchByDistributorIdAsync(string searchQuery, int distributorId)
        {
            if (string.IsNullOrWhiteSpace(searchQuery))
            {
                return await GetByDistributorIdAsync(distributorId);
            }

            var query = searchQuery.ToLower();
            return await _context.Plans
                .Where(p => p.IsActive && 
                       p.DistributorId == distributorId &&
                       (p.PlanName.ToLower().Contains(query) ||
                        p.Description.ToLower().Contains(query) || 
                        p.Id.ToString().Contains(query)))
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }
    }
}
