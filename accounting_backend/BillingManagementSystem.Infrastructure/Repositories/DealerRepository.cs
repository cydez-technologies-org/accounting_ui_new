using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class DealerRepository : IDealerRepository
    {
        private readonly ApplicationDbContext _context;

        public DealerRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<Dealer>> GetAllAsync()
        {
            return await _context.Dealers
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync();
        }

        public async Task<Dealer?> GetByIdAsync(int id)
        {
            return await _context.Dealers
                .FirstOrDefaultAsync(d => d.Id == id);
        }

        public async Task<IEnumerable<Dealer>> GetByDistributorIdAsync(int distributorId)
        {
            return await _context.Dealers
                .Where(d => d.DistributorId == distributorId)
                .OrderByDescending(d => d.CreatedAt)
                .ToListAsync();
        }

        public async Task AddAsync(Dealer dealer)
        {
            dealer.CreatedAt = DateTimeHelper.IndianNow;
            _context.Dealers.Add(dealer);
            await _context.SaveChangesAsync();
            
            // Auto-generate display DealerId after save (uses DB-generated Id)
            dealer.DealerId = $"DLR-{dealer.Id:D3}";
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Dealer dealer)
        {
            dealer.UpdatedAt = DateTimeHelper.IndianNow;
            _context.Dealers.Update(dealer);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var dealer = await GetByIdAsync(id);
            if (dealer != null)
            {
                _context.Dealers.Remove(dealer);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<bool> ExistsByEmailAsync(string email)
        {
            return await _context.Dealers
                .AnyAsync(d => d.Email == email);
        }

        public async Task<bool> ExistsByLicenseNumberAsync(string licenseNumber)
        {
            return await _context.Dealers
                .AnyAsync(d => d.LicenseNumber == licenseNumber);
        }
    }
}
