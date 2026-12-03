using BillingManagementSystem.Application.Dtos.DeliveryItemNote;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class DeliveryItemNoteService : IDeliveryItemNoteService
    {
        private readonly IDeliveryItemNoteRepository _repository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _context;

        public DeliveryItemNoteService(IDeliveryItemNoteRepository repository, ITenantService tenantService, ApplicationDbContext context)
        {
            _repository = repository;
            _tenantService = tenantService;
            _context = context;
        }

        public async Task<DeliveryItemNoteDto> CreateAsync(CreateDeliveryItemNoteDto dto)
        {
            var dinNumber = await GenerateDINNumberAsync();

            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
            if (!branchId.HasValue)
                throw new Exception("BranchId is required. Please specify which branch this note belongs to.");

            var entity = new DeliveryItemNote
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = branchId,
                DINNumber = dinNumber,
                Date = dto.Date,
                Reason = dto.Reason,
                Reference = dto.Reference,
                LedgerId = dto.LedgerId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Items = new List<DeliveryItemNoteItem>()
            };

            foreach (var itemDto in dto.Items)
            {
                var item = await _context.Items
                    .Include(i => i.Variants)
                    .FirstOrDefaultAsync(i => i.Id == itemDto.ItemId);

                if (item != null)
                {
                    decimal currentStock = DeductStock(item, itemDto.VariantId, itemDto.WastageQty, itemDto.Multiplier);
                    await _context.SaveChangesAsync();

                    entity.Items.Add(new DeliveryItemNoteItem
                    {
                        ItemId = itemDto.ItemId,
                        WastageQty = itemDto.WastageQty,
                        CurrentStock = currentStock,
                        VariantId = itemDto.VariantId,
                        Multiplier = itemDto.Multiplier
                    });
                }
            }

            await _repository.AddAsync(entity);
            return await GetByIdAsync(entity.Id) ?? throw new Exception("Failed to create delivery item note");
        }

        public async Task<IEnumerable<DeliveryItemNoteDto>> GetAllAsync()
        {
            var entities = await _repository.GetAllAsync();
            return entities.Select(MapToDto);
        }

        public async Task<DeliveryItemNoteDto?> GetByIdAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            return entity == null ? null : MapToDto(entity);
        }

        public async Task<DeliveryItemNoteDto> UpdateAsync(int id, CreateDeliveryItemNoteDto dto)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null)
                throw new Exception($"Delivery item note with id {id} not found");

            // Restore stock from old items
            foreach (var oldItem in entity.Items)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == oldItem.ItemId);
                if (item != null)
                    RestoreStock(item, oldItem.VariantId, oldItem.WastageQty, oldItem.Multiplier);
            }
            await _context.SaveChangesAsync();

            entity.Date = dto.Date;
            entity.Reason = dto.Reason;
            entity.Reference = dto.Reference;
            entity.LedgerId = dto.LedgerId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            entity.Items.Clear();

            foreach (var itemDto in dto.Items)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == itemDto.ItemId);
                if (item != null)
                {
                    decimal currentStock = DeductStock(item, itemDto.VariantId, itemDto.WastageQty, itemDto.Multiplier);
                    entity.Items.Add(new DeliveryItemNoteItem
                    {
                        ItemId = itemDto.ItemId,
                        WastageQty = itemDto.WastageQty,
                        CurrentStock = currentStock,
                        VariantId = itemDto.VariantId,
                        Multiplier = itemDto.Multiplier
                    });
                }
            }
            await _context.SaveChangesAsync();

            await _repository.UpdateAsync(entity);
            return await GetByIdAsync(entity.Id) ?? throw new Exception("Failed to update delivery item note");
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return false;

            foreach (var dinItem in entity.Items)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == dinItem.ItemId);
                if (item != null)
                    RestoreStock(item, dinItem.VariantId, dinItem.WastageQty, dinItem.Multiplier);
            }
            await _context.SaveChangesAsync();

            await _repository.DeleteAsync(entity);
            return true;
        }

        public async Task<string> GenerateDINNumberAsync()
        {
            var allNotes = await _repository.GetAllAsync();
            int max = 0;
            foreach (var note in allNotes)
            {
                if (note.DINNumber.StartsWith("DIN") && note.DINNumber.Length > 3)
                {
                    if (int.TryParse(note.DINNumber.Substring(3), out int num) && num > max)
                        max = num;
                }
            }
            return $"DIN{(max + 1).ToString().PadLeft(2, '0')}";
        }

        public async Task<IEnumerable<DeliveryItemNoteReportDto>> GetReportAsync(DateTime? startDate, DateTime? endDate, int? ledgerId)
        {
            var entities = await _repository.GetAllAsync();

            IEnumerable<DeliveryItemNote> filtered = entities;
            if (startDate.HasValue)
                filtered = filtered.Where(x => x.Date.Date >= startDate.Value.Date);
            if (endDate.HasValue)
                filtered = filtered.Where(x => x.Date.Date <= endDate.Value.Date);
            if (ledgerId.HasValue)
                filtered = filtered.Where(x => x.LedgerId == ledgerId.Value);

            return filtered.OrderByDescending(x => x.Date).Select(entity => new DeliveryItemNoteReportDto
            {
                Id = entity.Id,
                DINNumber = entity.DINNumber,
                Date = entity.Date,
                Reason = entity.Reason,
                Reference = entity.Reference,
                LedgerId = entity.LedgerId,
                LedgerTitle = entity.Ledger?.Title,
                BranchId = entity.BranchId,
                BranchName = entity.Branch?.BranchName,
                CreatedAt = entity.CreatedAt,
                Items = entity.Items.Select(i => new DeliveryItemNoteItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    ImageUrl = i.Item?.ImageUrl,
                    Unit = i.Item?.Unit,
                    WastageQty = i.WastageQty,
                    CurrentStock = i.CurrentStock,
                    SalesRate = GetSalesRate(i),
                    TotalAmount = i.WastageQty * GetSalesRate(i),
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantId.HasValue ? i.Item?.Variants?.FirstOrDefault(v => v.Id == i.VariantId)?.Name : null
                }).ToList(),
                GrandTotal = entity.Items.Sum(i => i.WastageQty * GetSalesRate(i))
            }).ToList();
        }

        public async Task<IEnumerable<DeliveryItemNoteStockMovementDto>> GetStockMovementAsync(int itemId)
        {
            var entities = await _repository.GetAllAsync();

            return entities
                .SelectMany(n => n.Items
                    .Where(i => i.ItemId == itemId)
                    .Select(i => new DeliveryItemNoteStockMovementDto
                    {
                        Id = n.Id,
                        Date = n.Date,
                        DINNumber = n.DINNumber,
                        Reason = n.Reason,
                        ItemId = i.ItemId,
                        ItemName = i.Item?.ItemName ?? string.Empty,
                        Unit = i.Item?.Unit,
                        WastageQty = i.WastageQty,
                        StockAfter = i.CurrentStock,
                        LedgerId = n.LedgerId,
                        LedgerTitle = n.Ledger?.Title
                    }))
                .OrderByDescending(x => x.Date)
                .ToList();
        }

        private decimal GetSalesRate(DeliveryItemNoteItem i)
        {
            if (i.VariantId.HasValue && i.Item?.Variants != null)
            {
                var variant = i.Item.Variants.FirstOrDefault(v => v.Id == i.VariantId.Value);
                if (variant != null && variant.SaleRate.HasValue)
                    return variant.SaleRate.Value;
            }
            return i.Item?.SalesRate ?? 0;
        }

        // ── Helpers ──────────────────────────────────────────────────────────

        private decimal DeductStock(Item item, int? variantId, decimal qty, decimal multiplier)
        {
            if (item.HasVariants && variantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                {
                    item.Stock -= qty * multiplier;
                    return item.Stock;
                }
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                    if (variant != null) { variant.Stock -= qty; return variant.Stock; }
                }
            }
            else
            {
                item.Stock -= qty;
                return item.Stock;
            }
            return item.Stock;
        }

        private void RestoreStock(Item item, int? variantId, decimal qty, decimal multiplier)
        {
            if (item.HasVariants && variantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                    item.Stock += qty * multiplier;
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                    if (variant != null) variant.Stock += qty;
                }
            }
            else
            {
                item.Stock += qty;
            }
        }

        private DeliveryItemNoteDto MapToDto(DeliveryItemNote entity)
        {
            return new DeliveryItemNoteDto
            {
                Id = entity.Id,
                DINNumber = entity.DINNumber,
                Date = entity.Date,
                Reason = entity.Reason,
                Reference = entity.Reference,
                LedgerId = entity.LedgerId,
                LedgerTitle = entity.Ledger?.Title,
                BranchId = entity.BranchId,
                BranchName = entity.Branch?.BranchName,
                Items = entity.Items.Select(i => new DeliveryItemNoteItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    ImageUrl = i.Item?.ImageUrl,
                    Unit = i.Item?.Unit,
                    WastageQty = i.WastageQty,
                    CurrentStock = i.CurrentStock,
                    SalesRate = GetSalesRate(i),
                    TotalAmount = i.WastageQty * GetSalesRate(i),
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantId.HasValue ? i.Item?.Variants?.FirstOrDefault(v => v.Id == i.VariantId)?.Name : null
                }).ToList(),
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                GrandTotal = entity.Items.Sum(i => i.WastageQty * GetSalesRate(i))
            };
        }
    }
}
