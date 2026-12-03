using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ServiceRegisterTemplateRepository : IServiceRegisterTemplateRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public ServiceRegisterTemplateRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<ServiceRegisterTemplate>> GetAllAsync()
        {
            return await _context.ServiceRegisterTemplates
                .FilterByTenant(_tenantService)
                .Include(t => t.Headers)
                .OrderBy(t => t.TemplateName)
                .ToListAsync();
        }

        public async Task<ServiceRegisterTemplate?> GetByIdAsync(int id)
        {
            return await _context.ServiceRegisterTemplates
                .FilterByTenant(_tenantService)
                .Include(t => t.Headers.OrderBy(h => h.DisplayOrder))
                    .ThenInclude(h => h.Fields.OrderBy(f => f.DisplayOrder))
                        .ThenInclude(f => f.Options.OrderBy(o => o.DisplayOrder))
                .Include(t => t.Terms.OrderBy(x => x.DisplayOrder))
                .Include(t => t.AcknowledgementSections.OrderBy(x => x.DisplayOrder))
                .FirstOrDefaultAsync(t => t.Id == id);
        }

        public async Task AddAsync(ServiceRegisterTemplate template)
        {
            _context.ServiceRegisterTemplates.Add(template);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(ServiceRegisterTemplate template)
        {
            // Remove old headers (cascade deletes fields and options)
            var oldHeaders = await _context.ServiceRegisterHeaders
                .Where(h => h.TemplateId == template.Id)
                .ToListAsync();
            _context.ServiceRegisterHeaders.RemoveRange(oldHeaders);

            // Remove old terms
            var oldTerms = await _context.ServiceRegisterTemplateTerms
                .Where(x => x.TemplateId == template.Id)
                .ToListAsync();
            _context.ServiceRegisterTemplateTerms.RemoveRange(oldTerms);

            // Remove old acknowledgement sections
            var oldSections = await _context.ServiceRegisterTemplateAcknowledgementSections
                .Where(x => x.TemplateId == template.Id)
                .ToListAsync();
            _context.ServiceRegisterTemplateAcknowledgementSections.RemoveRange(oldSections);

            _context.ServiceRegisterTemplates.Update(template);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var template = await _context.ServiceRegisterTemplates.FindAsync(id);
            if (template != null)
            {
                _context.ServiceRegisterTemplates.Remove(template);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<bool> ExistsAsync(string templateName, int? excludeId = null)
        {
            var query = _context.ServiceRegisterTemplates
                .FilterByTenant(_tenantService)
                .Where(t => t.TemplateName.ToLower() == templateName.ToLower());

            if (excludeId.HasValue)
                query = query.Where(t => t.Id != excludeId.Value);

            return await query.AnyAsync();
        }
    }
}
