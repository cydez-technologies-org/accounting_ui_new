using BillingManagementSystem.Application.Dtos.ReceiptNote;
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
    public class ReceiptNoteService : IReceiptNoteService
    {
        private readonly IReceiptNoteRepository _repository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _context;

        public ReceiptNoteService(IReceiptNoteRepository repository, ITenantService tenantService, ApplicationDbContext context)
        {
            _repository = repository;
            _tenantService = tenantService;
            _context = context;
        }

        public async Task<ReceiptNoteDto> CreateAsync(CreateReceiptNoteDto dto)
        {
            var rnNumber = await GenerateRNNumberAsync();

            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
            if (!branchId.HasValue)
                throw new Exception("BranchId is required. Please specify which branch this receipt note belongs to.");

            var entity = new ReceiptNote
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = branchId,
                RNNumber = rnNumber,
                Date = dto.Date,
                Reason = dto.Reason,
                Reference = dto.Reference,
                LedgerId = dto.LedgerId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Items = new List<ReceiptNoteItem>()
            };

            foreach (var itemDto in dto.Items)
            {
                var item = await _context.Items
                    .Include(i => i.Variants)
                    .FirstOrDefaultAsync(i => i.Id == itemDto.ItemId);

                if (item != null)
                {
                    decimal currentStock = AddStock(item, itemDto.VariantId, itemDto.ReceiptQty, itemDto.Multiplier);
                    await _context.SaveChangesAsync();

                    entity.Items.Add(new ReceiptNoteItem
                    {
                        ItemId = itemDto.ItemId,
                        ReceiptQty = itemDto.ReceiptQty,
                        CurrentStock = currentStock,
                        VariantId = itemDto.VariantId,
                        Multiplier = itemDto.Multiplier
                    });
                }
            }

            await _repository.AddAsync(entity);
            return await GetByIdAsync(entity.Id) ?? throw new Exception("Failed to create receipt note");
        }

        public async Task<IEnumerable<ReceiptNoteDto>> GetAllAsync()
        {
            var entities = await _repository.GetAllAsync();
            return entities.Select(MapToDto);
        }

        public async Task<ReceiptNoteDto?> GetByIdAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            return entity == null ? null : MapToDto(entity);
        }

        public async Task<ReceiptNoteDto> UpdateAsync(int id, CreateReceiptNoteDto dto)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null)
                throw new Exception($"Receipt note with id {id} not found");

            foreach (var oldItem in entity.Items)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == oldItem.ItemId);
                if (item != null)
                    RestoreStock(item, oldItem.VariantId, oldItem.ReceiptQty, oldItem.Multiplier);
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
                    decimal currentStock = AddStock(item, itemDto.VariantId, itemDto.ReceiptQty, itemDto.Multiplier);
                    entity.Items.Add(new ReceiptNoteItem
                    {
                        ItemId = itemDto.ItemId,
                        ReceiptQty = itemDto.ReceiptQty,
                        CurrentStock = currentStock,
                        VariantId = itemDto.VariantId,
                        Multiplier = itemDto.Multiplier
                    });
                }
            }
            await _context.SaveChangesAsync();

            await _repository.UpdateAsync(entity);
            return await GetByIdAsync(entity.Id) ?? throw new Exception("Failed to update receipt note");
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return false;

            foreach (var rnItem in entity.Items)
            {
                var item = await _context.Items.Include(i => i.Variants).FirstOrDefaultAsync(i => i.Id == rnItem.ItemId);
                if (item != null)
                    RestoreStock(item, rnItem.VariantId, rnItem.ReceiptQty, rnItem.Multiplier);
            }
            await _context.SaveChangesAsync();

            await _repository.DeleteAsync(entity);
            return true;
        }

        public async Task<string> GenerateRNNumberAsync()
        {
            var allNotes = await _repository.GetAllAsync();
            int max = 0;
            foreach (var note in allNotes)
            {
                if (note.RNNumber.StartsWith("RN") && note.RNNumber.Length > 2)
                {
                    if (int.TryParse(note.RNNumber.Substring(2), out int num) && num > max)
                        max = num;
                }
            }
            return $"RN{(max + 1).ToString().PadLeft(2, '0')}";
        }

        public async Task<IEnumerable<ReceiptNoteReportDto>> GetReportAsync(DateTime? startDate, DateTime? endDate, int? ledgerId)
        {
            var entities = await _repository.GetAllAsync();

            IEnumerable<ReceiptNote> filtered = entities;
            if (startDate.HasValue)
                filtered = filtered.Where(x => x.Date.Date >= startDate.Value.Date);
            if (endDate.HasValue)
                filtered = filtered.Where(x => x.Date.Date <= endDate.Value.Date);
            if (ledgerId.HasValue)
                filtered = filtered.Where(x => x.LedgerId == ledgerId.Value);

            return filtered.OrderByDescending(x => x.Date).Select(entity => new ReceiptNoteReportDto
            {
                Id = entity.Id,
                RNNumber = entity.RNNumber,
                Date = entity.Date,
                Reason = entity.Reason,
                Reference = entity.Reference,
                LedgerId = entity.LedgerId,
                LedgerTitle = entity.Ledger?.Title,
                BranchId = entity.BranchId,
                BranchName = entity.Branch?.BranchName,
                CreatedAt = entity.CreatedAt,
                Items = entity.Items.Select(i => new ReceiptNoteItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    ImageUrl = i.Item?.ImageUrl,
                    Unit = i.Item?.Unit,
                    ReceiptQty = i.ReceiptQty,
                    CurrentStock = i.CurrentStock,
                    SalesRate = GetSalesRate(i),
                    TotalAmount = i.ReceiptQty * GetSalesRate(i),
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantId.HasValue ? i.Item?.Variants?.FirstOrDefault(v => v.Id == i.VariantId)?.Name : null
                }).ToList(),
                GrandTotal = entity.Items.Sum(i => i.ReceiptQty * GetSalesRate(i))
            }).ToList();
        }

        public async Task<IEnumerable<ReceiptNoteStockMovementDto>> GetStockMovementAsync(int itemId)
        {
            var entities = await _repository.GetAllAsync();

            return entities
                .SelectMany(n => n.Items
                    .Where(i => i.ItemId == itemId)
                    .Select(i => new ReceiptNoteStockMovementDto
                    {
                        Id = n.Id,
                        Date = n.Date,
                        RNNumber = n.RNNumber,
                        Reason = n.Reason,
                        ItemId = i.ItemId,
                        ItemName = i.Item?.ItemName ?? string.Empty,
                        Unit = i.Item?.Unit,
                        ReceiptQty = i.ReceiptQty,
                        StockAfter = i.CurrentStock,
                        LedgerId = n.LedgerId,
                        LedgerTitle = n.Ledger?.Title
                    }))
                .OrderByDescending(x => x.Date)
                .ToList();
        }

        private decimal GetSalesRate(ReceiptNoteItem i)
        {
            if (i.VariantId.HasValue && i.Item?.Variants != null)
            {
                var variant = i.Item.Variants.FirstOrDefault(v => v.Id == i.VariantId.Value);
                if (variant != null && variant.SaleRate.HasValue)
                    return variant.SaleRate.Value;
            }
            return i.Item?.SalesRate ?? 0;
        }

        private decimal AddStock(Item item, int? variantId, decimal qty, decimal multiplier)
        {
            if (item.HasVariants && variantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                {
                    item.Stock += qty * multiplier;
                    return item.Stock;
                }
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                    if (variant != null) { variant.Stock += qty; return variant.Stock; }
                }
            }
            else
            {
                item.Stock += qty;
                return item.Stock;
            }
            return item.Stock;
        }

        private void RestoreStock(Item item, int? variantId, decimal qty, decimal multiplier)
        {
            if (item.HasVariants && variantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                    item.Stock -= qty * multiplier;
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variant = item.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                    if (variant != null) variant.Stock -= qty;
                }
            }
            else
            {
                item.Stock -= qty;
            }
        }

        private ReceiptNoteDto MapToDto(ReceiptNote entity)
        {
            return new ReceiptNoteDto
            {
                Id = entity.Id,
                RNNumber = entity.RNNumber,
                Date = entity.Date,
                Reason = entity.Reason,
                Reference = entity.Reference,
                LedgerId = entity.LedgerId,
                LedgerTitle = entity.Ledger?.Title,
                BranchId = entity.BranchId,
                BranchName = entity.Branch?.BranchName,
                Items = entity.Items.Select(i => new ReceiptNoteItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    ImageUrl = i.Item?.ImageUrl,
                    Unit = i.Item?.Unit,
                    ReceiptQty = i.ReceiptQty,
                    CurrentStock = i.CurrentStock,
                    SalesRate = GetSalesRate(i),
                    TotalAmount = i.ReceiptQty * GetSalesRate(i),
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantId.HasValue ? i.Item?.Variants?.FirstOrDefault(v => v.Id == i.VariantId)?.Name : null
                }).ToList(),
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt,
                GrandTotal = entity.Items.Sum(i => i.ReceiptQty * GetSalesRate(i))
            };
        }
    }
}