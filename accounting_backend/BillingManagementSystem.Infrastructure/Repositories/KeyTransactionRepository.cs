using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class KeyTransactionRepository : IKeyTransactionRepository
    {
        private readonly ApplicationDbContext _context;

        public KeyTransactionRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<KeyTransaction>> GetAllAsync()
        {
            return await _context.KeyTransactions
                .Include(kt => kt.Dealer)
                .Include(kt => kt.Distributor)
                .OrderByDescending(kt => kt.CreatedAt)
                .ToListAsync();
        }

        public async Task<KeyTransaction?> GetByIdAsync(int id)
        {
            return await _context.KeyTransactions
                .Include(kt => kt.Dealer)
                .Include(kt => kt.Distributor)
                .FirstOrDefaultAsync(kt => kt.Id == id);
        }

        public async Task<IEnumerable<KeyTransaction>> GetByDealerIdAsync(int dealerId)
        {
            return await _context.KeyTransactions
                .Include(kt => kt.Dealer)
                .Include(kt => kt.Distributor)
                .Where(kt => kt.DealerId == dealerId)
                .OrderByDescending(kt => kt.CreatedAt)
                .ToListAsync();
        }

        public async Task<IEnumerable<KeyTransaction>> GetByDistributorIdAsync(int distributorId)
        {
            return await _context.KeyTransactions
                .Include(kt => kt.Dealer)
                .Include(kt => kt.Distributor)
                .Where(kt => kt.DistributorId == distributorId)
                .OrderByDescending(kt => kt.CreatedAt)
                .ToListAsync();
        }

        public async Task<int> GetTotalKeysByDealerIdAsync(int dealerId)
        {
            return await _context.KeyTransactions
                .Where(kt => kt.DealerId == dealerId)
                .SumAsync(kt => kt.KeysPurchased);
        }

        public async Task AddAsync(KeyTransaction transaction)
        {
            transaction.CreatedAt = DateTimeHelper.IndianNow;
            transaction.TransactionDate = DateTimeHelper.IndianNow;
            _context.KeyTransactions.Add(transaction);
            await _context.SaveChangesAsync();

            // Auto-generate display TransactionId after save
            transaction.TransactionId = $"KT-{transaction.Id:D5}";
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(KeyTransaction transaction)
        {
            transaction.UpdatedAt = DateTimeHelper.IndianNow;
            _context.KeyTransactions.Update(transaction);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var transaction = await _context.KeyTransactions.FindAsync(id);
            if (transaction != null)
            {
                _context.KeyTransactions.Remove(transaction);
                await _context.SaveChangesAsync();
            }
        }
    }
}
