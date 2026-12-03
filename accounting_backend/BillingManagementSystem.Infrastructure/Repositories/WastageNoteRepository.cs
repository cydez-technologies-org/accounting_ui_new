using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class DeliveryItemNoteRepository : IDeliveryItemNoteRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public DeliveryItemNoteRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task AddAsync(DeliveryItemNote note)
        {
            _context.DeliveryItemNotes.Add(note);
            await _context.SaveChangesAsync();
        }

        public async Task<IEnumerable<DeliveryItemNote>> GetAllAsync()
        {
            return await _context.DeliveryItemNotes
                .FilterByTenant(_tenantService)
                .Include(d => d.Ledger)
                .Include(d => d.Branch)
                .Include(d => d.Items).ThenInclude(i => i.Item).ThenInclude(item => item.Variants)
                .ToListAsync();
        }

        public async Task<DeliveryItemNote?> GetByIdAsync(int id)
        {
            return await _context.DeliveryItemNotes
                .FilterByTenant(_tenantService)
                .Include(d => d.Ledger)
                .Include(d => d.Branch)
                .Include(d => d.Items).ThenInclude(i => i.Item).ThenInclude(item => item.Variants)
                .FirstOrDefaultAsync(d => d.Id == id);
        }

        public async Task UpdateAsync(DeliveryItemNote note)
        {
            _context.DeliveryItemNotes.Update(note);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(DeliveryItemNote note)
        {
            _context.DeliveryItemNotes.Remove(note);
            await _context.SaveChangesAsync();
        }
    }
}
