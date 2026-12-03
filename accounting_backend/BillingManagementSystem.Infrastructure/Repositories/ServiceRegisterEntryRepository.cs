using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ServiceRegisterEntryRepository : IServiceRegisterEntryRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public ServiceRegisterEntryRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<ServiceRegisterEntry>> GetAllAsync(
            int? templateId = null,
            string? search = null,
            ServiceRegisterEntryStatus? status = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int? customerId = null)
        {
            var customerQuery = _context.Customers
                .FilterByTenant(_tenantService)
                .AsQueryable();

            var query = _context.ServiceRegisterEntries
                .FilterByTenant(_tenantService)
                .Include(e => e.Entries)
                .OrderByDescending(e => e.CreatedAt)
                .AsQueryable();

            if (templateId.HasValue)
                query = query.Where(e => e.TemplateId == templateId.Value);

            if (status.HasValue)
                query = query.Where(e => e.Status == status.Value);

            if (fromDate.HasValue)
                query = query.Where(e => e.CreatedAt >= fromDate.Value);

            if (toDate.HasValue)
                query = query.Where(e => e.CreatedAt <= toDate.Value);

            if (customerId.HasValue)
                query = query.Where(e => e.CustomerId == customerId.Value);

            var normalizedSearch = string.IsNullOrWhiteSpace(search)
                ? null
                : search.Trim().ToLower();

            if (normalizedSearch != null)
            {
                var pattern = $"%{normalizedSearch}%";

                query = query.Where(e =>
                    EF.Functions.Like((e.ReferenceNumber ?? string.Empty).ToLower(), pattern)
                    || EF.Functions.Like((e.InvoiceBillNo ?? string.Empty).ToLower(), pattern)
                    || (e.CustomerId.HasValue && customerQuery.Any(c =>
                        c.Id == e.CustomerId.Value
                        && EF.Functions.Like((c.Name ?? string.Empty).ToLower(), pattern)))
                    || e.Entries.Any(f => EF.Functions.Like((f.Value ?? string.Empty).ToLower(), pattern)));
            }

            return await query.ToListAsync();
        }

        public async Task<ServiceRegisterEntry?> GetByIdAsync(int id)
        {
            return await _context.ServiceRegisterEntries
                .FilterByTenant(_tenantService)
                .Include(e => e.Entries)
                .Include(e => e.Items)
                .FirstOrDefaultAsync(e => e.Id == id);
        }

        public async Task AddAsync(ServiceRegisterEntry entry)
        {
            _context.ServiceRegisterEntries.Add(entry);
            await _context.SaveChangesAsync();

            // Generate reference number using the auto-incremented Id
            entry.ReferenceNumber = $"SRE{entry.Id:D5}";
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(ServiceRegisterEntry entry)
        {
            // Remove old fields and items (cascade deletes them)
            var oldFields = await _context.ServiceRegisterEntryFields
                .Where(f => f.EntryId == entry.Id).ToListAsync();
            _context.ServiceRegisterEntryFields.RemoveRange(oldFields);

            var oldItems = await _context.ServiceRegisterEntryItems
                .Where(i => i.EntryId == entry.Id).ToListAsync();
            _context.ServiceRegisterEntryItems.RemoveRange(oldItems);

            _context.ServiceRegisterEntries.Update(entry);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var entry = await _context.ServiceRegisterEntries.FindAsync(id);
            if (entry != null)
            {
                _context.ServiceRegisterEntries.Remove(entry);
                await _context.SaveChangesAsync();
            }
        }

        public async Task UpdateStatusAsync(int id, ServiceRegisterEntryStatus status)
        {
            var entry = await _context.ServiceRegisterEntries
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(e => e.Id == id);

            if (entry != null)
            {
                entry.Status = status;
                await _context.SaveChangesAsync();
            }
        }
    }
}
