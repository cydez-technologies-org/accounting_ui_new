using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class BranchTableRepository : IBranchTableRepository
    {
        private readonly ApplicationDbContext _context;

        public BranchTableRepository(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<IEnumerable<BranchTable>> GetByBranchIdAsync(int branchId)
        {
            return await _context.BranchTables
                .Where(t => t.BranchId == branchId)
                .OrderBy(t => t.Id)
                .ToListAsync();
        }

        public async Task<BranchTable?> GetByIdAsync(int id)
        {
            return await _context.BranchTables.FindAsync(id);
        }

        public async Task<BranchTable> AddAsync(BranchTable table)
        {
            _context.BranchTables.Add(table);
            await _context.SaveChangesAsync();
            return table;
        }

        public async Task UpdateAsync(BranchTable table)
        {
            _context.BranchTables.Update(table);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(BranchTable table)
        {
            _context.BranchTables.Remove(table);
            await _context.SaveChangesAsync();
        }
    }
}
