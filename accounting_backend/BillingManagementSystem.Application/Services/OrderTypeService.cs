using BillingManagementSystem.Application.Dtos.OrderType;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class OrderTypeService(ApplicationDbContext context, ITenantService tenantService) : IOrderTypeService
    {
        private static readonly List<(string Name, int SortOrder)> DefaultOrderTypes = new()
        {
            ("Dine In", 1),
            ("Dine In AC", 2),
            ("Takeaway", 3),
            ("Delivery", 4),
            ("Quick Bill", 5)
        };

        public async Task<IEnumerable<OrderTypeDto>> GetAllAsync()
        {
            var storeId = tenantService.GetCurrentStoreId();

            // Always ensure default order types exist for this store
            await SeedDefaultOrderTypesAsync();

            var orderTypes = await context.OrderTypes
                .Where(o => o.StoreId == storeId)
                .OrderBy(o => o.SortOrder)
                .ThenBy(o => o.Name)
                .ToListAsync();

            return orderTypes.Select(o => new OrderTypeDto
            {
                Id = o.Id,
                Name = o.Name,
                IsActive = o.IsActive,
                SortOrder = o.SortOrder
            });
        }

        public async Task<OrderTypeDto?> GetByIdAsync(int id)
        {
            var storeId = tenantService.GetCurrentStoreId();

            var o = await context.OrderTypes
                .FirstOrDefaultAsync(o => o.Id == id && o.StoreId == storeId);

            if (o == null) return null;

            return new OrderTypeDto
            {
                Id = o.Id,
                Name = o.Name,
                IsActive = o.IsActive,
                SortOrder = o.SortOrder
            };
        }

        public async Task<OrderTypeDto> CreateAsync(CreateOrderTypeDto dto)
        {
            var storeId = tenantService.GetCurrentStoreId();

            // Check duplicate name
            var exists = await context.OrderTypes
                .AnyAsync(o => o.StoreId == storeId && o.Name.ToLower() == dto.Name.Trim().ToLower());

            if (exists)
                throw new InvalidOperationException($"Order type '{dto.Name}' already exists.");

            var entity = new OrderType
            {
                Name = dto.Name.Trim(),
                IsActive = dto.IsActive,
                SortOrder = dto.SortOrder,
                StoreId = storeId
            };

            context.OrderTypes.Add(entity);
            await context.SaveChangesAsync();

            return new OrderTypeDto
            {
                Id = entity.Id,
                Name = entity.Name,
                IsActive = entity.IsActive,
                SortOrder = entity.SortOrder
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateOrderTypeDto dto)
        {
            var storeId = tenantService.GetCurrentStoreId();

            var entity = await context.OrderTypes
                .FirstOrDefaultAsync(o => o.Id == id && o.StoreId == storeId);

            if (entity == null) return false;

            // Check duplicate name (excluding current)
            var duplicate = await context.OrderTypes
                .AnyAsync(o => o.StoreId == storeId && o.Id != id && o.Name.ToLower() == dto.Name.Trim().ToLower());

            if (duplicate)
                throw new InvalidOperationException($"Order type '{dto.Name}' already exists.");

            entity.Name = dto.Name.Trim();
            entity.IsActive = dto.IsActive;
            entity.SortOrder = dto.SortOrder;

            await context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var storeId = tenantService.GetCurrentStoreId();

            var entity = await context.OrderTypes
                .FirstOrDefaultAsync(o => o.Id == id && o.StoreId == storeId);

            if (entity == null) return false;

            context.OrderTypes.Remove(entity);
            await context.SaveChangesAsync();
            return true;
        }

        public async Task SeedDefaultOrderTypesAsync()
        {
            var storeId = tenantService.GetCurrentStoreId();

            var existingNames = await context.OrderTypes
                .Where(o => o.StoreId == storeId)
                .Select(o => o.Name.ToLower())
                .ToListAsync();

            var hasNew = false;
            foreach (var (name, sortOrder) in DefaultOrderTypes)
            {
                if (!existingNames.Contains(name.ToLower()))
                {
                    context.OrderTypes.Add(new OrderType
                    {
                        Name = name,
                        IsActive = true,
                        SortOrder = sortOrder,
                        StoreId = storeId
                    });
                    hasNew = true;
                }
            }

            if (hasNew)
                await context.SaveChangesAsync();
        }
    }
}
