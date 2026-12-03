using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class DeliveryNoteRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public DeliveryNoteRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<DeliveryNote> AddAsync(DeliveryNote note)
        {
            _context.DeliveryNotes.Add(note);
            await _context.SaveChangesAsync();
            
            // Clear navigation properties to avoid circular reference
            foreach (var item in note.Items)
            {
                item.DeliveryNote = null;
                item.Item = null;
            }
            note.Customer = null;
            
            return note;
        }

        public async Task<List<DeliveryNote>> GetAllAsync()
        {
            return await _context.DeliveryNotes
                .FilterByTenant(_tenantService)
                .Include(d => d.Customer)
                .Include(d => d.Items)
                    .ThenInclude(i => i.Item)
                        .ThenInclude(item => item.Variants)
                .ToListAsync();
        }

        public async Task<DeliveryNote?> GetByIdAsync(int id)
        {
            return await _context.DeliveryNotes
                .FilterByTenant(_tenantService)
                .Include(d => d.Customer)
                .Include(d => d.Items)
                    .ThenInclude(i => i.Item)
                        .ThenInclude(item => item.Variants)
                .FirstOrDefaultAsync(d => d.Id == id);
        }

        public async Task<bool> UpdateAsync(DeliveryNote note)
        {
            _context.DeliveryNotes.Update(note);
            var result = await _context.SaveChangesAsync();
            return result > 0;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var note = await _context.DeliveryNotes
                .Include(d => d.Items)
                .FirstOrDefaultAsync(d => d.Id == id);
            
            if (note == null) return false;
            
            _context.DeliveryNotes.Remove(note);
            var result = await _context.SaveChangesAsync();
            return result > 0;
        }
    }
}