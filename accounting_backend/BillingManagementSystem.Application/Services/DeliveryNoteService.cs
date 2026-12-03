using BillingManagementSystem.Application.Dtos.DeliveryNote;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Repositories;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services
{
    public class DeliveryNoteService
    {
        private readonly DeliveryNoteRepository _repository;
        private readonly IItemService _itemService;
        private readonly ITenantService _tenantService;

        public DeliveryNoteService(DeliveryNoteRepository repository, IItemService itemService, ITenantService tenantService)
        {
            _repository = repository;
            _itemService = itemService;
            _tenantService = tenantService;
        }

        private async Task<string> GenerateDeliveryNoteIDAsync()
        {
            var allNotes = await _repository.GetAllAsync();
            var maxId = allNotes.Count > 0 ? allNotes.Count : 0;
            var nextId = maxId + 1;
            return $"DN{nextId:D2}";
        }

        public async Task<DeliveryNote> CreateAsync(CreateDeliveryNoteDto dto)
        {
            var deliveryNoteID = await GenerateDeliveryNoteIDAsync();
            
            // Determine BranchId: use provided value or fallback to user's branch
            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
            if (!branchId.HasValue)
                throw new Exception("BranchId is required. Please specify which branch this delivery note belongs to.");
            
            var note = new DeliveryNote
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = branchId,
                DeliveryNoteID = deliveryNoteID,
                CustomerId = dto.CustomerId,
                Date = dto.Date,
                Remarks = dto.Remarks,
                Items = dto.Items.Select(i => new DeliveryNoteItem
                {
                    ItemId = i.ItemId,
                    Quantity = i.Quantity,
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier
                }).ToList()
            };

            // Decrease stock for each item with variant support
            foreach (var item in note.Items)
            {
                await _itemService.DecreaseStockAsync(item.ItemId, item.Quantity, item.VariantId, item.Multiplier);
            }

            return await _repository.AddAsync(note);
        }

        public async Task<List<DeliveryNoteResponseDto>> GetAllAsync()
        {
            var notes = await _repository.GetAllAsync();
            return notes.Select(n => new DeliveryNoteResponseDto
            {
                Id = n.Id,
                CustomerId = n.CustomerId,
                CustomerName = n.Customer?.Name ?? "",
                DeliveryNoteID = n.DeliveryNoteID,
                Date = n.Date,
                Remarks = n.Remarks,
                Items = n.Items.Select(i => new DeliveryNoteItemResponseDto
                {
                    Id = i.Id,
                    DeliveryNoteId = i.DeliveryNoteId,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName ?? "",
                    ImageUrl = i.Item?.ImageUrl ?? "",
                    Quantity = i.Quantity,
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantId.HasValue ? i.Item?.Variants?.FirstOrDefault(v => v.Id == i.VariantId)?.Name : null
                }).ToList()
            }).ToList();
        }

        public async Task<DeliveryNoteResponseDto?> GetByIdAsync(int id)
        {
            var note = await _repository.GetByIdAsync(id);
            if (note == null) return null;

            return new DeliveryNoteResponseDto
            {
                Id = note.Id,
                CustomerId = note.CustomerId,
                CustomerName = note.Customer?.Name ?? "",
                DeliveryNoteID = note.DeliveryNoteID,
                Date = note.Date,
                Remarks = note.Remarks,
                Items = note.Items.Select(i => new DeliveryNoteItemResponseDto
                {
                    Id = i.Id,
                    DeliveryNoteId = i.DeliveryNoteId,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName ?? "",
                    ImageUrl = i.Item?.ImageUrl ?? "",
                    Quantity = i.Quantity,
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantId.HasValue ? i.Item?.Variants?.FirstOrDefault(v => v.Id == i.VariantId)?.Name : null
                }).ToList()
            };
        }

        public async Task<bool> UpdateAsync(int id, CreateDeliveryNoteDto dto)
        {
            var existingNote = await _repository.GetByIdAsync(id);
            if (existingNote == null) return false;

            // Restore stock for old items with variant support
            foreach (var oldItem in existingNote.Items)
            {
                await _itemService.IncreaseStockAsync(oldItem.ItemId, oldItem.Quantity, oldItem.VariantId, oldItem.Multiplier);
            }

            // Update note properties
            existingNote.CustomerId = dto.CustomerId;
            existingNote.Date = dto.Date;
            existingNote.Remarks = dto.Remarks;

            // Remove old items and add new items
            existingNote.Items.Clear();
            existingNote.Items = dto.Items.Select(i => new DeliveryNoteItem
            {
                DeliveryNoteId = id,
                ItemId = i.ItemId,
                Quantity = i.Quantity,
                VariantId = i.VariantId,
                Multiplier = i.Multiplier
            }).ToList();

            // Decrease stock for new items with variant support
            foreach (var item in dto.Items)
            {
                await _itemService.DecreaseStockAsync(item.ItemId, item.Quantity, item.VariantId, item.Multiplier);
            }

            return await _repository.UpdateAsync(existingNote);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existingNote = await _repository.GetByIdAsync(id);
            if (existingNote == null) return false;

            // Restore stock for all items with variant support
            foreach (var item in existingNote.Items)
            {
                await _itemService.IncreaseStockAsync(item.ItemId, item.Quantity, item.VariantId, item.Multiplier);
            }

            return await _repository.DeleteAsync(id);
        }
    }
}