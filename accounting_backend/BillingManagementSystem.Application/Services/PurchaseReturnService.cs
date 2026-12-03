using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.PurchaseReturn;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class PurchaseReturnService(
        IPurchaseReturnRepository purchaseReturnRepository,
        IPurchaseRepository purchaseRepository,
        IVendorRepository vendorRepository,
        IItemRepository itemRepository,
        IBranchRepository branchRepository,
        ITenantService tenantService,
        ApplicationDbContext db) : IPurchaseReturnService
    {
        // Account group names for ledger lookup
        private const string PURCHASE_RETURN_ACCOUNT_GROUP = "Purchase Return";
        private const string CASH_ACCOUNT_GROUP = "Cash";
        private const string VENDOR_ACCOUNT_GROUP = "Vendor";

        public async Task<PurchaseReturnDto> CreateAsync(CreatePurchaseReturnDto dto)
        {
            // Validate branch exists
            var branch = await branchRepository.GetByIdAsync(dto.BranchId);
            if (branch == null)
                throw new ArgumentException("Branch not found", nameof(dto.BranchId));

            // Validate purchase exists
            var purchase = await purchaseRepository.GetByIdAsync(dto.PurchaseId);
            if (purchase == null)
                throw new ArgumentException("Purchase not found", nameof(dto.PurchaseId));

            // Validate vendor exists
            var vendor = await vendorRepository.GetByIdAsync(dto.VendorId);
            if (vendor == null)
                throw new ArgumentException("Vendor not found", nameof(dto.VendorId));

            // Auto-generate return number
            string returnNumber = await GenerateReturnNumberAsync();

            // Build return items with calculated values from purchase items
            var returnItems = new List<PurchaseReturnItem>();
            decimal calculatedSubTotal = 0;
            decimal calculatedTaxAmount = 0;

            foreach (var returnItem in dto.PurchaseReturnItems)
            {
                // Find the purchase item by PurchaseItemId (exact match) or fall back to ItemId
                PurchaseItem? purchaseItem;
                if (returnItem.PurchaseItemId.HasValue)
                {
                    purchaseItem = purchase.PurchaseItems
                        .FirstOrDefault(pi => pi.PurchaseItemId == returnItem.PurchaseItemId.Value);
                    if (purchaseItem == null)
                        throw new ArgumentException($"Purchase item {returnItem.PurchaseItemId} not found in purchase {dto.PurchaseId}");
                }
                else
                {
                    purchaseItem = purchase.PurchaseItems
                        .FirstOrDefault(pi => pi.ItemId == returnItem.ItemId);
                    if (purchaseItem == null)
                        throw new ArgumentException($"Item {returnItem.ItemId} not found in purchase {dto.PurchaseId}");
                }

                // Check if return quantity exceeds purchased quantity
                var existingReturns = await purchaseReturnRepository.GetByPurchaseIdAsync(dto.PurchaseId);
                var totalReturned = existingReturns
                    .SelectMany(pr => pr.PurchaseReturnItems)
                    .Where(pri => pri.PurchaseItemId == purchaseItem.PurchaseItemId)
                    .Sum(pri => pri.Quantity);

                if (totalReturned + returnItem.Quantity > purchaseItem.Quantity)
                    throw new ArgumentException($"Return quantity exceeds available quantity for item {returnItem.ItemId}");

                // Validate serial numbers if provided
                string? serialNumbersJson = null;
                if (returnItem.SerialNumbers != null && returnItem.SerialNumbers.Count > 0)
                {
                    if (string.IsNullOrEmpty(purchaseItem.SerialNumbersJson))
                        throw new ArgumentException($"Item {returnItem.ItemId} does not have serial numbers in the original purchase");

                    if (returnItem.SerialNumbers.Count != (int)returnItem.Quantity)
                        throw new ArgumentException($"Number of serial numbers ({returnItem.SerialNumbers.Count}) must match return quantity ({returnItem.Quantity}) for item {returnItem.ItemId}");

                    await ValidateSerialNumbersAsync(returnItem.SerialNumbers, purchaseItem, dto.PurchaseId);
                    serialNumbersJson = SerializeSerialNumbers(returnItem.SerialNumbers);
                }

                // Calculate values from purchase item - matching PurchaseService logic
                decimal grossAmount;
                if (purchaseItem.PurchaseTaxInclusive)
                {
                    // Tax Inclusive: extract base price from inclusive rate
                    var unitBasePrice = Math.Round(purchaseItem.Rate / (1 + purchaseItem.TaxPercent / 100m), 2);
                    grossAmount = Math.Round(unitBasePrice * returnItem.Quantity, 2);
                }
                else
                {
                    // Tax Exclusive: rate is already the base price
                    grossAmount = Math.Round(purchaseItem.Rate * returnItem.Quantity, 2);
                }

                decimal discountAmount = Math.Round((grossAmount * purchaseItem.DiscountPercent) / 100m, 2);
                decimal cost = Math.Round(grossAmount - discountAmount, 2);
                decimal itemTaxAmount = Math.Round((cost * purchaseItem.TaxPercent) / 100m, 2);
                decimal lineTotal = Math.Round(cost + itemTaxAmount, 2);

                calculatedSubTotal += cost;
                calculatedTaxAmount += itemTaxAmount;

                returnItems.Add(new PurchaseReturnItem
                {
                    PurchaseItemId = purchaseItem.PurchaseItemId,
                    ItemId = returnItem.ItemId,
                    Quantity = returnItem.Quantity,
                    Rate = purchaseItem.Rate,
                    TaxPercent = purchaseItem.TaxPercent,
                    TaxAmount = itemTaxAmount,
                    DiscountPercent = purchaseItem.DiscountPercent,
                    DiscountAmount = discountAmount,
                    LineTotal = lineTotal,
                    Reason = returnItem.Reason,
                    VariantId = purchaseItem.VariantId,
                    Multiplier = purchaseItem.Multiplier,
                    SerialNumbersJson = serialNumbersJson
                });
            }

            var purchaseReturn = new PurchaseReturn
            {
                StoreId = tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId,
                PurchaseId = dto.PurchaseId,
                ReturnNumber = returnNumber,
                ReturnDate = dto.ReturnDate,
                VendorId = dto.VendorId,
                SubTotal = calculatedSubTotal,
                TaxAmount = calculatedTaxAmount,
                GrandTotal = calculatedSubTotal + calculatedTaxAmount,
                Reason = dto.Reason,
                Remarks = dto.Remarks,
                PaymentType = dto.PaymentType,
                // A return's tax type must match the source purchase; fall back to the supplied value.
                TaxType = !string.IsNullOrWhiteSpace(purchase.TaxType) ? purchase.TaxType : dto.TaxType,
                CreatedDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                PurchaseReturnItems = returnItems
            };

            var returnId = await purchaseReturnRepository.AddAsync(purchaseReturn);

            // Update item stock (reduce stock for returned items) and deduct from FIFO batches
            var totalReturnedQuantity = 0m;
            foreach (var returnItem in dto.PurchaseReturnItems)
            {
                // Find the original purchase item to get variant info
                var purchaseItem = purchase.PurchaseItems
                    .FirstOrDefault(pi => pi.ItemId == returnItem.ItemId);

                var item = await db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(tenantService)
                    .FirstOrDefaultAsync(i => i.Id == returnItem.ItemId);
                    
                if (item != null)
                {
                    // Handle variant stock deduction
                    ItemVariant? variant = null;
                    if (purchaseItem?.VariantId.HasValue == true && item.HasVariants && item.Variants != null)
                    {
                        variant = item.Variants.FirstOrDefault(v => v.Id == purchaseItem.VariantId.Value);
                    }

                    if (variant != null)
                    {
                        if (item.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            item.Stock -= returnItem.Quantity * (purchaseItem?.Multiplier ?? 1);
                        }
                        else if (item.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            variant.Stock -= returnItem.Quantity;
                        }
                    }
                    else
                    {
                        item.Stock -= returnItem.Quantity;
                    }
                    await itemRepository.UpdateAsync(item);
                    totalReturnedQuantity += returnItem.Quantity;

                    // Remove returned serial numbers from item's available serial numbers
                    if (returnItem.SerialNumbers != null && returnItem.SerialNumbers.Count > 0)
                    {
                        var itemSerials = DeserializeSerialNumbers(item.SerialNumbersJson) ?? new List<string>();
                        itemSerials.RemoveAll(s => returnItem.SerialNumbers.Contains(s, StringComparer.OrdinalIgnoreCase));
                        item.SerialNumbersJson = itemSerials.Count > 0 ? SerializeSerialNumbers(itemSerials) : null;
                        await itemRepository.UpdateAsync(item);
                    }

                    // Deduct from FIFO batches (newest first since we're returning purchased goods)
                    await DeductFifoBatchesForReturnAsync(
                        returnItem.ItemId, 
                        returnItem.Quantity, 
                        tenantService.GetCurrentStoreId(), 
                        dto.BranchId);
                }
            }

            // Update purchase header with returned quantity total
            purchase.ReturnedQuantityTotal += totalReturnedQuantity;
            await purchaseRepository.UpdateAsync(purchase);

            // Create journal entry for purchase return ledger posting
            await CreatePurchaseReturnJournalEntryAsync(purchaseReturn, vendor);

            var created = await purchaseReturnRepository.GetByIdAsync(returnId);
            if (created != null)
            {
                // Load PurchaseHeader separately
                created.PurchaseHeader = await purchaseRepository.GetByIdAsync(created.PurchaseId);
                var branchDto = dto.BranchId > 0 ? await branchRepository.GetByIdAsync(dto.BranchId) : null;
                return MapToDto(created, branchDto);
            }
            return MapToDto(created!);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await purchaseReturnRepository.GetByIdAsync(id);
            if (existing == null) return false;

            // Reverse stock adjustments and restore FIFO batches
            var totalReturnedQuantity = 0m;
            foreach (var returnItem in existing.PurchaseReturnItems)
            {
                var item = await db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(tenantService)
                    .FirstOrDefaultAsync(i => i.Id == returnItem.ItemId);
                    
                if (item != null)
                {
                    // Handle variant stock restoration
                    ItemVariant? variant = null;
                    if (returnItem.VariantId.HasValue && item.HasVariants && item.Variants != null)
                    {
                        variant = item.Variants.FirstOrDefault(v => v.Id == returnItem.VariantId.Value);
                    }

                    if (variant != null)
                    {
                        if (item.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            item.Stock += returnItem.Quantity * returnItem.Multiplier;
                        }
                        else if (item.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            variant.Stock += returnItem.Quantity;
                        }
                    }
                    else
                    {
                        item.Stock += returnItem.Quantity;
                    }
                    await itemRepository.UpdateAsync(item);
                    totalReturnedQuantity += returnItem.Quantity;

                    // Restore serial numbers back to item's available serial numbers
                    var returnedSerials = DeserializeSerialNumbers(returnItem.SerialNumbersJson);
                    if (returnedSerials != null && returnedSerials.Count > 0)
                    {
                        var itemSerials = DeserializeSerialNumbers(item.SerialNumbersJson) ?? new List<string>();
                        itemSerials.AddRange(returnedSerials.Where(s => !itemSerials.Contains(s, StringComparer.OrdinalIgnoreCase)));
                        item.SerialNumbersJson = SerializeSerialNumbers(itemSerials);
                        await itemRepository.UpdateAsync(item);
                    }

                    // Restore FIFO batches (add back the quantity that was deducted)
                    await RestoreFifoBatchesForReturnDeleteAsync(
                        returnItem.ItemId, 
                        returnItem.Quantity,
                        returnItem.Rate,
                        tenantService.GetCurrentStoreId(), 
                        existing.BranchId ?? 0);
                }
            }

            // Reverse ReturnedQuantityTotal from purchase header
            var purchase = await purchaseRepository.GetByIdAsync(existing.PurchaseId);
            if (purchase != null)
            {
                purchase.ReturnedQuantityTotal -= totalReturnedQuantity;
                await purchaseRepository.UpdateAsync(purchase);
            }

            await purchaseReturnRepository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<PurchaseReturnDto>> GetAllAsync()
        {
            var returns = await purchaseReturnRepository.GetAllAsync();
            var result = new List<PurchaseReturnDto>();
            foreach (var purchaseReturn in returns)
            {
                purchaseReturn.PurchaseHeader = await purchaseRepository.GetByIdAsync(purchaseReturn.PurchaseId);
                var branch = purchaseReturn.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchaseReturn.BranchId.Value) : null;
                result.Add(MapToDto(purchaseReturn, branch));
            }
            return result;
        }

        public async Task<PaginatedResult<PurchaseReturnDto>> GetAllAsync(int page, int pageSize, string? search = null)
        {
            var (returns, totalCount) = await purchaseReturnRepository.GetAllAsync(page, pageSize, search);
            var dtos = new List<PurchaseReturnDto>();
            foreach (var purchaseReturn in returns)
            {
                purchaseReturn.PurchaseHeader = await purchaseRepository.GetByIdAsync(purchaseReturn.PurchaseId);
                var branch = purchaseReturn.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchaseReturn.BranchId.Value) : null;
                dtos.Add(MapToDto(purchaseReturn, branch));
            }

            return new PaginatedResult<PurchaseReturnDto>
            {
                Data = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<PaginatedResult<PurchaseReturnDto>> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? returnNumber = null, DateTime? returnDate = null)
        {
            var (returns, totalCount) = await purchaseReturnRepository.FilterAsync(page, pageSize, vendorId, branchId, returnNumber, returnDate);
            var dtos = new List<PurchaseReturnDto>();
            foreach (var purchaseReturn in returns)
            {
                purchaseReturn.PurchaseHeader = await purchaseRepository.GetByIdAsync(purchaseReturn.PurchaseId);
                var branch = purchaseReturn.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchaseReturn.BranchId.Value) : null;
                dtos.Add(MapToDto(purchaseReturn, branch));
            }

            return new PaginatedResult<PurchaseReturnDto>
            {
                Data = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<IEnumerable<PurchaseReturnDto>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            var returns = await purchaseReturnRepository.GetByDateRangeAsync(startDate, endDate);
            var result = new List<PurchaseReturnDto>();
            foreach (var purchaseReturn in returns)
            {
                var branch = purchaseReturn.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchaseReturn.BranchId.Value) : null;
                result.Add(MapToDto(purchaseReturn, branch));
            }
            return result;
        }

        public async Task<PurchaseReturnDto?> GetByIdAsync(int id)
        {
            var purchaseReturn = await purchaseReturnRepository.GetByIdAsync(id);
            if (purchaseReturn != null)
            {
                // Load PurchaseHeader separately
                purchaseReturn.PurchaseHeader = await purchaseRepository.GetByIdAsync(purchaseReturn.PurchaseId);
                var branch = purchaseReturn.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchaseReturn.BranchId.Value) : null;
                return MapToDto(purchaseReturn, branch);
            }
            return null;
        }

        public async Task<IEnumerable<PurchaseReturnDto>> GetByPurchaseIdAsync(int purchaseId)
        {
            var returns = await purchaseReturnRepository.GetByPurchaseIdAsync(purchaseId);
            var result = new List<PurchaseReturnDto>();
            foreach (var purchaseReturn in returns)
            {
                var branch = purchaseReturn.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchaseReturn.BranchId.Value) : null;
                result.Add(MapToDto(purchaseReturn, branch));
            }
            return result;
        }

        public async Task<PurchaseReturnDto?> GetByReturnNumberAsync(string returnNumber)
        {
            var purchaseReturn = await purchaseReturnRepository.GetByReturnNumberAsync(returnNumber);
            if (purchaseReturn == null) return null;
            
            var branch = purchaseReturn.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchaseReturn.BranchId.Value) : null;
            return MapToDto(purchaseReturn, branch);
        }

        public async Task<IEnumerable<PurchaseReturnDto>> GetByVendorIdAsync(int vendorId)
        {
            var returns = await purchaseReturnRepository.GetByVendorIdAsync(vendorId);
            var result = new List<PurchaseReturnDto>();
            foreach (var purchaseReturn in returns)
            {
                var branch = purchaseReturn.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchaseReturn.BranchId.Value) : null;
                result.Add(MapToDto(purchaseReturn, branch));
            }
            return result;
        }

        public async Task<bool> UpdateAsync(int id, UpdatePurchaseReturnDto dto)
        {
            var existing = await purchaseReturnRepository.GetByIdAsync(id);
            if (existing == null) return false;

            var vendor = await vendorRepository.GetByIdAsync(dto.VendorId);
            if (vendor == null)
                throw new ArgumentException("Vendor not found", nameof(dto.VendorId));

            var purchase = await purchaseRepository.GetByIdAsync(dto.PurchaseId);
            if (purchase == null)
                throw new ArgumentException("Purchase not found", nameof(dto.PurchaseId));

            // Reverse old stock adjustments (with variant support)
            foreach (var returnItem in existing.PurchaseReturnItems)
            {
                var item = await db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(tenantService)
                    .FirstOrDefaultAsync(i => i.Id == returnItem.ItemId);
                    
                if (item != null)
                {
                    // Handle variant stock restoration
                    ItemVariant? variant = null;
                    if (returnItem.VariantId.HasValue && item.HasVariants && item.Variants != null)
                    {
                        variant = item.Variants.FirstOrDefault(v => v.Id == returnItem.VariantId.Value);
                    }

                    if (variant != null)
                    {
                        if (item.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            item.Stock += returnItem.Quantity * returnItem.Multiplier;
                        }
                        else if (item.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            variant.Stock += returnItem.Quantity;
                        }
                    }
                    else
                    {
                        item.Stock += returnItem.Quantity;
                    }

                    // Restore old serial numbers back to item
                    var oldSerials = DeserializeSerialNumbers(returnItem.SerialNumbersJson);
                    if (oldSerials != null && oldSerials.Count > 0)
                    {
                        var itemSerials = DeserializeSerialNumbers(item.SerialNumbersJson) ?? new List<string>();
                        itemSerials.AddRange(oldSerials.Where(s => !itemSerials.Contains(s, StringComparer.OrdinalIgnoreCase)));
                        item.SerialNumbersJson = SerializeSerialNumbers(itemSerials);
                    }

                    await itemRepository.UpdateAsync(item);
                }
            }

            // Build return items with calculated values from purchase items
            var returnItems = new List<PurchaseReturnItem>();
            decimal calculatedSubTotal = 0;
            decimal calculatedTaxAmount = 0;

            foreach (var returnItem in dto.PurchaseReturnItems)
            {
                // Find the purchase item by ItemId
                var purchaseItem = purchase.PurchaseItems
                    .FirstOrDefault(pi => pi.ItemId == returnItem.ItemId);
                
                if (purchaseItem == null)
                    throw new ArgumentException($"Item {returnItem.ItemId} not found in purchase {dto.PurchaseId}");

                // Validate serial numbers if provided
                string? serialNumbersJson = null;
                if (returnItem.SerialNumbers != null && returnItem.SerialNumbers.Count > 0)
                {
                    if (string.IsNullOrEmpty(purchaseItem.SerialNumbersJson))
                        throw new ArgumentException($"Item {returnItem.ItemId} does not have serial numbers in the original purchase");

                    if (returnItem.SerialNumbers.Count != (int)returnItem.Quantity)
                        throw new ArgumentException($"Number of serial numbers ({returnItem.SerialNumbers.Count}) must match return quantity ({returnItem.Quantity}) for item {returnItem.ItemId}");

                    await ValidateSerialNumbersAsync(returnItem.SerialNumbers, purchaseItem, dto.PurchaseId, id);
                    serialNumbersJson = SerializeSerialNumbers(returnItem.SerialNumbers);
                }

                // Calculate values from purchase item - matching PurchaseService logic
                decimal grossAmount;
                if (purchaseItem.PurchaseTaxInclusive)
                {
                    var unitBasePrice = Math.Round(purchaseItem.Rate / (1 + purchaseItem.TaxPercent / 100m), 2);
                    grossAmount = Math.Round(unitBasePrice * returnItem.Quantity, 2);
                }
                else
                {
                    grossAmount = Math.Round(purchaseItem.Rate * returnItem.Quantity, 2);
                }

                decimal discountAmount = Math.Round((grossAmount * purchaseItem.DiscountPercent) / 100m, 2);
                decimal cost = Math.Round(grossAmount - discountAmount, 2);
                decimal itemTaxAmount = Math.Round((cost * purchaseItem.TaxPercent) / 100m, 2);
                decimal lineTotal = Math.Round(cost + itemTaxAmount, 2);

                calculatedSubTotal += cost;
                calculatedTaxAmount += itemTaxAmount;

                returnItems.Add(new PurchaseReturnItem
                {
                    PurchaseReturnId = id,
                    PurchaseItemId = purchaseItem.PurchaseItemId,
                    ItemId = returnItem.ItemId,
                    Quantity = returnItem.Quantity,
                    Rate = purchaseItem.Rate,
                    TaxPercent = purchaseItem.TaxPercent,
                    TaxAmount = itemTaxAmount,
                    DiscountPercent = purchaseItem.DiscountPercent,
                    DiscountAmount = discountAmount,
                    LineTotal = lineTotal,
                    Reason = returnItem.Reason,
                    VariantId = purchaseItem.VariantId,
                    Multiplier = purchaseItem.Multiplier,
                    SerialNumbersJson = serialNumbersJson
                });
            }

            // Update header
            existing.PurchaseId = dto.PurchaseId;
            existing.ReturnNumber = dto.ReturnNumber;
            existing.ReturnDate = dto.ReturnDate;
            existing.VendorId = dto.VendorId;
            existing.SubTotal = calculatedSubTotal;
            existing.TaxAmount = calculatedTaxAmount;
            existing.GrandTotal = calculatedSubTotal + calculatedTaxAmount;
            existing.Reason = dto.Reason;
            existing.Remarks = dto.Remarks;
            existing.PaymentType = dto.PaymentType;
            // A return's tax type must match the source purchase; fall back to the supplied value.
            existing.TaxType = !string.IsNullOrWhiteSpace(purchase.TaxType) ? purchase.TaxType : dto.TaxType;

            // Update items
            existing.PurchaseReturnItems.Clear();
            existing.PurchaseReturnItems = returnItems;

            await purchaseReturnRepository.UpdateAsync(existing);

            // Apply new stock adjustments (with variant support)
            foreach (var returnItem in dto.PurchaseReturnItems)
            {
                var purchaseItem = purchase.PurchaseItems
                    .FirstOrDefault(pi => pi.ItemId == returnItem.ItemId);
                    
                var item = await db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(tenantService)
                    .FirstOrDefaultAsync(i => i.Id == returnItem.ItemId);
                    
                if (item != null)
                {
                    // Handle variant stock deduction
                    ItemVariant? variant = null;
                    if (purchaseItem?.VariantId.HasValue == true && item.HasVariants && item.Variants != null)
                    {
                        variant = item.Variants.FirstOrDefault(v => v.Id == purchaseItem.VariantId.Value);
                    }

                    if (variant != null)
                    {
                        if (item.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            item.Stock -= returnItem.Quantity * (purchaseItem?.Multiplier ?? 1);
                        }
                        else if (item.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            variant.Stock -= returnItem.Quantity;
                        }
                    }
                    else
                    {
                        item.Stock -= returnItem.Quantity;
                    }

                    // Remove returned serial numbers from item's available serial numbers
                    if (returnItem.SerialNumbers != null && returnItem.SerialNumbers.Count > 0)
                    {
                        var itemSerials = DeserializeSerialNumbers(item.SerialNumbersJson) ?? new List<string>();
                        itemSerials.RemoveAll(s => returnItem.SerialNumbers.Contains(s, StringComparer.OrdinalIgnoreCase));
                        item.SerialNumbersJson = itemSerials.Count > 0 ? SerializeSerialNumbers(itemSerials) : null;
                    }

                    await itemRepository.UpdateAsync(item);
                }
            }

            return true;
        }

        public async Task<bool> DeleteItemAsync(int returnId, int itemId)
        {
            var purchaseReturn = await purchaseReturnRepository.GetByIdAsync(returnId);
            if (purchaseReturn == null) return false;

            var returnItem = purchaseReturn.PurchaseReturnItems
                .FirstOrDefault(pri => pri.PurchaseReturnItemId == itemId);
            
            if (returnItem == null) return false;

            // Check if this is the last item
            if (purchaseReturn.PurchaseReturnItems.Count <= 1)
                throw new ArgumentException("Cannot delete the last item. Delete the entire return instead.");

            // Reverse stock adjustment for this item (with variant support)
            var item = await db.Items
                .Include(i => i.Variants)
                .FilterByTenant(tenantService)
                .FirstOrDefaultAsync(i => i.Id == returnItem.ItemId);
                
            if (item != null)
            {
                // Handle variant stock restoration
                ItemVariant? variant = null;
                if (returnItem.VariantId.HasValue && item.HasVariants && item.Variants != null)
                {
                    variant = item.Variants.FirstOrDefault(v => v.Id == returnItem.VariantId.Value);
                }

                if (variant != null)
                {
                    if (item.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        item.Stock += returnItem.Quantity * returnItem.Multiplier;
                    }
                    else if (item.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        variant.Stock += returnItem.Quantity;
                    }
                }
                else
                {
                    item.Stock += returnItem.Quantity;
                }

                // Restore serial numbers back to item
                var returnedSerials = DeserializeSerialNumbers(returnItem.SerialNumbersJson);
                if (returnedSerials != null && returnedSerials.Count > 0)
                {
                    var itemSerials = DeserializeSerialNumbers(item.SerialNumbersJson) ?? new List<string>();
                    itemSerials.AddRange(returnedSerials.Where(s => !itemSerials.Contains(s, StringComparer.OrdinalIgnoreCase)));
                    item.SerialNumbersJson = SerializeSerialNumbers(itemSerials);
                }

                await itemRepository.UpdateAsync(item);
            }

            // Remove the item
            purchaseReturn.PurchaseReturnItems.Remove(returnItem);

            // Recalculate totals using stored values
            purchaseReturn.SubTotal = purchaseReturn.PurchaseReturnItems.Sum(pri => pri.LineTotal - pri.TaxAmount);
            purchaseReturn.TaxAmount = purchaseReturn.PurchaseReturnItems.Sum(pri => pri.TaxAmount);
            purchaseReturn.GrandTotal = purchaseReturn.SubTotal + purchaseReturn.TaxAmount;

            await purchaseReturnRepository.UpdateAsync(purchaseReturn);
            return true;
        }

        public async Task<bool> UpdateItemAsync(int returnId, int itemId, UpdatePurchaseReturnItemDto dto)
        {
            var purchaseReturn = await purchaseReturnRepository.GetByIdAsync(returnId);
            if (purchaseReturn == null) return false;

            var returnItem = purchaseReturn.PurchaseReturnItems
                .FirstOrDefault(pri => pri.PurchaseReturnItemId == itemId);
            
            if (returnItem == null) return false;

            // Get the purchase to validate and get rates
            var purchase = await purchaseRepository.GetByIdAsync(purchaseReturn.PurchaseId);
            if (purchase == null)
                throw new ArgumentException("Purchase not found");

            var purchaseItem = purchase.PurchaseItems
                .FirstOrDefault(pi => pi.ItemId == returnItem.ItemId);
            
            if (purchaseItem == null)
                throw new ArgumentException("Purchase item not found");

            // Validate quantity
            var existingReturns = await purchaseReturnRepository.GetByPurchaseIdAsync(purchaseReturn.PurchaseId);
            var totalReturned = existingReturns
                .Where(pr => pr.PurchaseReturnId != returnId)
                .SelectMany(pr => pr.PurchaseReturnItems)
                .Where(pri => pri.ItemId == returnItem.ItemId)
                .Sum(pri => pri.Quantity);

            if (totalReturned + dto.Quantity > purchaseItem.Quantity)
                throw new ArgumentException($"Return quantity exceeds available quantity for item {returnItem.ItemId}");

            // Validate serial numbers if provided
            if (dto.SerialNumbers != null && dto.SerialNumbers.Count > 0)
            {
                if (string.IsNullOrEmpty(purchaseItem.SerialNumbersJson))
                    throw new ArgumentException($"Item {returnItem.ItemId} does not have serial numbers in the original purchase");

                if (dto.SerialNumbers.Count != (int)dto.Quantity)
                    throw new ArgumentException($"Number of serial numbers ({dto.SerialNumbers.Count}) must match return quantity ({dto.Quantity}) for item {returnItem.ItemId}");

                await ValidateSerialNumbersAsync(dto.SerialNumbers, purchaseItem, purchaseReturn.PurchaseId, returnId);
            }

            // Reverse old stock adjustment (with variant support)
            var item = await db.Items
                .Include(i => i.Variants)
                .FilterByTenant(tenantService)
                .FirstOrDefaultAsync(i => i.Id == returnItem.ItemId);
                
            if (item != null)
            {
                // Handle variant stock restoration
                ItemVariant? variant = null;
                if (returnItem.VariantId.HasValue && item.HasVariants && item.Variants != null)
                {
                    variant = item.Variants.FirstOrDefault(v => v.Id == returnItem.VariantId.Value);
                }

                if (variant != null)
                {
                    if (item.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        item.Stock += returnItem.Quantity * returnItem.Multiplier;
                    }
                    else if (item.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        variant.Stock += returnItem.Quantity;
                    }
                }
                else
                {
                    item.Stock += returnItem.Quantity;
                }

                // Restore old serial numbers back to item
                var oldReturnedSerials = DeserializeSerialNumbers(returnItem.SerialNumbersJson);
                if (oldReturnedSerials != null && oldReturnedSerials.Count > 0)
                {
                    var itemSerials = DeserializeSerialNumbers(item.SerialNumbersJson) ?? new List<string>();
                    itemSerials.AddRange(oldReturnedSerials.Where(s => !itemSerials.Contains(s, StringComparer.OrdinalIgnoreCase)));
                    item.SerialNumbersJson = SerializeSerialNumbers(itemSerials);
                }

                await itemRepository.UpdateAsync(item);
            }

            // Update item values
            var oldQuantity = returnItem.Quantity;
            returnItem.Quantity = dto.Quantity;
            returnItem.Reason = dto.Reason;
            returnItem.SerialNumbersJson = dto.SerialNumbers != null && dto.SerialNumbers.Count > 0
                ? SerializeSerialNumbers(dto.SerialNumbers)
                : null;

            decimal grossAmt;
            if (purchaseItem.PurchaseTaxInclusive)
            {
                var unitBase = Math.Round(purchaseItem.Rate / (1 + purchaseItem.TaxPercent / 100m), 2);
                grossAmt = Math.Round(unitBase * dto.Quantity, 2);
            }
            else
            {
                grossAmt = Math.Round(purchaseItem.Rate * dto.Quantity, 2);
            }
            var discAmt = Math.Round((grossAmt * purchaseItem.DiscountPercent) / 100m, 2);
            var costAmt = Math.Round(grossAmt - discAmt, 2);
            returnItem.DiscountPercent = purchaseItem.DiscountPercent;
            returnItem.DiscountAmount = discAmt;
            returnItem.TaxAmount = Math.Round((costAmt * purchaseItem.TaxPercent) / 100m, 2);
            returnItem.LineTotal = Math.Round(costAmt + returnItem.TaxAmount, 2);

            // Apply new stock adjustment (with variant support)
            if (item != null)
            {
                // Handle variant stock deduction
                ItemVariant? variant = null;
                if (returnItem.VariantId.HasValue && item.HasVariants && item.Variants != null)
                {
                    variant = item.Variants.FirstOrDefault(v => v.Id == returnItem.VariantId.Value);
                }

                if (variant != null)
                {
                    if (item.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        item.Stock -= dto.Quantity * returnItem.Multiplier;
                    }
                    else if (item.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        variant.Stock -= dto.Quantity;
                    }
                }
                else
                {
                    item.Stock -= dto.Quantity;
                }

                // Remove new serial numbers from item's available serial numbers
                if (dto.SerialNumbers != null && dto.SerialNumbers.Count > 0)
                {
                    var itemSerials = DeserializeSerialNumbers(item.SerialNumbersJson) ?? new List<string>();
                    itemSerials.RemoveAll(s => dto.SerialNumbers.Contains(s, StringComparer.OrdinalIgnoreCase));
                    item.SerialNumbersJson = itemSerials.Count > 0 ? SerializeSerialNumbers(itemSerials) : null;
                }

                await itemRepository.UpdateAsync(item);
            }

            // Recalculate totals using stored values
            purchaseReturn.SubTotal = purchaseReturn.PurchaseReturnItems.Sum(pri => pri.LineTotal - pri.TaxAmount);
            purchaseReturn.TaxAmount = purchaseReturn.PurchaseReturnItems.Sum(pri => pri.TaxAmount);
            purchaseReturn.GrandTotal = purchaseReturn.SubTotal + purchaseReturn.TaxAmount;

            await purchaseReturnRepository.UpdateAsync(purchaseReturn);
            return true;
        }

        private async Task<string> GenerateReturnNumberAsync()
        {
            var lastReturnNumber = await purchaseReturnRepository.GetLastReturnNumberAsync();
            
            if (string.IsNullOrEmpty(lastReturnNumber))
            {
                return "RET001";
            }

            // Extract number from return number (e.g., "RET001" -> 1)
            var numberPart = lastReturnNumber.Replace("RET", "");
            
            if (int.TryParse(numberPart, out int lastNumber))
            {
                var nextNumber = lastNumber + 1;
                return $"RET{nextNumber:D3}"; // Format with 3 digits (RET001, RET002, etc.)
            }

            // If parsing fails, start from 001
            return "RET001";
        }

        #region Serial Number Helpers

        private static List<string>? DeserializeSerialNumbers(string? serialNumbersJson)
        {
            if (string.IsNullOrWhiteSpace(serialNumbersJson)) return null;
            try { return JsonSerializer.Deserialize<List<string>>(serialNumbersJson); }
            catch { return null; }
        }

        private static string? SerializeSerialNumbers(List<string>? serialNumbers)
        {
            if (serialNumbers == null || serialNumbers.Count == 0) return null;
            var normalized = serialNumbers
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
            return normalized.Count > 0 ? JsonSerializer.Serialize(normalized) : null;
        }

        /// <summary>
        /// Validates serial numbers against purchase item's serial numbers and already-returned serial numbers.
        /// </summary>
        private async Task ValidateSerialNumbersAsync(
            List<string> serialNumbers, PurchaseItem purchaseItem, int purchaseId, int? excludeReturnId = null)
        {
            var purchaseSerials = DeserializeSerialNumbers(purchaseItem.SerialNumbersJson) ?? new List<string>();

            // Check all provided serial numbers exist in the original purchase
            var invalidSerials = serialNumbers
                .Where(sn => !purchaseSerials.Contains(sn, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (invalidSerials.Count > 0)
                throw new ArgumentException(
                    $"Serial number(s) not found in original purchase: {string.Join(", ", invalidSerials)}");

            // Get already-returned serial numbers for this purchase item
            var existingReturns = await purchaseReturnRepository.GetByPurchaseIdAsync(purchaseId);
            var alreadyReturnedSerials = existingReturns
                .Where(pr => excludeReturnId == null || pr.PurchaseReturnId != excludeReturnId)
                .SelectMany(pr => pr.PurchaseReturnItems)
                .Where(pri => pri.PurchaseItemId == purchaseItem.PurchaseItemId && pri.SerialNumbersJson != null)
                .SelectMany(pri => DeserializeSerialNumbers(pri.SerialNumbersJson) ?? new List<string>())
                .ToList();

            var duplicateSerials = serialNumbers
                .Where(sn => alreadyReturnedSerials.Contains(sn, StringComparer.OrdinalIgnoreCase))
                .ToList();

            if (duplicateSerials.Count > 0)
                throw new ArgumentException(
                    $"Serial number(s) already returned: {string.Join(", ", duplicateSerials)}");

            // Check if any serial numbers are currently sold (sold but NOT sale-returned)
            var storeId = tenantService.GetCurrentStoreId();
            var soldSerials = new List<string>();
            foreach (var sn in serialNumbers)
            {
                var jsonSearch = $"\"{sn}\"";
                var isSold = await db.SalesItems
                    .Include(si => si.SalesHeader)
                    .AnyAsync(si => si.SalesHeader != null
                        && si.SalesHeader.StoreId == storeId
                        && si.SerialNumbersJson != null
                        && si.SerialNumbersJson.Contains(jsonSearch));
                
                if (isSold)
                {
                    // Check if it has been sale-returned (serial is back in inventory)
                    var isSaleReturned = await db.SalesReturnItems
                        .Include(sri => sri.SalesReturnHeader)
                        .AnyAsync(sri => sri.SalesReturnHeader != null
                            && sri.SalesReturnHeader.StoreId == storeId
                            && sri.SerialNumbersJson != null
                            && sri.SerialNumbersJson.Contains(jsonSearch));

                    if (!isSaleReturned)
                        soldSerials.Add(sn);
                }
            }

            if (soldSerials.Count > 0)
                throw new ArgumentException(
                    $"Serial number(s) already sold, return not possible: {string.Join(", ", soldSerials)}");
        }

        #endregion

        private static PurchaseReturnDto MapToDto(PurchaseReturn purchaseReturn, Branch? branch = null)
        {
            var totalQuantity = purchaseReturn.PurchaseReturnItems.Sum(x => x.Quantity);
            
            return new PurchaseReturnDto
            {
                PurchaseReturnId = purchaseReturn.PurchaseReturnId,
                BranchId = purchaseReturn.BranchId ?? 0,
                BranchName = branch?.BranchName ?? string.Empty,
                PurchaseId = purchaseReturn.PurchaseId,
                PurchaseInvoiceNumber = purchaseReturn.PurchaseHeader?.InvoiceNumber ?? string.Empty,
                PurchaseInvoiceDate = purchaseReturn.PurchaseHeader?.InvoiceDate ?? DateTime.MinValue,
                ReturnNumber = purchaseReturn.ReturnNumber,
                ReturnDate = purchaseReturn.ReturnDate,
                VendorId = purchaseReturn.VendorId,
                VendorName = purchaseReturn.Vendor?.VendorName ?? string.Empty,
                VendorCode = purchaseReturn.Vendor?.VendorCode ?? string.Empty,
                VendorContactPerson = purchaseReturn.Vendor?.ContactPerson,
                VendorPhone = purchaseReturn.Vendor?.MobileNumber,
                SubTotal = purchaseReturn.SubTotal,
                TaxAmount = purchaseReturn.TaxAmount,
                GrandTotal = purchaseReturn.GrandTotal,
                NetRefundAmount = purchaseReturn.GrandTotal,
                Reason = purchaseReturn.Reason,
                Remarks = purchaseReturn.Remarks,
                PaymentType = purchaseReturn.PaymentType,
                TaxType = purchaseReturn.TaxType,
                TotalItemsReturned = purchaseReturn.PurchaseReturnItems.Count,
                TotalQuantityReturned = totalQuantity,
                CreatedDate = purchaseReturn.CreatedDate,
                ReturnStatus = "Completed",
                PurchaseReturnItems = purchaseReturn.PurchaseReturnItems.Select(pri => new PurchaseReturnItemDto
                {
                    PurchaseReturnItemId = pri.PurchaseReturnItemId,
                    PurchaseItemId = pri.PurchaseItemId,
                    ItemId = pri.ItemId,
                    ItemName = pri.Item?.ItemName ?? string.Empty,
                    ItemImageUrl = pri.Item?.ImageUrl,
                    ItemCode = pri.Item?.ItemCode ?? string.Empty,
                    ItemCategory = pri.Item?.ItemClass.ToString() ?? string.Empty,
                    Unit = "Pcs", // Default unit - can be enhanced in Item model later
                    VariantId = pri.VariantId,
                    VariantName = pri.Variant?.Name,
                    Multiplier = pri.Multiplier,
                    PurchasedQuantity = pri.PurchaseItem?.Quantity ?? pri.Quantity,
                    ReturnedQuantity = pri.Quantity,
                    Rate = pri.Rate,
                    TaxPercent = pri.TaxPercent,
                    TaxAmount = pri.TaxAmount,
                    PurchaseTaxInclusive = pri.PurchaseItem?.PurchaseTaxInclusive ?? false,
                    DiscountPercent = pri.DiscountPercent,
                    DiscountAmount = pri.DiscountAmount,
                    LineSubTotal = pri.LineTotal - pri.TaxAmount,
                    LineTotal = pri.LineTotal,
                    Reason = pri.Reason,
                    SerialNumbers = DeserializeSerialNumbers(pri.SerialNumbersJson)
                }).ToList()
            };
        }

        #region Ledger Posting Methods

        /// <summary>
        /// Creates journal entry for purchase return:
        /// - Cash payment: Debit Cash, Credit Purchase Return
        /// - Credit payment: Debit Vendor, Credit Purchase Return
        /// </summary>
        private async Task CreatePurchaseReturnJournalEntryAsync(PurchaseReturn purchaseReturn, Vendor vendor)
        {
            var storeId = tenantService.GetCurrentStoreId();
            var branchId = purchaseReturn.BranchId;
            var userId = tenantService.GetCurrentUserId();

            // Get or create Purchase Return ledger
            var purchaseReturnLedger = await GetOrCreateLedgerAsync("Purchase Return", PURCHASE_RETURN_ACCOUNT_GROUP, storeId, branchId);
            if (purchaseReturnLedger == null)
            {
                // If no Purchase Return account group, log and skip
                return;
            }

            // Generate voucher number
            var voucherNo = await GenerateVoucherNoAsync(storeId, branchId);

            // Create journal entry
            var journalEntry = new JournalEntry
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = purchaseReturn.ReturnDate,
                ReferenceType = "PurchaseReturn",
                ReferenceId = purchaseReturn.PurchaseReturnId,
                Description = $"Purchase Return - {purchaseReturn.ReturnNumber} for Vendor: {vendor.VendorName}",
                CreatedByUserId = userId,
                CreatedDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                ModifiedByUserId = userId,
                ModifiedDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                Details = new List<JournalEntryDetail>()
            };

            if (purchaseReturn.PaymentType?.ToLower() == "cash")
            {
                // Cash Return: Debit Cash, Credit Purchase Return
                var cashLedger = await GetOrCreateLedgerAsync("Cash", CASH_ACCOUNT_GROUP, storeId, branchId);
                if (cashLedger != null)
                {
                    // Debit Cash (money coming back)
                    journalEntry.Details.Add(new JournalEntryDetail
                    {
                        LedgerId = cashLedger.Id,
                        DebitAmount = purchaseReturn.GrandTotal,
                        CreditAmount = 0,
                        Narration = $"Cash received for purchase return {purchaseReturn.ReturnNumber}"
                    });

                    // Credit Purchase Return
                    journalEntry.Details.Add(new JournalEntryDetail
                    {
                        LedgerId = purchaseReturnLedger.Id,
                        DebitAmount = 0,
                        CreditAmount = purchaseReturn.GrandTotal,
                        Narration = $"Purchase return {purchaseReturn.ReturnNumber} - {vendor.VendorName}"
                    });
                }
            }
            else if (purchaseReturn.PaymentType?.ToLower() == "credit")
            {
                // Credit Return: Debit Vendor (reduces payable), Credit Purchase Return
                var vendorLedger = await GetOrCreateVendorLedgerAsync(vendor, storeId, branchId);
                if (vendorLedger != null)
                {
                    // Debit Vendor (reduces what we owe)
                    journalEntry.Details.Add(new JournalEntryDetail
                    {
                        LedgerId = vendorLedger.Id,
                        DebitAmount = purchaseReturn.GrandTotal,
                        CreditAmount = 0,
                        Narration = $"Purchase return against {vendor.VendorName} - {purchaseReturn.ReturnNumber}"
                    });

                    // Credit Purchase Return
                    journalEntry.Details.Add(new JournalEntryDetail
                    {
                        LedgerId = purchaseReturnLedger.Id,
                        DebitAmount = 0,
                        CreditAmount = purchaseReturn.GrandTotal,
                        Narration = $"Purchase return {purchaseReturn.ReturnNumber} - {vendor.VendorName}"
                    });
                }
            }

            // Save journal entry if there are details
            if (journalEntry.Details.Any())
            {
                db.JournalEntries.Add(journalEntry);
                await db.SaveChangesAsync();
            }
        }

        private async Task<string> GenerateVoucherNoAsync(int? storeId, int? branchId)
        {
            var lastEntry = await db.JournalEntries
                .Where(j => j.StoreId == storeId && j.BranchId == branchId)
                .OrderByDescending(j => j.Id)
                .FirstOrDefaultAsync();

            if (lastEntry != null && !string.IsNullOrEmpty(lastEntry.VoucherNo))
            {
                var parts = lastEntry.VoucherNo.Split('-');
                if (parts.Length > 1 && int.TryParse(parts[^1], out int lastNumber))
                {
                    var nextNumber = lastNumber + 1;
                    return $"PRET-{nextNumber:D6}";
                }
            }

            return $"PRET-000001";
        }

        private async Task<Ledger?> GetOrCreateLedgerAsync(string ledgerTitle, string accountGroupName, int? storeId, int? branchId)
        {
            // Try to find existing ledger for store and branch
            var ledger = await db.Ledgers
                .Where(l => l.Title == ledgerTitle && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            if (ledger != null)
                return ledger;

            // Create new ledger
            var accountGroup = await db.AccountGroups
                .FirstOrDefaultAsync(ag => ag.GroupName == accountGroupName && (ag.StoreId == null || ag.StoreId == storeId));

            if (accountGroup == null)
            {
                // Try to create the account group
                accountGroup = new AccountGroup
                {
                    GroupCode = accountGroupName.Replace(" ", "").ToUpper()[..Math.Min(10, accountGroupName.Length)],
                    GroupName = accountGroupName,
                    BaseGroupId = 0,
                    Category = accountGroupName.Contains("Return") 
                        ? Domain.Enums.AccountGroupCategory.Income 
                        : Domain.Enums.AccountGroupCategory.Asset,
                    StoreId = storeId,
                    CreatedDate = DateTimeHelper.Now(tenantService.GetCountryCode())
                };
                db.AccountGroups.Add(accountGroup);
                await db.SaveChangesAsync();
            }

            // Generate ledger code
            var ledgerCode = await GenerateLedgerCodeAsync(ledgerTitle, storeId);

            ledger = new Ledger
            {
                LedgerCode = ledgerCode,
                StoreId = storeId,
                BranchId = branchId,
                Title = ledgerTitle,
                AccountGroupId = accountGroup.Id
            };

            db.Ledgers.Add(ledger);
            await db.SaveChangesAsync();

            return ledger;
        }

        private async Task<Ledger?> GetOrCreateVendorLedgerAsync(Vendor vendor, int? storeId, int? branchId)
        {
            // Check if vendor already has a ledger
            if (vendor.LedgerId.HasValue)
            {
                return await db.Ledgers.FindAsync(vendor.LedgerId.Value);
            }

            // Find the Vendor/Supplier account group (try multiple possible names)
            var vendorGroup = await db.AccountGroups
                .FirstOrDefaultAsync(ag => 
                    (ag.GroupName == VENDOR_ACCOUNT_GROUP || 
                     ag.GroupName == "Supplier" ||
                     ag.GroupName == "Suppliers" ||
                     ag.GroupName == "Sundry Creditors" || 
                     ag.GroupName == "Sundry Creditor" ||
                     ag.GroupName == "Creditors" ||
                     ag.GroupName == "Accounts Payable") && 
                    (ag.StoreId == null || ag.StoreId == storeId));

            // If no vendor group found, create one
            if (vendorGroup == null)
            {
                vendorGroup = new AccountGroup
                {
                    GroupCode = "VENDOR",
                    GroupName = "Vendor",
                    BaseGroupId = 0,
                    Category = Domain.Enums.AccountGroupCategory.Liability,
                    StoreId = storeId,
                    CreatedDate = DateTimeHelper.Now(tenantService.GetCountryCode())
                };
                db.AccountGroups.Add(vendorGroup);
                await db.SaveChangesAsync();
            }

            // Generate ledger code for vendor
            var ledgerCode = await GenerateLedgerCodeAsync(vendor.VendorName, storeId, "VND");

            // Create new ledger for vendor
            var ledger = new Ledger
            {
                LedgerCode = ledgerCode,
                StoreId = storeId,
                BranchId = branchId,
                Title = vendor.VendorName,
                AccountGroupId = vendorGroup.Id
            };

            db.Ledgers.Add(ledger);
            await db.SaveChangesAsync();

            // Link ledger to vendor
            vendor.LedgerId = ledger.Id;
            db.Vendors.Update(vendor);
            await db.SaveChangesAsync();

            return ledger;
        }

        /// <summary>
        /// Generates a unique ledger code based on the ledger title.
        /// Format: PREFIX-XXXX (e.g., CASH-0001, PRET-0001, VND-0001)
        /// </summary>
        private async Task<string> GenerateLedgerCodeAsync(string ledgerTitle, int? storeId, string? customPrefix = null)
        {
            // Generate prefix from title or use custom prefix
            string prefix;
            if (!string.IsNullOrEmpty(customPrefix))
            {
                prefix = customPrefix.ToUpper();
            }
            else
            {
                // Create prefix from first 3-4 characters of title
                var cleanTitle = ledgerTitle.Replace(" ", "").ToUpper();
                prefix = cleanTitle.Length >= 4 ? cleanTitle[..4] : cleanTitle;
            }

            // Find the last ledger code with this prefix
            var lastLedger = await db.Ledgers
                .Where(l => l.LedgerCode != null && l.LedgerCode.StartsWith(prefix) && (l.StoreId == storeId || l.StoreId == null))
                .OrderByDescending(l => l.LedgerCode)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (lastLedger != null && !string.IsNullOrEmpty(lastLedger.LedgerCode))
            {
                var parts = lastLedger.LedgerCode.Split('-');
                if (parts.Length > 1 && int.TryParse(parts[^1], out int lastNumber))
                {
                    nextNumber = lastNumber + 1;
                }
            }

            return $"{prefix}-{nextNumber:D4}";
        }

        /// <summary>
        /// Deducts from FIFO batches when goods are returned to vendor.
        /// Deducts from NEWEST batches first (LIFO for returns) since typically
        /// you return the most recently purchased goods.
        /// </summary>
        private async Task DeductFifoBatchesForReturnAsync(int itemId, decimal quantity, int? storeId, int branchId)
        {
            var batches = await db.InventoryBatches
                .Where(b => b.ItemId == itemId 
                    && b.StoreId == storeId 
                    && b.BranchId == branchId
                    && b.RemainingQuantity > 0)
                .OrderByDescending(b => b.ReceivedDate) // Newest first for returns
                .ThenByDescending(b => b.Id)
                .ToListAsync();

            var remainingToDeduct = quantity;

            foreach (var batch in batches)
            {
                if (remainingToDeduct <= 0) break;

                var deductFromThisBatch = Math.Min(batch.RemainingQuantity, remainingToDeduct);
                batch.RemainingQuantity -= deductFromThisBatch;
                batch.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());
                remainingToDeduct -= deductFromThisBatch;
            }

            if (remainingToDeduct > 0)
            {
                // Warning: not enough batches to fully deduct
                // This can happen if batches weren't properly seeded or created
            }

            await db.SaveChangesAsync();
        }

        /// <summary>
        /// Restores FIFO batches when a purchase return is deleted/reversed.
        /// Adds quantity back to the newest batch (LIFO approach) or creates a new batch if needed.
        /// </summary>
        private async Task RestoreFifoBatchesForReturnDeleteAsync(int itemId, decimal quantity, decimal costRate, int? storeId, int branchId)
        {
            // Find the newest batch for this item to add quantity back
            var newestBatch = await db.InventoryBatches
                .Where(b => b.ItemId == itemId 
                    && b.StoreId == storeId 
                    && b.BranchId == branchId)
                .OrderByDescending(b => b.ReceivedDate)
                .ThenByDescending(b => b.Id)
                .FirstOrDefaultAsync();

            if (newestBatch != null && newestBatch.CostRate == costRate)
            {
                // Add back to existing batch if cost rate matches
                newestBatch.RemainingQuantity += quantity;
                newestBatch.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());
            }
            else
            {
                // Create a new batch for restored quantity
                var newBatch = new InventoryBatch
                {
                    StoreId = storeId,
                    BranchId = branchId,
                    ItemId = itemId,
                    BatchNo = $"RESTORED-{DateTimeHelper.Now(tenantService.GetCountryCode()):yyyyMMdd-HHmmss}",
                    CostRate = costRate,
                    OriginalQuantity = quantity,
                    RemainingQuantity = quantity,
                    ReceivedDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                    CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
                };
                await db.InventoryBatches.AddAsync(newBatch);
            }

            await db.SaveChangesAsync();
        }

        #endregion
    }
}
