using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ProductionEntryRepository : IProductionEntryRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public ProductionEntryRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<(IEnumerable<ProductionEntry> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null)
        {
            var query = _context.ProductionEntries
                .FilterByTenant(_tenantService)
                .Include(pe => pe.Branch)
                .Include(pe => pe.BOM)
                .Include(pe => pe.FinalProductItems).ThenInclude(fp => fp.Item).ThenInclude(i => i!.Variants)
                .Include(pe => pe.RawMaterialItems).ThenInclude(rm => rm.Item).ThenInclude(i => i!.Variants)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(pe => pe.PENumber.ToLower().Contains(searchLower)
                    || (pe.BOM != null && pe.BOM.Name.ToLower().Contains(searchLower)));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(pe => pe.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<ProductionEntry?> GetByIdAsync(int id)
        {
            return await _context.ProductionEntries
                .FilterByTenant(_tenantService)
                .Include(pe => pe.Branch)
                .Include(pe => pe.BOM)
                .Include(pe => pe.FinalProductItems).ThenInclude(fp => fp.Item).ThenInclude(i => i!.Variants)
                .Include(pe => pe.RawMaterialItems).ThenInclude(rm => rm.Item).ThenInclude(i => i!.Variants)
                .FirstOrDefaultAsync(pe => pe.Id == id);
        }

        public async Task AddAsync(ProductionEntry entry)
        {
            _context.ProductionEntries.Add(entry);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(ProductionEntry entry)
        {
            _context.ProductionEntries.Update(entry);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(ProductionEntry entry)
        {
            _context.ProductionEntries.Remove(entry);
            await _context.SaveChangesAsync();
        }
    }
}
