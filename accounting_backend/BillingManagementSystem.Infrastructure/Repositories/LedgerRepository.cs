using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class LedgerRepository : ILedgerRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public LedgerRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<Ledger>> GetAllAsync()
        {
            return await _context.Ledgers
                .Include(l => l.Store)
                .Include(l => l.Branch)
                .Include(l => l.AccountGroup)
                .FilterByTenant(_tenantService)
                .ToListAsync();
        }

        public async Task<Ledger?> GetByIdAsync(int id)
        {
            return await _context.Ledgers
                .Include(l => l.Store)
                .Include(l => l.Branch)
                .Include(l => l.AccountGroup)
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(l => l.Id == id);
        }

        public async Task AddAsync(Ledger ledger)
        {
            _context.Ledgers.Add(ledger);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Ledger ledger)
        {
            _context.Ledgers.Update(ledger);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var ledger = await GetByIdAsync(id);
            if (ledger != null)
            {
                _context.Ledgers.Remove(ledger);
                await _context.SaveChangesAsync();
            }
        }
    }
}
