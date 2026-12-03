using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure.Repositories
{
    public class CategoryRepository : ICategoryRepository
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public CategoryRepository(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<Category>> GetAllAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();

            var query = _context.Categories
                .FilterByTenant(_tenantService)
                .Include(c => c.Items);

            var categories = await query.ToListAsync();

            // Filter items by tenant - Admin (branchId = null) sees all branches, others see only their branch
            foreach (var category in categories)
            {
                if (category.Items != null && category.Items.Any())
                {
                    category.Items = category.Items
                        .Where(i => i.StoreId == storeId && 
                                  (!branchId.HasValue || i.BranchId == branchId.Value))
                        .ToList();
                }
            }

            return categories;
        }

        public async Task<Category?> GetByIdAsync(int id)
        {
            return await _context.Categories
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(c => c.Id == id);
        }

        public async Task<Category?> GetByNameAsync(string categoryName)
        {
            return await _context.Categories
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(c => c.CategoryName == categoryName);
        }

        public async Task AddAsync(Category category)
        {
            _context.Categories.Add(category);
            await _context.SaveChangesAsync();
        }

        public async Task UpdateAsync(Category category)
        {
            _context.Categories.Update(category);
            await _context.SaveChangesAsync();
        }

        public async Task<IEnumerable<(Category Category, int ItemCount)>> GetAllCategoriesWithCountAsync(int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            // Single query: get all categories with item counts via LEFT JOIN + GROUP BY
            var itemCountQuery = _context.Items
                .Where(i => i.StoreId == storeId && i.IsActive);

            if (branchId.HasValue)
                itemCountQuery = itemCountQuery.Where(i => i.BranchId == branchId.Value);

            var itemCounts = await itemCountQuery
                .GroupBy(i => i.CategoryId)
                .Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count);

            var categories = await _context.Categories
                .FilterByTenant(_tenantService)
                .ToListAsync();

            return categories.Select(c => (c, itemCounts.GetValueOrDefault(c.Id, 0)));
        }

        public async Task<(IEnumerable<Item> Items, int TotalCount)> GetItemsByCategoryAsync(int categoryId, int page, int pageSize, string? search = null, int? branchId = null, string? type = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var query = _context.Items
                .Include(i => i.Category)
                .Where(i => i.StoreId == storeId);

            // categoryId 0 means "All" — skip category filter
            if (categoryId != 0)
                query = query.Where(i => i.CategoryId == categoryId);

            if (branchId.HasValue)
                query = query.Where(i => i.BranchId == branchId.Value);

            // Apply type filter
            if (string.Equals(type, "rental", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => i.AlsoRental);
            }
            else if (string.Equals(type, "laundry", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(i => i.AlsoLaundry);
            }
            else if (string.Equals(type, "sale", StringComparison.OrdinalIgnoreCase))
            {
                var settings = await _context.GeneralSettings
                    .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == (branchId ?? 0));
                var rentalItemShowSale = settings?.RentalItemShowSale ?? false;
                if (!rentalItemShowSale)
                {
                    query = query.Where(i => !i.AlsoRental);
                }
            }

            // Apply search filter on item name, barcode, item code, or regional name
            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(i =>
                    i.ItemName.ToLower().Contains(searchLower) ||
                    (i.Barcode != null && i.Barcode.ToLower().Contains(searchLower)) ||
                    i.ItemCode.ToLower().Contains(searchLower) ||
                    (i.RegionalName != null && i.RegionalName.ToLower().Contains(searchLower))
                );
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(i => i.ItemName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<Item> Items, int TotalCount)> SearchItemsAsync(string search, int page, int pageSize, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var searchLower = search.ToLower();

            // Single query: search items + variant barcodes using subquery instead of two round trips
            var variantItemIdsQuery = _context.ItemVariants
                .Where(v => v.IsActive && v.Barcode != null && v.Barcode.ToLower().Contains(searchLower))
                .Select(v => v.ItemId);

            var additionalBarcodeItemIdsQuery = _context.AdditionalBarcodes
                .Where(ab => ab.Barcode.ToLower().Contains(searchLower))
                .Select(ab => ab.ItemId);

            var query = _context.Items
                .Include(i => i.Category)
                .Where(i => i.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(i => i.BranchId == branchId.Value);

            query = query.Where(i =>
                i.ItemName.ToLower().Contains(searchLower) ||
                (i.Barcode != null && i.Barcode.ToLower().Contains(searchLower)) ||
                i.ItemCode.ToLower().Contains(searchLower) ||
                (i.RegionalName != null && i.RegionalName.ToLower().Contains(searchLower)) ||
                variantItemIdsQuery.Contains(i.Id) ||
                additionalBarcodeItemIdsQuery.Contains(i.Id)
            );

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(i => i.Barcode != null && i.Barcode.ToLower() == searchLower ? 0 :
                              _context.AdditionalBarcodes.Any(ab => ab.ItemId == i.Id && ab.Barcode.ToLower() == searchLower) ? 0 : 1)
                .ThenBy(i => i.ItemName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<Item> Items, int TotalCount)> GetAllItemsAsync(int page, int pageSize, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var query = _context.Items
                .Include(i => i.Category)
                .Where(i => i.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(i => i.BranchId == branchId.Value);

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(i => i.ItemName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task DeleteAsync(int id)
        {
            var entity = await GetByIdAsync(id);
            if (entity != null)
            {
                _context.Categories.Remove(entity);
                await _context.SaveChangesAsync();
            }
        }

        // ============================================
        // KOT-SPECIFIC METHODS (ItemClass == General only)
        // ============================================

        public async Task<IEnumerable<(Category Category, int ItemCount)>> GetKotCategoriesWithCountAsync(int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var itemCountQuery = _context.Items
                .Where(i => i.StoreId == storeId && i.IsActive && i.ItemClass == Domain.Enums.ItemClass.General);

            if (branchId.HasValue)
                itemCountQuery = itemCountQuery.Where(i => i.BranchId == branchId.Value);

            var itemCounts = await itemCountQuery
                .GroupBy(i => i.CategoryId)
                .Select(g => new { CategoryId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.CategoryId, x => x.Count);

            var categories = await _context.Categories
                .FilterByTenant(_tenantService)
                .ToListAsync();

            return categories
                .Where(c => itemCounts.ContainsKey(c.Id)) // Only categories that have General items
                .Select(c => (c, itemCounts.GetValueOrDefault(c.Id, 0)));
        }

        public async Task<(IEnumerable<Item> Items, int TotalCount)> GetKotItemsByCategoryAsync(int categoryId, int page, int pageSize, string? search = null, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var query = _context.Items
                .Include(i => i.Category)
                .Where(i => i.StoreId == storeId && i.IsActive && i.ItemClass == Domain.Enums.ItemClass.General);

            if (categoryId != 0)
                query = query.Where(i => i.CategoryId == categoryId);

            if (branchId.HasValue)
                query = query.Where(i => i.BranchId == branchId.Value);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var searchLower = search.ToLower();
                query = query.Where(i =>
                    i.ItemName.ToLower().Contains(searchLower) ||
                    (i.Barcode != null && i.Barcode.ToLower().Contains(searchLower)) ||
                    i.ItemCode.ToLower().Contains(searchLower) ||
                    (i.RegionalName != null && i.RegionalName.ToLower().Contains(searchLower))
                );
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(i => i.ItemName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<Item> Items, int TotalCount)> SearchKotItemsAsync(string search, int page, int pageSize, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var searchLower = search.ToLower();

            var variantItemIdsQuery = _context.ItemVariants
                .Where(v => v.IsActive && v.Barcode != null && v.Barcode.ToLower().Contains(searchLower))
                .Select(v => v.ItemId);

            var query = _context.Items
                .Include(i => i.Category)
                .Where(i => i.StoreId == storeId && i.IsActive && i.ItemClass == Domain.Enums.ItemClass.General);

            if (branchId.HasValue)
                query = query.Where(i => i.BranchId == branchId.Value);

            query = query.Where(i =>
                i.ItemName.ToLower().Contains(searchLower) ||
                (i.Barcode != null && i.Barcode.ToLower().Contains(searchLower)) ||
                i.ItemCode.ToLower().Contains(searchLower) ||
                (i.RegionalName != null && i.RegionalName.ToLower().Contains(searchLower)) ||
                variantItemIdsQuery.Contains(i.Id)
            );

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(i => i.Barcode != null && i.Barcode.ToLower() == searchLower ? 0 : 1)
                .ThenBy(i => i.ItemName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<(IEnumerable<Item> Items, int TotalCount)> GetAllKotItemsAsync(int page, int pageSize, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var query = _context.Items
                .Include(i => i.Category)
                .Where(i => i.StoreId == storeId && i.IsActive && i.ItemClass == Domain.Enums.ItemClass.General);

            if (branchId.HasValue)
                query = query.Where(i => i.BranchId == branchId.Value);

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderBy(i => i.ItemName)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }
    }
}
