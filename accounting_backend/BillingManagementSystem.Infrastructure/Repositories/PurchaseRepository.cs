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
    public class PurchaseRepository : IPurchaseRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public PurchaseRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<PurchaseHeader>> GetAllAsync()
        {
            return await _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.Vendor)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Item)
                        .ThenInclude(i => i!.Category)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Variant)
                .Include(p => p.CreatedByUser)
                .Include(p => p.UpdatedByUser)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<(IEnumerable<PurchaseHeader> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null, string? purchaseType = null)
        {
            var query = _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.Vendor)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Item)
                        .ThenInclude(i => i!.Category)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Variant)
                .Include(p => p.CreatedByUser)
                .Include(p => p.UpdatedByUser)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(purchaseType))
            {
                query = query.Where(p => p.PurchaseType == purchaseType);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(p =>
                    p.InvoiceNumber.ToLower().Contains(searchLower) ||
                    (p.PurchaseNumber != null && p.PurchaseNumber.ToLower().Contains(searchLower)) ||
                    (p.Vendor != null && p.Vendor.VendorName.ToLower().Contains(searchLower))
                );
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(p => p.CreatedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<PurchaseHeader> Items, int TotalCount)> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? invoiceNumber = null, DateTime? invoiceDate = null)
        {
            var query = _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.Vendor)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Item)
                        .ThenInclude(i => i!.Category)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Variant)
                .Include(p => p.CreatedByUser)
                .Include(p => p.UpdatedByUser)
                .AsQueryable();

            if (vendorId.HasValue)
            {
                query = query.Where(p => p.VendorId == vendorId.Value);
            }

            if (branchId.HasValue)
            {
                query = query.Where(p => p.BranchId == branchId.Value);
            }

            if (!string.IsNullOrWhiteSpace(invoiceNumber))
            {
                var invoiceNumberLower = invoiceNumber.ToLower();
                query = query.Where(p => p.InvoiceNumber.ToLower().Contains(invoiceNumberLower));
            }

            if (invoiceDate.HasValue)
            {
                query = query.Where(p => p.InvoiceDate.Date == invoiceDate.Value.Date);
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(p => p.CreatedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<PurchaseHeader?> GetByIdAsync(int id)
        {
            return await _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.Vendor)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Item)
                        .ThenInclude(i => i!.Category)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Variant)
                .Include(p => p.CreatedByUser)
                .Include(p => p.UpdatedByUser)
                .FirstOrDefaultAsync(p => p.PurchaseId == id);
        }

        public async Task<PurchaseHeader?> GetByInvoiceNumberAsync(string invoiceNumber)
        {
            return await _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.Vendor)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Item)
                        .ThenInclude(i => i!.Category)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Variant)
                .Include(p => p.CreatedByUser)
                .Include(p => p.UpdatedByUser)
                .FirstOrDefaultAsync(p => p.InvoiceNumber == invoiceNumber);
        }

        public async Task<IEnumerable<PurchaseHeader>> GetByVendorIdAsync(int vendorId)
        {
            return await _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.Vendor)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Item)
                        .ThenInclude(i => i!.Category)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Variant)
                .Include(p => p.CreatedByUser)
                .Include(p => p.UpdatedByUser)
                .Where(p => p.VendorId == vendorId)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<IEnumerable<PurchaseHeader>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            return await _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.Vendor)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Item)
                        .ThenInclude(i => i!.Category)
                .Include(p => p.PurchaseItems)
                    .ThenInclude(pi => pi.Variant)
                .Include(p => p.CreatedByUser)
                .Include(p => p.UpdatedByUser)
                .Where(p => p.InvoiceDate >= startDate && p.InvoiceDate <= endDate)
                .OrderByDescending(p => p.CreatedDate)
                .ToListAsync();
        }

        public async Task<string?> GetLastInvoiceNumberAsync(string prefix = "INV")
        {
            return await _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Where(p => p.InvoiceNumber.StartsWith(prefix))
                .OrderByDescending(p => p.PurchaseId)
                .Select(p => p.InvoiceNumber)
                .FirstOrDefaultAsync();
        }

        public async Task<int> AddAsync(PurchaseHeader purchase)
        {
            _context.PurchaseHeaders.Add(purchase);
            await _context.SaveChangesAsync();
            return purchase.PurchaseId;
        }

        public async Task UpdateAsync(PurchaseHeader purchase)
        {
            _context.PurchaseHeaders.Update(purchase);
            await _context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var purchase = await _context.PurchaseHeaders
                .FilterByTenant(_tenantService)
                .Include(p => p.PurchaseItems)
                .FirstOrDefaultAsync(p => p.PurchaseId == id);
            
            if (purchase != null)
            {
                // Get all PurchaseItemIds for this purchase
                var purchaseItemIds = purchase.PurchaseItems.Select(pi => pi.PurchaseItemId).ToList();

                // Delete all InventoryBatches that reference these PurchaseItems
                if (purchaseItemIds.Count > 0)
                {
                    var inventoryBatches = await _context.Set<InventoryBatch>()
                        .Where(ib => ib.PurchaseItemId.HasValue && purchaseItemIds.Contains(ib.PurchaseItemId.Value))
                        .ToListAsync();

                    foreach (var batch in inventoryBatches)
                    {
                        _context.Set<InventoryBatch>().Remove(batch);
                    }
                }

                _context.PurchaseHeaders.Remove(purchase);
                await _context.SaveChangesAsync();
            }
        }

        public async Task<PurchaseItem?> GetPurchaseItemByIdAsync(int purchaseItemId)
        {
            return await _context.Set<PurchaseItem>()
                .Include(pi => pi.Item)
                .Include(pi => pi.PurchaseHeader)
                .Where(pi => pi.PurchaseItemId == purchaseItemId)
                .Where(pi => pi.PurchaseHeader.StoreId == _tenantService.GetCurrentStoreId() &&
                             (!_tenantService.GetCurrentBranchId().HasValue || pi.PurchaseHeader.BranchId == _tenantService.GetCurrentBranchId()))
                .FirstOrDefaultAsync();
        }

        public async Task DeletePurchaseItemAsync(int purchaseItemId)
        {
            var purchaseItem = await _context.Set<PurchaseItem>()
                .Include(pi => pi.PurchaseHeader)
                .Where(pi => pi.PurchaseItemId == purchaseItemId)
                .Where(pi => pi.PurchaseHeader.StoreId == _tenantService.GetCurrentStoreId() &&
                             (!_tenantService.GetCurrentBranchId().HasValue || pi.PurchaseHeader.BranchId == _tenantService.GetCurrentBranchId()))
                .FirstOrDefaultAsync();
            
            if (purchaseItem != null)
            {
                // Delete all InventoryBatches that reference this PurchaseItem
                var inventoryBatches = await _context.Set<InventoryBatch>()
                    .Where(ib => ib.PurchaseItemId == purchaseItemId)
                    .ToListAsync();

                foreach (var batch in inventoryBatches)
                {
                    _context.Set<InventoryBatch>().Remove(batch);
                }

                _context.Set<PurchaseItem>().Remove(purchaseItem);
                await _context.SaveChangesAsync();
            }
        }
    }
}
