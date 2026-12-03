using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ReceiptNoteRepository : IReceiptNoteRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public ReceiptNoteRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task AddAsync(ReceiptNote receiptNote)
        {
            _context.ReceiptNotes.Add(receiptNote);
            await _context.SaveChangesAsync();
        }

        public async Task<IEnumerable<ReceiptNote>> GetAllAsync()
        {
            return await _context.ReceiptNotes
                .FilterByTenant(_tenantService)
                .Include(r => r.Ledger)
                .Include(r => r.Branch)
                .Include(r => r.Items).ThenInclude(i => i.Item).ThenInclude(item => item.Variants)
                .ToListAsync();
        }

        public async Task<ReceiptNote?> GetByIdAsync(int id)
        {
            return await _context.ReceiptNotes
                .FilterByTenant(_tenantService)
                .Include(r => r.Ledger)
                .Include(r => r.Branch)
                .Include(r => r.Items).ThenInclude(i => i.Item).ThenInclude(item => item.Variants)
                .FirstOrDefaultAsync(r => r.Id == id);
        }

        public async Task UpdateAsync(ReceiptNote receiptNote)
        {
            _context.ReceiptNotes.Update(receiptNote);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(ReceiptNote receiptNote)
        {
            _context.ReceiptNotes.Remove(receiptNote);
            await _context.SaveChangesAsync();
        }
    }
}