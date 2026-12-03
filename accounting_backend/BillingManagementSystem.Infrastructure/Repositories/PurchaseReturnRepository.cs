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
    public class PurchaseReturnRepository : IPurchaseReturnRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public PurchaseReturnRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<PurchaseReturn>> GetAllAsync()
        {
            return await _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.Vendor)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Item)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Variant)
                .OrderByDescending(pr => pr.CreatedDate)
                .ToListAsync();
        }

        public async Task<(IEnumerable<PurchaseReturn> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null)
        {
            var query = _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.Vendor)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Item)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Variant)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(pr =>
                    pr.ReturnNumber.ToLower().Contains(searchLower) ||
                    (pr.Vendor != null && pr.Vendor.VendorName.ToLower().Contains(searchLower))
                );
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(pr => pr.CreatedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<PurchaseReturn> Items, int TotalCount)> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? returnNumber = null, DateTime? returnDate = null)
        {
            var query = _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.Vendor)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Item)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Variant)
                .AsQueryable();

            if (vendorId.HasValue)
            {
                query = query.Where(pr => pr.VendorId == vendorId.Value);
            }

            if (branchId.HasValue)
            {
                query = query.Where(pr => pr.BranchId == branchId.Value);
            }

            if (!string.IsNullOrWhiteSpace(returnNumber))
            {
                var returnNumberLower = returnNumber.ToLower();
                query = query.Where(pr => pr.ReturnNumber.ToLower().Contains(returnNumberLower));
            }

            if (returnDate.HasValue)
            {
                query = query.Where(pr => pr.ReturnDate.Date == returnDate.Value.Date);
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(pr => pr.CreatedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<PurchaseReturn?> GetByIdAsync(int id)
        {
            return await _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.Vendor)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Item)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Variant)
                .FirstOrDefaultAsync(pr => pr.PurchaseReturnId == id);
        }

        public async Task<PurchaseReturn?> GetByReturnNumberAsync(string returnNumber)
        {
            return await _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.Vendor)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Item)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Variant)
                .FirstOrDefaultAsync(pr => pr.ReturnNumber == returnNumber);
        }

        public async Task<IEnumerable<PurchaseReturn>> GetByPurchaseIdAsync(int purchaseId)
        {
            return await _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.Vendor)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Item)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Variant)
                .Where(pr => pr.PurchaseId == purchaseId)
                .OrderByDescending(pr => pr.CreatedDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<PurchaseReturn>> GetByVendorIdAsync(int vendorId)
        {
            return await _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.Vendor)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Item)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Variant)
                .Where(pr => pr.VendorId == vendorId)
                .OrderByDescending(pr => pr.CreatedDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<PurchaseReturn>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            return await _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.Vendor)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Item)
                .Include(pr => pr.PurchaseReturnItems)
                    .ThenInclude(pri => pri.Variant)
                .Where(pr => pr.ReturnDate >= startDate && pr.ReturnDate <= endDate)
                .OrderByDescending(pr => pr.CreatedDate)
                .ToListAsync();
        }

        public async Task<string?> GetLastReturnNumberAsync()
        {
            return await _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .OrderByDescending(pr => pr.PurchaseReturnId)
                .Select(pr => pr.ReturnNumber)
                .FirstOrDefaultAsync();
        }

        public async Task<int> AddAsync(PurchaseReturn purchaseReturn)
        {
            _context.PurchaseReturns.Add(purchaseReturn);
            await _context.SaveChangesAsync();
            return purchaseReturn.PurchaseReturnId;
        }

        public async Task UpdateAsync(PurchaseReturn purchaseReturn)
        {
            _context.PurchaseReturns.Update(purchaseReturn);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var purchaseReturn = await _context.PurchaseReturns
                .FilterByTenant(_tenantService)
                .Include(pr => pr.PurchaseReturnItems)
                .FirstOrDefaultAsync(pr => pr.PurchaseReturnId == id);
            
            if (purchaseReturn != null)
            {
                _context.PurchaseReturns.Remove(purchaseReturn);
                await _context.SaveChangesAsync();
            }
        }
    }
}
