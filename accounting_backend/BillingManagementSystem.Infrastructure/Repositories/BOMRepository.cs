using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class BOMRepository : IBOMRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public BOMRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<(IEnumerable<BOM> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null)
        {
            var query = _context.BOMs
                .FilterByTenant(_tenantService)
                .Include(b => b.Branch)
                .Include(b => b.FinalProducts).ThenInclude(fp => fp.Item).ThenInclude(i => i!.Variants)
                .Include(b => b.RawMaterials).ThenInclude(rm => rm.Item).ThenInclude(i => i!.Variants)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(b => b.Name.ToLower().Contains(searchLower));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(b => b.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<BOM?> GetByIdAsync(int id)
        {
            return await _context.BOMs
                .FilterByTenant(_tenantService)
                .Include(b => b.Branch)
                .Include(b => b.FinalProducts).ThenInclude(fp => fp.Item).ThenInclude(i => i!.Variants)
                .Include(b => b.RawMaterials).ThenInclude(rm => rm.Item).ThenInclude(i => i!.Variants)
                .FirstOrDefaultAsync(b => b.Id == id);
        }

        public async Task<BOM?> GetByItemAsync(int itemId, int? variantId)
        {
            var query = _context.BOMs
                .FilterByTenant(_tenantService)
                .Include(b => b.Branch)
                .Include(b => b.FinalProducts).ThenInclude(fp => fp.Item).ThenInclude(i => i!.Variants)
                .Include(b => b.RawMaterials).ThenInclude(rm => rm.Item).ThenInclude(i => i!.Variants)
                .AsQueryable();

            if (variantId.HasValue)
                query = query.Where(b => b.FinalProducts.Any(fp => fp.ItemId == itemId && fp.VariantId == variantId.Value));
            else
                query = query.Where(b => b.FinalProducts.Any(fp => fp.ItemId == itemId && fp.VariantId == null));

            return await query.FirstOrDefaultAsync();
        }

        public async Task AddAsync(BOM bom)
        {
            _context.BOMs.Add(bom);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(BOM bom)
        {
            _context.BOMs.Update(bom);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(BOM bom)
        {
            _context.BOMs.Remove(bom);
            await _context.SaveChangesAsync();
        }
    }
}
