using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class ItemRepository : IItemRepository

    {
        private readonly ApplicationDbContext context;
        private readonly ITenantService _tenantService;

        public ItemRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            this.context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<Item>> GetAllAsync()
        {
            return await context.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Manufacturer)
                .Include(i => i.Variants)
                .Include(i => i.AdditionalBarcodes)
                .OrderByDescending(i => i.Id)
                .ToListAsync();
        }

        public async Task<(IEnumerable<Item> Items, int TotalCount)> GetAllPagedAsync(int page, int pageSize, string? search = null, int? branchId = null, int? categoryId = null, int? itemClass = null)
        {
            var query = context.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Manufacturer)
                .Include(i => i.Variants)
                .Include(i => i.AdditionalBarcodes)
                .AsQueryable();

            if (branchId.HasValue)
            {
                query = query.Where(i => i.BranchId == branchId.Value);
            }

            if (categoryId.HasValue)
            {
                query = query.Where(i => i.CategoryId == categoryId.Value);
            }

            if (itemClass.HasValue)
            {
                var cls = (BillingManagementSystem.Domain.Enums.ItemClass)itemClass.Value;
                query = query.Where(i => i.ItemClass == cls);
            }

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim().ToLower();
                query = query.Where(i =>
                    i.ItemName.ToLower().Contains(term) ||
                    i.ItemCode.ToLower().Contains(term) ||
                    (i.Barcode != null && i.Barcode.ToLower().Contains(term)) ||
                    (i.AdditionalBarcodes != null && i.AdditionalBarcodes.Any(ab => ab.Barcode.ToLower().Contains(term))) ||
                    (i.HSNCode != null && i.HSNCode.ToLower().Contains(term)) ||
                    (i.RegionalName != null && i.RegionalName.ToLower().Contains(term)) ||
                    (i.Category != null && i.Category.CategoryName.ToLower().Contains(term)) ||
                    (i.Manufacturer != null && i.Manufacturer.Name.ToLower().Contains(term))
                );
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(i => i.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<Item?> GetByIdAsync(int id)
        {
            return await context.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Manufacturer)
                .Include(i => i.Variants)
                .Include(i => i.AdditionalBarcodes)
                .FirstOrDefaultAsync(i => i.Id == id);
        }

        public async Task<IEnumerable<Item>> GetByCategoryIdAsync(int categoryId)
        {
            return await context.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Manufacturer)
                .Include(i => i.Variants)
                .Include(i => i.AdditionalBarcodes)
                .Where(i => i.CategoryId == categoryId)
                .ToListAsync();
        }

        public async Task<IEnumerable<Item>> GetByBranchIdAsync(int branchId)
        {
            return await context.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Manufacturer)
                .Include(i => i.Variants)
                .Include(i => i.AdditionalBarcodes)
                .Where(i => i.BranchId == branchId)
                .ToListAsync();
        }

        public async Task<Item?> GetByCodeAsync(string code)
        {
            return await context.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Category)
                .Include(i => i.Manufacturer)
                .FirstOrDefaultAsync(i => i.ItemCode == code);
        }

        public async Task<Item?> GetByBarcodeAsync(string barcode)
        {
            var item = await context.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.AdditionalBarcodes)
                .FirstOrDefaultAsync(i => i.Barcode == barcode);
            if (item != null) return item;

            // Search additional barcodes
            var additional = await context.AdditionalBarcodes
                .Include(ab => ab.Item)
                .FirstOrDefaultAsync(ab => ab.Barcode == barcode && ab.StoreId == _tenantService.GetCurrentStoreId());
            return additional?.Item;
        }

        public async Task<bool> ExistsByNameAsync(string itemName)
        {
            var normalizedName = itemName.Trim().ToLower();
            return await context.Items
                .FilterByTenant(_tenantService)
                .AnyAsync(i => i.ItemName.Trim().ToLower() == normalizedName);
        }

        public async Task<bool> ExistsByNameInBranchAsync(string itemName, int branchId)
        {
            var normalizedName = itemName.Trim().ToLower();
            return await context.Items
                .FilterByTenant(_tenantService)
                .AnyAsync(i => i.ItemName.Trim().ToLower() == normalizedName && i.BranchId == branchId);
        }

        public async Task<bool> ExistsByNameExcludingIdAsync(string itemName, int excludeId)
        {
            var normalizedName = itemName.Trim().ToLower();
            return await context.Items
                .FilterByTenant(_tenantService)
                .AnyAsync(i => i.ItemName.Trim().ToLower() == normalizedName && i.Id != excludeId);
        }

        public async Task<bool> ExistsByNameInBranchExcludingIdAsync(string itemName, int? branchId, int excludeId)
        {
            var normalizedName = itemName.Trim().ToLower();
            return await context.Items
                .FilterByTenant(_tenantService)
                .AnyAsync(i => i.ItemName.Trim().ToLower() == normalizedName 
                    && i.BranchId == branchId 
                    && i.Id != excludeId);
        }

        public async Task<bool> ExistsByBarcodeInBranchExcludingIdAsync(string barcode, int? branchId, int excludeId)
        {
            var normalizedBarcode = barcode.Trim().ToLower();
            return await context.Items
                .FilterByTenant(_tenantService)
                .AnyAsync(i => i.Barcode != null 
                    && i.Barcode.Trim().ToLower() == normalizedBarcode 
                    && i.BranchId == branchId 
                    && i.Id != excludeId);
        }

        public async Task<bool> ExistsByCodeInBranchExcludingIdAsync(string itemCode, int? branchId, int excludeId)
        {
            var normalizedCode = itemCode.Trim().ToLower();
            return await context.Items
                .FilterByTenant(_tenantService)
                .AnyAsync(i => i.ItemCode != null 
                    && i.ItemCode.Trim().ToLower() == normalizedCode 
                    && i.BranchId == branchId 
                    && i.Id != excludeId);
        }

        public async Task AddAsync(Item item)
        {
            context.Items.Add(item);
            await context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Item item)
        {
            context.Items.Update(item);
            await context.SaveChangesAsync();
        }

        public async Task DeleteAsync(int id)
        {
            var entity = await GetByIdAsync(id);
            if (entity != null)
            {
                context.Items.Remove(entity);
                await context.SaveChangesAsync();
            }
        }
    }
}
