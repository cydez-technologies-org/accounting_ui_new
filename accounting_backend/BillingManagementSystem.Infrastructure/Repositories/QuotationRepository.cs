using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class QuotationRepository : IQuotationRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public QuotationRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<QuotationHeader> AddAsync(QuotationHeader quotation)
        {
            _context.QuotationHeaders.Add(quotation);
            await _context.SaveChangesAsync();
            return quotation;
        }

        public async Task<IEnumerable<QuotationHeader>> GetAllAsync()
        {
            return await _context.QuotationHeaders
                .FilterByTenant(_tenantService)
                .Include(q => q.QuotationItems)
                    .ThenInclude(i => i.Item)
                .Include(q => q.QuotationItems)
                    .ThenInclude(i => i.Variant)
                .Include(q => q.AdvancePayments)
                .Include(q => q.Customer)
                .Include(q => q.Branch)
                .Include(q => q.CreatedByUser)
                .Include(q => q.UpdatedByUser)
                .ToListAsync();
        }

        public async Task<(List<QuotationHeader> Items, int TotalCount)> GetPaginatedAsync(int page, int pageSize, bool? isConverted, string? search, int? branchId, DateTime? fromDate, DateTime? toDate)
        {
            var query = _context.QuotationHeaders
                .FilterByTenant(_tenantService)
                .AsQueryable();

            if (branchId.HasValue)
                query = query.Where(q => q.BranchId == branchId.Value);

            if (isConverted.HasValue)
                query = query.Where(q => q.IsConvertedToSale == isConverted.Value);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(q => q.Customer != null && q.Customer.Name.Contains(search));

            if (fromDate.HasValue)
                query = query.Where(q => q.QuotationDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(q => q.QuotationDate < toDate.Value.Date.AddDays(1));

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(q => q.QuotationDate)
                .ThenByDescending(q => q.QuotationId)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Include(q => q.QuotationItems)
                    .ThenInclude(i => i.Item)
                .Include(q => q.QuotationItems)
                    .ThenInclude(i => i.Variant)
                .Include(q => q.AdvancePayments)
                .Include(q => q.Customer)
                .Include(q => q.Branch)
                .Include(q => q.CreatedByUser)
                .Include(q => q.UpdatedByUser)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<QuotationHeader?> GetByIdAsync(int id)
        {
            return await _context.QuotationHeaders
                .FilterByTenant(_tenantService)
                .Include(q => q.QuotationItems)
                    .ThenInclude(i => i.Item)
                .Include(q => q.QuotationItems)
                    .ThenInclude(i => i.Variant)
                .Include(q => q.AdvancePayments)
                .Include(q => q.Customer)
                .Include(q => q.Branch)
                .Include(q => q.CreatedByUser)
                .Include(q => q.UpdatedByUser)
                .FirstOrDefaultAsync(q => q.QuotationId == id);
        }

        public async Task<QuotationHeader> UpdateAsync(QuotationHeader quotation)
        {
            var existingItems = _context.QuotationItems.Where(i => i.QuotationId == quotation.QuotationId);
            _context.QuotationItems.RemoveRange(existingItems);

            var existingPayments = _context.QuotationAdvancePayments.Where(p => p.QuotationId == quotation.QuotationId);
            _context.QuotationAdvancePayments.RemoveRange(existingPayments);

            _context.QuotationHeaders.Update(quotation);
            await _context.SaveChangesAsync();
            return quotation;
        }

        public async Task DeleteAsync(QuotationHeader quotation)
        {
            _context.QuotationHeaders.Remove(quotation);
            await _context.SaveChangesAsync();
        }

        public async Task<string?> GetLastQuotationNumberAsync()
        {
            var lastQuotation = await _context.QuotationHeaders
                .FilterByTenant(_tenantService)
                .Where(q => q.QuotationNo.StartsWith("QT"))
                .OrderByDescending(q => q.QuotationNo)
                .FirstOrDefaultAsync();

            return lastQuotation?.QuotationNo;
        }
    }
}
