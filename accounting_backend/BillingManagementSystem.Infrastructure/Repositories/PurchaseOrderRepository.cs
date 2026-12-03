using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class PurchaseOrderRepository : IPurchaseOrderRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public PurchaseOrderRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<PurchaseOrderHeader> AddAsync(PurchaseOrderHeader order)
        {
            _context.PurchaseOrderHeaders.Add(order);
            await _context.SaveChangesAsync();
            return order;
        }

        public async Task<IEnumerable<PurchaseOrderHeader>> GetAllAsync()
        {
            return await _context.PurchaseOrderHeaders
                .FilterByTenant(_tenantService)
                .Where(o => o.ConvertedToPurchaseId == null)
                .Include(o => o.PurchaseOrderItems)
                    .ThenInclude(i => i.Item)
                .Include(o => o.PurchaseOrderItems)
                    .ThenInclude(i => i.Variant)
                .OrderByDescending(o => o.CreatedDate)
                .ToListAsync();
        }

        public async Task<(IEnumerable<PurchaseOrderHeader> Items, int TotalCount)> GetAllAsync(int page, int pageSize, string? search = null)
        {
            var query = _context.PurchaseOrderHeaders
                .FilterByTenant(_tenantService)
                .Where(o => o.ConvertedToPurchaseId == null)
                .Include(o => o.Vendor)
                .Include(o => o.PurchaseOrderItems)
                    .ThenInclude(i => i.Item)
                .Include(o => o.PurchaseOrderItems)
                    .ThenInclude(i => i.Variant)
                .AsQueryable();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(o =>
                    o.OrderNumber.ToLower().Contains(searchLower) ||
                    (o.Vendor != null && o.Vendor.VendorName.ToLower().Contains(searchLower))
                );
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(o => o.CreatedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<PurchaseOrderHeader> Items, int TotalCount)> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? orderNumber = null, DateTime? orderDate = null)
        {
            var query = _context.PurchaseOrderHeaders
                .FilterByTenant(_tenantService)
                .Where(o => o.ConvertedToPurchaseId == null)
                .Include(o => o.Vendor)
                .Include(o => o.PurchaseOrderItems)
                    .ThenInclude(i => i.Item)
                .Include(o => o.PurchaseOrderItems)
                    .ThenInclude(i => i.Variant)
                .AsQueryable();

            if (vendorId.HasValue)
            {
                query = query.Where(o => o.VendorId == vendorId.Value);
            }

            if (branchId.HasValue)
            {
                query = query.Where(o => o.BranchId == branchId.Value);
            }

            if (!string.IsNullOrWhiteSpace(orderNumber))
            {
                var orderNumberLower = orderNumber.ToLower();
                query = query.Where(o => o.OrderNumber.ToLower().Contains(orderNumberLower));
            }

            if (orderDate.HasValue)
            {
                query = query.Where(o => o.OrderDate.Date == orderDate.Value.Date);
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(o => o.CreatedDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<PurchaseOrderHeader?> GetByIdAsync(int id)
        {
            return await _context.PurchaseOrderHeaders
                .FilterByTenant(_tenantService)
                .Include(o => o.PurchaseOrderItems)
                    .ThenInclude(i => i.Item)
                .Include(o => o.PurchaseOrderItems)
                    .ThenInclude(i => i.Variant)
                .FirstOrDefaultAsync(o => o.PurchaseOrderId == id);
        }

        public async Task<PurchaseOrderHeader> UpdateAsync(PurchaseOrderHeader order)
        {
            // Remove existing items
            var existingItems = _context.PurchaseOrderItems.Where(i => i.PurchaseOrderId == order.PurchaseOrderId);
            _context.PurchaseOrderItems.RemoveRange(existingItems);
            
            // Update order
            _context.PurchaseOrderHeaders.Update(order);
            await _context.SaveChangesAsync();
            return order;
        }

        public async Task DeleteAsync(PurchaseOrderHeader order)
        {
            _context.PurchaseOrderHeaders.Remove(order);
            await _context.SaveChangesAsync();
        }

        public async Task<bool> DeletePurchaseOrderItemAsync(int purchaseOrderItemId)
        {
            var order = await _context.PurchaseOrderHeaders
                .FilterByTenant(_tenantService)
                .Include(o => o.PurchaseOrderItems)
                .FirstOrDefaultAsync(o => o.PurchaseOrderItems.Any(i => i.PurchaseOrderItemId == purchaseOrderItemId));
            if (order == null) return false;

            var item = order.PurchaseOrderItems.FirstOrDefault(i => i.PurchaseOrderItemId == purchaseOrderItemId);
            if (item == null) return false;

            // Remove item from the navigation collection and mark for deletion
            order.PurchaseOrderItems.Remove(item);
            _context.PurchaseOrderItems.Remove(item);

            if (order.PurchaseOrderItems.Count == 0)
            {
                // Last item deleted – remove the entire order
                _context.PurchaseOrderHeaders.Remove(order);
            }
            else
            {
                // Recalculate header totals from remaining items
                order.SubTotal = order.PurchaseOrderItems.Sum(i => i.Cost);
                order.TaxAmount = order.PurchaseOrderItems.Sum(i => i.TaxAmount);
                order.DiscountAmount = order.PurchaseOrderItems.Sum(i => i.DiscountAmount);
                order.GrandTotal = order.PurchaseOrderItems.Sum(i => i.LineTotal);
                _context.Entry(order).State = EntityState.Modified;
            }

            await _context.SaveChangesAsync();
            return true;
        }
    }
}
