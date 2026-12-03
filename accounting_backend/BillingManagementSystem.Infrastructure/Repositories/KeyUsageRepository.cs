using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class KeyUsageRepository : IKeyUsageRepository
    {
        private readonly ApplicationDbContext _context;

        public KeyUsageRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<KeyUsage>> GetAllAsync()
        {
            return await _context.KeyUsages
                .Include(ku => ku.Dealer)
                .Include(ku => ku.DealerUserAssignment)
                .OrderByDescending(ku => ku.CreatedAt)
                .ToListAsync();
        }

        public async Task<KeyUsage?> GetByIdAsync(int id)
        {
            return await _context.KeyUsages
                .Include(ku => ku.Dealer)
                .Include(ku => ku.DealerUserAssignment)
                .FirstOrDefaultAsync(ku => ku.Id == id);
        }

        public async Task<IEnumerable<KeyUsage>> GetByDealerIdAsync(int dealerId)
        {
            return await _context.KeyUsages
                .Include(ku => ku.Dealer)
                .Include(ku => ku.DealerUserAssignment)
                .Where(ku => ku.DealerId == dealerId)
                .OrderByDescending(ku => ku.CreatedAt)
                .ToListAsync();
        }

        public async Task<int> GetTotalKeysUsedByDealerIdAsync(int dealerId)
        {
            return await _context.KeyUsages
                .Where(ku => ku.DealerId == dealerId)
                .SumAsync(ku => ku.KeysUsed);
        }

        public async Task AddAsync(KeyUsage usage)
        {
            usage.CreatedAt = DateTimeHelper.IndianNow;
            _context.KeyUsages.Add(usage);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var usage = await _context.KeyUsages.FindAsync(id);
            if (usage != null)
            {
                _context.KeyUsages.Remove(usage);
                await _context.SaveChangesAsync();
            }
        }
    }
}
