using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Purchase;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Text;
using System.Text.Json;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class PurchaseService(
        IPurchaseRepository purchaseRepository,
        IPurchaseReturnRepository purchaseReturnRepository,
        IVendorRepository vendorRepository,
        IItemRepository itemRepository,
        IBranchRepository branchRepository,
        IEmailSender emailSender,
        ITenantService tenantService,
        ICategoryService categoryService,
        ApplicationDbContext db) : IPurchaseService
    {
        // Constants for ledger account group names
        private const string PURCHASE_ACCOUNT_GROUP = "Purchase";
        private const string CASH_ACCOUNT_GROUP = "Cash";
        private const string VENDOR_ACCOUNT_GROUP = "Vendor";

        private static string NormalizePaymentType(string? paymentType)
        {
            return paymentType?.Trim().ToUpperInvariant() switch
            {
                "CASH" => "Cash",
                "CREDIT" => "Credit",
                "BANK" => "Bank",
                "UPI" => "UPI",
                _ => throw new ArgumentException("PaymentType must be Cash, Credit, Bank, or UPI.", nameof(paymentType))
            };
        }

        private static List<string>? NormalizeSerialNumbers(List<string>? serialNumbers)
        {
            if (serialNumbers == null)
                return null;

            var normalized = serialNumbers
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return normalized.Count > 0 ? normalized : null;
        }

        private static string? SerializeSerialNumbers(List<string>? serialNumbers)
        {
            var normalized = NormalizeSerialNumbers(serialNumbers);
            return normalized == null ? null : JsonSerializer.Serialize(normalized);
        }

        private static List<string>? DeserializeSerialNumbers(string? serialNumbersJson)
        {
            if (string.IsNullOrWhiteSpace(serialNumbersJson))
                return null;

            try
            {
                return NormalizeSerialNumbers(JsonSerializer.Deserialize<List<string>>(serialNumbersJson));
            }
            catch
            {
                return null;
            }
        }

        private static string MergeSerialNumbersJson(string? existingJson, List<string>? incoming)
        {
            var existing = DeserializeSerialNumbers(existingJson) ?? new List<string>();
            var normalizedIncoming = NormalizeSerialNumbers(incoming) ?? new List<string>();

            if (normalizedIncoming.Count == 0)
                return existingJson ?? "[]";

            var merged = existing
                .Concat(normalizedIncoming)
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();

            return JsonSerializer.Serialize(merged);
        }

        private static void ValidateSerialNumbersForPurchase(Item itemEntity, CreatePurchaseItemDto purchaseItem)
        {
            var serialNumbers = NormalizeSerialNumbers(purchaseItem.SerialNumbers);

            if (!itemEntity.SerialNumberAvailable)
            {
                purchaseItem.SerialNumbers = null;
                return;
            }

            if (purchaseItem.Quantity != Math.Truncate(purchaseItem.Quantity))
                throw new ArgumentException($"Serial-tracked item '{itemEntity.ItemName}' must have whole number quantity.");

            var requiredCount = (int)purchaseItem.Quantity;
            if (requiredCount <= 0)
                throw new ArgumentException($"Serial-tracked item '{itemEntity.ItemName}' must have quantity greater than zero.");

            if (serialNumbers == null || serialNumbers.Count != requiredCount)
                throw new ArgumentException($"Item '{itemEntity.ItemName}' requires exactly {requiredCount} serial numbers.");

            purchaseItem.SerialNumbers = serialNumbers;
        }

        public async Task<PurchaseHeaderDto> CreateAsync(CreatePurchaseDto dto)
        {
            NormalizePaymentType(dto.PaymentType);
            await using var transaction = await db.Database.BeginTransactionAsync();
            var result = await CreateCoreAsync(dto);
            await transaction.CommitAsync();
            categoryService.InvalidateCache();
            return result;
        }

        /// <summary>
        /// Textiles purchase: for every line with a barcode, books it against a Feature variant
        /// of the item carrying that barcode. The variant is auto-created when it does not exist.
        /// Variant creation and the purchase run in one transaction.
        /// </summary>
        public async Task<PurchaseHeaderDto> CreateTextilesAsync(CreateTextilesPurchaseDto dto)
        {
            NormalizePaymentType(dto.PaymentType);
            await using var transaction = await db.Database.BeginTransactionAsync();

            var storeId = tenantService.GetCurrentStoreId();
            var items = new Dictionary<int, Item>();
            // barcode (lower-case) -> item id it was assigned to in this request
            var barcodeOwners = new Dictionary<string, int>();
            var newVariants = new List<(CreateTextilesPurchaseItemDto Line, ItemVariant Variant)>();

            foreach (var line in dto.PurchaseItems)
            {
                if (!items.TryGetValue(line.ItemId, out var item))
                {
                    item = await db.Items
                        .Include(i => i.Variants)
                        .FilterByTenant(tenantService)
                        .FirstOrDefaultAsync(i => i.Id == line.ItemId)
                        ?? throw new ArgumentException($"Item with ID {line.ItemId} not found");
                    items[line.ItemId] = item;
                }

                var barcode = line.Barcode?.Trim();
                if (string.IsNullOrEmpty(barcode))
                    continue; // no barcode: behaves like a normal purchase line

                var key = barcode.ToLowerInvariant();
                if (barcodeOwners.TryGetValue(key, out var ownerItemId) && ownerItemId != item.Id)
                    throw new ArgumentException($"Barcode '{barcode}' is used for more than one item in this purchase.");
                barcodeOwners[key] = item.Id;

                if (item.VariantType == Domain.Enums.VariantType.Qty)
                    throw new ArgumentException($"Item '{item.ItemName}' uses quantity variants; barcode variants cannot be added to it.");

                item.Variants ??= new List<ItemVariant>();

                // Reuse an existing variant of this item with the same barcode
                var variant = item.Variants.FirstOrDefault(v =>
                    v.Barcode != null && v.Barcode.Trim().ToLower() == key);

                if (variant == null)
                {
                    await EnsureBarcodeIsFreeAsync(barcode, storeId);

                    variant = new ItemVariant
                    {
                        ItemId = item.Id,
                        Name = string.IsNullOrWhiteSpace(line.VariantName) ? barcode : line.VariantName.Trim(),
                        Multiplier = 1,
                        MRP = line.MRP,
                        SaleRate = line.SaleRate,
                        PurchaseRate = line.Rate,
                        Tax = item.Tax,
                        Stock = 0, // stock is added by the purchase itself
                        Barcode = barcode,
                        SortOrder = item.Variants.Count == 0 ? 0 : item.Variants.Max(v => v.SortOrder) + 1,
                        IsActive = true,
                        StoreId = storeId,
                        BranchId = item.BranchId
                    };
                    item.Variants.Add(variant);
                    db.ItemVariants.Add(variant);

                    // Item now becomes a Feature-variant item (separate stock per barcode)
                    item.HasVariants = true;
                    item.VariantType = Domain.Enums.VariantType.Feature;
                    newVariants.Add((line, variant));
                }
                else
                {
                    line.VariantId = variant.Id;
                    line.VariantName = variant.Name;
                }

                line.Multiplier = 1;
            }

            var barcodeCounterChanged = await UpdateTextileBarcodeLastNumberAsync(storeId, dto.BranchId, barcodeOwners.Keys);

            // Persist new variants to get their IDs, then link the lines to them
            if (newVariants.Count > 0 || barcodeCounterChanged)
            {
                await db.SaveChangesAsync();
                foreach (var (line, variant) in newVariants)
                {
                    line.VariantId = variant.Id;
                    line.VariantName = variant.Name;
                }
            }

            var result = await CreateCoreAsync(dto.ToCreatePurchaseDto());
            await transaction.CommitAsync();
            categoryService.InvalidateCache();
            return result;
        }

        /// <summary>
        /// Raises InvoiceSettings.TextilePurchaseBarcodeLastNumber to the highest number among the
        /// given barcodes that follow the branch's barcode prefix (e.g. "BAR3" -> 3). Never lowers it.
        /// Returns true when the tracked settings row was changed (caller saves).
        /// </summary>
        private async Task<bool> UpdateTextileBarcodeLastNumberAsync(int? storeId, int branchId, IEnumerable<string> barcodes)
        {
            var settings = await db.InvoiceSettings
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId);

            var prefix = settings?.TextilePurchaseBarcodePrefix?.Trim();
            if (settings == null || string.IsNullOrEmpty(prefix))
                return false;

            var maxUsed = 0;
            foreach (var barcode in barcodes)
            {
                if (!barcode.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                    continue;

                var suffix = barcode[prefix.Length..];
                if (suffix.Length > 0 && suffix.All(char.IsDigit) && int.TryParse(suffix, out var number) && number > maxUsed)
                    maxUsed = number;
            }

            if (maxUsed <= settings.TextilePurchaseBarcodeLastNumber)
                return false;

            settings.TextilePurchaseBarcodeLastNumber = maxUsed;
            settings.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());
            return true;
        }

        private async Task EnsureBarcodeIsFreeAsync(string barcode, int? storeId)
        {
            var lower = barcode.ToLower();

            if (await db.Items.AnyAsync(i => i.StoreId == storeId && i.Barcode != null && i.Barcode.Trim().ToLower() == lower))
                throw new ArgumentException($"Barcode '{barcode}' already exists on another item.");

            if (await db.ItemVariants.AnyAsync(v => v.Item != null && v.Item.StoreId == storeId && v.Barcode != null && v.Barcode.Trim().ToLower() == lower))
                throw new ArgumentException($"Barcode '{barcode}' already exists on a variant of another item.");

            if (await db.AdditionalBarcodes.AnyAsync(ab => ab.StoreId == storeId && ab.Barcode.Trim().ToLower() == lower))
                throw new ArgumentException($"Barcode '{barcode}' already exists as an additional barcode.");
        }

        /// <summary>
        /// Purchase creation logic. Caller owns the transaction, commit and cache invalidation.
        /// </summary>
        private async Task<PurchaseHeaderDto> CreateCoreAsync(CreatePurchaseDto dto)
        {
            var paymentType = NormalizePaymentType(dto.PaymentType);

            // Validate branch exists
            var branch = await branchRepository.GetByIdAsync(dto.BranchId);
            if (branch == null)
                throw new ArgumentException("Branch not found", nameof(dto.BranchId));

            // Validate vendor exists
            var vendor = await vendorRepository.GetByIdAsync(dto.VendorId);
            if (vendor == null)
                throw new ArgumentException("Vendor not found", nameof(dto.VendorId));

            // Auto-generate invoice number if not provided
            string invoiceNumber;
            if (string.IsNullOrWhiteSpace(dto.InvoiceNumber))
            {
                var isLocal = dto.PurchaseType?.Equals("localpurchase", StringComparison.OrdinalIgnoreCase) == true;
                var storeId = tenantService.GetCurrentStoreId();
                var invSettings = await db.InvoiceSettings
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == dto.BranchId);

                string prefix;
                int lastNumber;
                if (isLocal)
                {
                    prefix = !string.IsNullOrWhiteSpace(invSettings?.LocalPurchaseInvoicePrefix) ? invSettings.LocalPurchaseInvoicePrefix : "LINV";
                    lastNumber = invSettings?.LocalPurchaseLastNumber ?? 0;
                }
                else
                {
                    prefix = !string.IsNullOrWhiteSpace(invSettings?.PurchasePrefix) ? invSettings.PurchasePrefix : "INV";
                    lastNumber = invSettings?.PurchaseLastNumber ?? 0;
                }

                var lastInvoiceNumber = await purchaseRepository.GetLastInvoiceNumberAsync(prefix);
                var dbLastNum = ExtractNumber(lastInvoiceNumber);
                var nextNum = Math.Max(lastNumber, dbLastNum) + 1;
                invoiceNumber = $"{prefix}{nextNum:D2}";

                // Update last number in InvoiceSettings
                if (invSettings != null)
                {
                    var tracked = await db.InvoiceSettings.FindAsync(invSettings.Id);
                    if (tracked != null)
                    {
                        if (isLocal) tracked.LocalPurchaseLastNumber = nextNum;
                        else tracked.PurchaseLastNumber = nextNum;
                        tracked.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());
                    }
                }
            }
            else
            {
                invoiceNumber = dto.InvoiceNumber;
            }

            var itemLookup = await BuildItemLookupAsync(dto.PurchaseItems);

            var purchaseItems = new List<PurchaseItem>();
            decimal calculatedSubTotal = 0m;
            decimal calculatedTaxAmount = 0m;
            var receivedDate = DateTimeHelper.Now(tenantService.GetCountryCode());

            foreach (var item in dto.PurchaseItems)
            {
                var itemEntity = itemLookup[item.ItemId];
                ValidateSerialNumbersForPurchase(itemEntity, item);
                
                // Get tax percent from item
                var taxPercent = itemEntity.Tax;
                
                // Calculate cost, costInc, gross, discountAmount, taxAmount, total based on purchaseTaxInclusive
                // All values are for total quantity (not per unit)
                decimal cost, costInc, gross, discountAmount, taxAmount, lineTotal;
                
                if (item.PurchaseTaxInclusive)
                {
                    // Rate is inclusive of tax
                    // unitBasePrice = rate / (1 + taxPercent/100) - per unit price without tax
                    // gross = unitBasePrice * quantity - total base amount
                    // cost = gross - discountAmount
                    // taxAmount = cost * taxPercent / 100
                    // costInc = cost + taxAmount = lineTotal
                    var unitBasePrice = Math.Round(item.Rate / (1 + taxPercent / 100m), 2);
                    gross = Math.Round(unitBasePrice * item.Quantity, 2);
                    discountAmount = Math.Round(gross * item.DiscountPercent / 100m, 2);
                    cost = Math.Round(gross - discountAmount, 2);
                    taxAmount = Math.Round(cost * taxPercent / 100m, 2);
                    costInc = Math.Round(cost + taxAmount, 2);
                    lineTotal = costInc;
                }
                else
                {
                    // Rate is exclusive of tax
                    // gross = rate * quantity - total base amount
                    // cost = gross - discountAmount
                    // taxAmount = cost * taxPercent / 100
                    // costInc = cost + taxAmount = lineTotal
                    gross = Math.Round(item.Rate * item.Quantity, 2);
                    discountAmount = Math.Round(gross * item.DiscountPercent / 100m, 2);
                    cost = Math.Round(gross - discountAmount, 2);
                    taxAmount = Math.Round(cost * taxPercent / 100m, 2);
                    costInc = Math.Round(cost + taxAmount, 2);
                    lineTotal = costInc;
                }

                // Update item's purchase rate, sales rate, MRP, and inclusive flags
                // For Feature variants, update the variant's pricing instead of parent
                // Note: VariantId=0 means base item, treat as null
                if (item.VariantId.HasValue && item.VariantId.Value > 0 && itemEntity.HasVariants && itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variantToUpdate = itemEntity.Variants?.FirstOrDefault(v => v.Id == item.VariantId.Value);
                    if (variantToUpdate != null)
                    {
                        // Update variant-level pricing for Feature variants
                        variantToUpdate.PurchaseRate = item.Rate;
                        variantToUpdate.SaleRate = item.SaleRate;
                        variantToUpdate.MRP = item.MRP;
                        variantToUpdate.Tax = itemEntity.Tax; // Inherit tax from parent or can be customized
                    }
                }
                else
                {
                    // Update parent item pricing for Qty variants and simple items
                    itemEntity.PurchaseRate = item.Rate;
                    itemEntity.SalesRate = item.SaleRate;
                    itemEntity.MRP = item.MRP;
                }

                if (itemEntity.SerialNumberAvailable)
                {
                    if (item.VariantId.HasValue && item.VariantId.Value > 0 && itemEntity.HasVariants && itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        // For Feature variants, store serials per-variant so each variant tracks its own serial pool
                        var variantForSerial = itemEntity.Variants?.FirstOrDefault(v => v.Id == item.VariantId.Value);
                        if (variantForSerial != null)
                            variantForSerial.SerialNumbersJson = MergeSerialNumbersJson(variantForSerial.SerialNumbersJson, item.SerialNumbers);
                    }
                    else
                    {
                        // For simple items and Qty variants, store serials at item level
                        itemEntity.SerialNumbersJson = MergeSerialNumbersJson(itemEntity.SerialNumbersJson, item.SerialNumbers);
                    }
                }

                itemEntity.SalesInclusive = item.SaleTaxInclusive;
                itemEntity.PurchaseInclusive = item.PurchaseTaxInclusive;
                itemEntity.GSTType = item.SaleTaxInclusive ? "Inclusive" : "Exclusive";
                await itemRepository.UpdateAsync(itemEntity);

                // Generate batch number for tracking (format: BATCH-YYYY-MM-DD-A, B, C...)
                var batchNo = await GenerateBatchNumberAsync(receivedDate);

                purchaseItems.Add(new PurchaseItem
                {
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    SaleRate = item.SaleRate,
                    MRP = item.MRP,
                    Cost = cost,
                    CostInc = costInc,
                    Gross = gross,
                    TaxPercent = taxPercent,
                    TaxAmount = taxAmount,
                    DiscountPercent = item.DiscountPercent,
                    DiscountAmount = discountAmount,
                    LineTotal = lineTotal,
                    BatchNo = batchNo,
                    ReceivedDate = receivedDate,
                    SaleTaxInclusive = item.SaleTaxInclusive,
                    PurchaseTaxInclusive = item.PurchaseTaxInclusive,
                    VariantId = item.VariantId,
                    Multiplier = item.Multiplier,
                    SerialNumbersJson = SerializeSerialNumbers(item.SerialNumbers)
                });

                calculatedSubTotal += cost;
                calculatedTaxAmount += taxAmount;
            }

            // Note: calculatedSubTotal already has item-level discounts applied (cost = gross - discount)
            // dto.DiscountAmount stores sum of item discounts for display purposes only
            var grandTotal = RoundCurrency(calculatedSubTotal + calculatedTaxAmount);

            var purchase = new PurchaseHeader
            {
                StoreId = tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId,
                VendorId = dto.VendorId,
                InvoiceNumber = invoiceNumber,
                InvoiceDate = dto.InvoiceDate,
                SubTotal = RoundCurrency(calculatedSubTotal),
                TaxAmount = RoundCurrency(calculatedTaxAmount),
                DiscountAmount = dto.DiscountAmount,
                InvoiceDiscountPercentage = dto.InvoiceDiscountPercentage,
                GrandTotal = grandTotal,
                PaymentType = paymentType,
                TaxType = dto.TaxType,
                PurchaseType = dto.PurchaseType,
                OtherCharges = dto.OtherCharges,
                FreightCharges = dto.FreightCharges,
                Remarks = dto.Remarks,
                PurchaseNumber = dto.PurchaseNumber,
                CreatedByUserId = tenantService.GetCurrentUserId(),
                UpdatedByUserId = tenantService.GetCurrentUserId(),
                CreatedDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode()),
                PurchaseItems = purchaseItems
            };

            var purchaseId = await purchaseRepository.AddAsync(purchase);

            // Get the saved purchase with items to get the PurchaseItemId
            var savedPurchase = await purchaseRepository.GetByIdAsync(purchaseId);

            // Calculate additional charges per unit for cost allocation
            var totalAdditionalCharges = dto.OtherCharges + dto.FreightCharges;
            var totalQuantity = dto.PurchaseItems.Sum(i => i.Quantity);
            var additionalChargesPerUnit = totalQuantity > 0 ? Math.Round(totalAdditionalCharges / totalQuantity, 2) : 0m;

            // Update item stock and create inventory batches for FIFO
            var linkedPurchaseItemIds = new HashSet<int>();
            foreach (var item in dto.PurchaseItems)
            {
                var itemEntity = itemLookup[item.ItemId];

                // Handle stock addition based on variant type
                // Note: VariantId=0 means base item, treat as null
                ItemVariant? variant = null;
                if (item.VariantId.HasValue && item.VariantId.Value > 0 && itemEntity.HasVariants && itemEntity.Variants != null)
                {
                    variant = itemEntity.Variants.FirstOrDefault(v => v.Id == item.VariantId.Value);
                    if (variant == null)
                        throw new ArgumentException($"Variant {item.VariantId} not found for item {itemEntity.ItemName}.");
                }

                if (variant != null)
                {
                    if (itemEntity.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        // Qty Variant: Add to parent stock using multiplier
                        // e.g., Purchasing 10 x 250g (multiplier 0.25) = add 2.5kg to parent stock
                        itemEntity.Stock += item.Quantity * item.Multiplier;
                    }
                    else if (itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        // Feature Variant: Add to variant's own stock
                        variant.Stock += item.Quantity;
                    }
                }
                else
                {
                    // Simple item (no variant): Add to item stock
                    itemEntity.Stock += item.Quantity;
                }
                await itemRepository.UpdateAsync(itemEntity);

                // Find the saved purchase item to get its ID
                // (match item + variant, and skip lines already linked, so repeated items get their own batch link)
                var savedPurchaseItem = savedPurchase!.PurchaseItems
                    .FirstOrDefault(pi => pi.ItemId == item.ItemId
                        && pi.VariantId == item.VariantId
                        && !linkedPurchaseItemIds.Contains(pi.PurchaseItemId))
                    ?? savedPurchase.PurchaseItems.FirstOrDefault(pi => pi.ItemId == item.ItemId);
                if (savedPurchaseItem != null)
                    linkedPurchaseItemIds.Add(savedPurchaseItem.PurchaseItemId);

                // Calculate per-unit exclusive cost rate for batch tracking
                // This is the base cost without GST, after discount, used for profit calculations
                var discountMultiplier = 1 - (item.DiscountPercent / 100m);
                decimal perUnitCostRate;
                if (item.PurchaseTaxInclusive)
                {
                    // Extract base rate from inclusive rate, then apply discount
                    perUnitCostRate = Math.Round(item.Rate / (1 + itemEntity.Tax / 100m) * discountMultiplier, 2);
                }
                else
                {
                    // Rate is already exclusive, apply discount
                    perUnitCostRate = Math.Round(item.Rate * discountMultiplier, 2);
                }

                // Create inventory batch for FIFO tracking
                var inventoryBatch = new InventoryBatch
                {
                    StoreId = tenantService.GetCurrentStoreId(),
                    BranchId = dto.BranchId,
                    ItemId = item.ItemId,
                    VariantId = item.VariantId, // Track variant for FIFO
                    PurchaseItemId = savedPurchaseItem?.PurchaseItemId ?? 0,
                    BatchNo = savedPurchaseItem?.BatchNo ?? string.Empty,
                    CostRate = perUnitCostRate, // Per-unit exclusive cost for accurate profit calculation
                    OriginalQuantity = item.Quantity,
                    RemainingQuantity = item.Quantity,
                    ReceivedDate = dto.InvoiceDate,
                    CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
                };
                db.InventoryBatches.Add(inventoryBatch);
            }
            await db.SaveChangesAsync();

            // Auto-recalculate recipe costs for raw materials whose purchase rate changed
            var updatedItemIds = dto.PurchaseItems.Select(i => i.ItemId).Distinct().ToList();
            var recipesUsingItems = await db.Recipes
                .Include(r => r.RecipeItems)
                .Include(r => r.AdditionalCharges)
                .Where(r => r.RecipeItems.Any(ri => updatedItemIds.Contains(ri.RawItemId)))
                .ToListAsync();
            if (recipesUsingItems.Count > 0)
            {
                foreach (var recipe in recipesUsingItems)
                {
                    foreach (var ri in recipe.RecipeItems.Where(ri => updatedItemIds.Contains(ri.RawItemId)))
                    {
                        var updatedItem = itemLookup.GetValueOrDefault(ri.RawItemId);
                        if (updatedItem != null)
                        {
                            ri.PurchaseRate = updatedItem.PurchaseRate;
                            ri.Cost = ri.Quantity * updatedItem.PurchaseRate;
                        }
                    }
                    recipe.RawMaterialCost = recipe.RecipeItems.Sum(ri => ri.Cost);
                    var addChargesTotal = recipe.AdditionalCharges.Sum(c => c.Amount);
                    var addChargesPerItem = recipe.BatchSize > 0 ? addChargesTotal / recipe.BatchSize : addChargesTotal;
                    recipe.CostPerItem = recipe.RawMaterialCost + addChargesPerItem;
                }
                await db.SaveChangesAsync();
            }

            // Create journal entry for purchase
            await CreatePurchaseJournalEntryAsync(
                purchaseId,
                invoiceNumber,
                dto.InvoiceDate,
                dto.BranchId,
                grandTotal,
                paymentType,
                vendor,
                branch);

            var created = await purchaseRepository.GetByIdAsync(purchaseId);
            return await MapToDto(created!, branch);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await purchaseRepository.GetByIdAsync(id);
            if (existing == null) return false;

            // Check if there are any purchase returns for this purchase
            // FK constraint on PurchaseReturn -> PurchaseHeader is RESTRICT, so we must prevent deletion
            var relatedReturns = await purchaseReturnRepository.GetByPurchaseIdAsync(id);
            if (relatedReturns.Any())
            {
                throw new InvalidOperationException(
                    $"Cannot delete purchase {existing.InvoiceNumber}. " +
                    $"There are {relatedReturns.Count()} purchase return(s) associated with this purchase. " +
                    "Please delete the returns first.");
            }

            // Delete associated journal entries for this purchase
            var journalEntries = await db.JournalEntries
                .Where(je => je.ReferenceType == "Purchase" && je.ReferenceId == id)
                .Include(je => je.Details)
                .ToListAsync();

            foreach (var entry in journalEntries)
            {
                db.JournalEntries.Remove(entry);
            }

            // Save the journal entry deletions
            if (journalEntries.Any())
            {
                await db.SaveChangesAsync();
            }

            // Reverse stock adjustments (using stored VariantId and Multiplier)
            foreach (var item in existing.PurchaseItems)
            {
                var itemEntity = await db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(tenantService)
                    .FirstOrDefaultAsync(i => i.Id == item.ItemId);
                
                if (itemEntity != null)
                {
                    // Handle stock reversal based on variant type
                    // Note: VariantId=0 means base item, treat as null
                    ItemVariant? variant = null;
                    if (item.VariantId.HasValue && item.VariantId.Value > 0 && itemEntity.HasVariants && itemEntity.Variants != null)
                    {
                        variant = itemEntity.Variants.FirstOrDefault(v => v.Id == item.VariantId.Value);
                    }

                    if (variant != null)
                    {
                        if (itemEntity.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            // Qty Variant: Reverse from parent stock using stored multiplier
                            itemEntity.Stock -= item.Quantity * item.Multiplier;
                        }
                        else if (itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            // Feature Variant: Reverse from variant's own stock
                            variant.Stock -= item.Quantity;
                        }
                    }
                    else
                    {
                        // Simple item (no variant): Reverse from item stock
                        itemEntity.Stock -= item.Quantity;
                    }
                    await itemRepository.UpdateAsync(itemEntity);
                }
            }

            await purchaseRepository.DeleteAsync(id);

            // Invalidate category cache so POS reflects updated stock
            categoryService.InvalidateCache();

            return true;
        }

        public async Task<IEnumerable<PurchaseHeaderDto>> GetAllAsync()
        {
            var purchases = await purchaseRepository.GetAllAsync();
            var dtos = new List<PurchaseHeaderDto>();
            
            foreach (var purchase in purchases)
            {
                var branch = purchase.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchase.BranchId.Value) : null;
                dtos.Add(await MapToDto(purchase, branch));
            }
            
            return dtos;
        }

        public async Task<PaginatedResult<PurchaseHeaderDto>> GetAllAsync(int page, int pageSize, string? search = null, string? purchaseType = null)
        {
            var (purchases, totalCount) = await purchaseRepository.GetAllAsync(page, pageSize, search, purchaseType);
            var dtos = new List<PurchaseHeaderDto>();

            foreach (var purchase in purchases)
            {
                var branch = purchase.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchase.BranchId.Value) : null;
                dtos.Add(await MapToDto(purchase, branch));
            }

            return new PaginatedResult<PurchaseHeaderDto>
            {
                Data = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<PaginatedResult<PurchaseHeaderDto>> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? invoiceNumber = null, DateTime? invoiceDate = null)
        {
            var (purchases, totalCount) = await purchaseRepository.FilterAsync(page, pageSize, vendorId, branchId, invoiceNumber, invoiceDate);
            var dtos = new List<PurchaseHeaderDto>();

            foreach (var purchase in purchases)
            {
                var branch = purchase.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchase.BranchId.Value) : null;
                dtos.Add(await MapToDto(purchase, branch));
            }

            return new PaginatedResult<PurchaseHeaderDto>
            {
                Data = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<IEnumerable<PurchaseHeaderDto>> GetByDateRangeAsync(DateTime startDate, DateTime endDate)
        {
            var purchases = await purchaseRepository.GetByDateRangeAsync(startDate, endDate);
            var dtos = new List<PurchaseHeaderDto>();
            
            foreach (var purchase in purchases)
            {
                var branch = purchase.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchase.BranchId.Value) : null;
                dtos.Add(await MapToDto(purchase, branch));
            }
            
            return dtos;
        }

        public async Task<PurchaseHeaderDto?> GetByIdAsync(int id)
        {
            var purchase = await purchaseRepository.GetByIdAsync(id);
            if (purchase == null) return null;
            
            var branch = purchase.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchase.BranchId.Value) : null;
            return await MapToDto(purchase, branch);
        }

        public async Task<PurchaseHeaderDto?> GetByInvoiceNumberAsync(string invoiceNumber)
        {
            var purchase = await purchaseRepository.GetByInvoiceNumberAsync(invoiceNumber);
            if (purchase == null) return null;
            
            var branch = purchase.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchase.BranchId.Value) : null;
            return await MapToDto(purchase, branch);
        }

        public async Task<IEnumerable<PurchaseHeaderDto>> GetByVendorIdAsync(int vendorId)
        {
            var purchases = await purchaseRepository.GetByVendorIdAsync(vendorId);
            var dtos = new List<PurchaseHeaderDto>();
            
            foreach (var purchase in purchases)
            {
                var branch = purchase.BranchId.HasValue ? await branchRepository.GetByIdAsync(purchase.BranchId.Value) : null;
                dtos.Add(await MapToDto(purchase, branch));
            }
            
            return dtos;
        }

        public async Task<bool> UpdateAsync(int id, UpdatePurchaseDto dto)
        {
            await using var transaction = await db.Database.BeginTransactionAsync();
            var existing = await purchaseRepository.GetByIdAsync(id);
            if (existing == null) return false;

            var paymentType = NormalizePaymentType(dto.PaymentType);
            var branch = paymentType is "Bank" or "UPI"
                ? await branchRepository.GetByIdAsync(existing.BranchId ?? 0)
                    ?? throw new ArgumentException("A valid purchase branch is required for Bank or UPI payments.")
                : null;

            var vendor = await vendorRepository.GetByIdAsync(dto.VendorId);
            if (vendor == null)
                throw new ArgumentException("Vendor not found", nameof(dto.VendorId));

            // Load every affected item (old lines + new lines) once so the stock reversal and the
            // stock re-application operate on the SAME tracked instance. Using separate queries /
            // separate lookups caused the reversal and re-apply to drift, corrupting item stock.
            var itemLookup = await BuildItemLookupAsync(dto.PurchaseItems);
            foreach (var oldItem in existing.PurchaseItems)
            {
                if (itemLookup.ContainsKey(oldItem.ItemId)) continue;
                var oldEntity = await db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(tenantService)
                    .FirstOrDefaultAsync(i => i.Id == oldItem.ItemId);
                if (oldEntity != null)
                    itemLookup[oldItem.ItemId] = oldEntity;
            }

            // Reverse old stock adjustments (using stored VariantId and Multiplier)
            foreach (var item in existing.PurchaseItems)
            {
                if (itemLookup.TryGetValue(item.ItemId, out var itemEntity))
                    AdjustStockForPurchaseLine(itemEntity, item.VariantId, item.Quantity, item.Multiplier, add: false);
            }

            // Update header
            existing.VendorId = dto.VendorId;
            existing.InvoiceNumber = dto.InvoiceNumber;
            existing.PurchaseNumber = dto.PurchaseNumber;
            existing.InvoiceDate = dto.InvoiceDate;

            var updatedItems = new List<PurchaseItem>();
            decimal calculatedSubTotal = 0m;
            decimal calculatedTaxAmount = 0m;
            var receivedDate = DateTimeHelper.Now(tenantService.GetCountryCode());

            foreach (var item in dto.PurchaseItems)
            {
                var itemEntity = itemLookup[item.ItemId];
                ValidateSerialNumbersForPurchase(itemEntity, item);
                
                // Get tax percent from item
                var taxPercent = itemEntity.Tax;
                
                // Calculate cost, costInc, gross, discountAmount, taxAmount, total based on purchaseTaxInclusive
                // All values are for total quantity (not per unit)
                decimal cost, costInc, gross, discountAmount, taxAmount, lineTotal;
                
                if (item.PurchaseTaxInclusive)
                {
                    // Rate is inclusive of tax
                    // unitBasePrice = rate / (1 + taxPercent/100) - per unit price without tax
                    // gross = unitBasePrice * quantity
                    // cost = gross - discountAmount
                    // taxAmount = cost * taxPercent / 100
                    // costInc = cost + taxAmount = lineTotal
                    var unitBasePrice = Math.Round(item.Rate / (1 + taxPercent / 100m), 2);
                    gross = Math.Round(unitBasePrice * item.Quantity, 2);
                    discountAmount = Math.Round(gross * item.DiscountPercent / 100m, 2);
                    cost = Math.Round(gross - discountAmount, 2);
                    taxAmount = Math.Round(cost * taxPercent / 100m, 2);
                    costInc = Math.Round(cost + taxAmount, 2);
                    lineTotal = costInc;
                }
                else
                {
                    // Rate is exclusive of tax
                    // gross = rate * quantity
                    // cost = gross - discountAmount
                    // taxAmount = cost * taxPercent / 100
                    // costInc = cost + taxAmount = lineTotal
                    gross = Math.Round(item.Rate * item.Quantity, 2);
                    discountAmount = Math.Round(gross * item.DiscountPercent / 100m, 2);
                    cost = Math.Round(gross - discountAmount, 2);
                    taxAmount = Math.Round(cost * taxPercent / 100m, 2);
                    costInc = Math.Round(cost + taxAmount, 2);
                    lineTotal = costInc;
                }

                // Update item's purchase rate, sales rate, MRP, and inclusive flags
                // For Feature variants, update the variant's pricing instead of parent
                // Note: VariantId=0 means base item, treat as null
                if (item.VariantId.HasValue && item.VariantId.Value > 0 && itemEntity.HasVariants && itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                {
                    var variantToUpdate = itemEntity.Variants?.FirstOrDefault(v => v.Id == item.VariantId.Value);
                    if (variantToUpdate != null)
                    {
                        // Update variant-level pricing for Feature variants
                        variantToUpdate.PurchaseRate = item.Rate;
                        variantToUpdate.SaleRate = item.SaleRate;
                        variantToUpdate.MRP = item.MRP;
                        variantToUpdate.Tax = itemEntity.Tax; // Inherit tax from parent or can be customized
                    }
                }
                else
                {
                    // Update parent item pricing for Qty variants and simple items
                    itemEntity.PurchaseRate = item.Rate;
                    itemEntity.SalesRate = item.SaleRate;
                    itemEntity.MRP = item.MRP;
                }

                if (itemEntity.SerialNumberAvailable)
                {
                    if (item.VariantId.HasValue && item.VariantId.Value > 0 && itemEntity.HasVariants && itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        // For Feature variants, store serials per-variant
                        var variantForSerial = itemEntity.Variants?.FirstOrDefault(v => v.Id == item.VariantId.Value);
                        if (variantForSerial != null)
                            variantForSerial.SerialNumbersJson = MergeSerialNumbersJson(variantForSerial.SerialNumbersJson, item.SerialNumbers);
                    }
                    else
                    {
                        // For simple items and Qty variants, store serials at item level
                        itemEntity.SerialNumbersJson = MergeSerialNumbersJson(itemEntity.SerialNumbersJson, item.SerialNumbers);
                    }
                }

                itemEntity.SalesInclusive = item.SaleTaxInclusive;
                itemEntity.PurchaseInclusive = item.PurchaseTaxInclusive;
                itemEntity.GSTType = item.SaleTaxInclusive ? "Inclusive" : "Exclusive";
                await itemRepository.UpdateAsync(itemEntity);

                // Generate batch number for new items
                var batchNo = await GenerateBatchNumberAsync(receivedDate);

                updatedItems.Add(new PurchaseItem
                {
                    PurchaseId = id,
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    SaleRate = item.SaleRate,
                    MRP = item.MRP,
                    Cost = cost,
                    CostInc = costInc,
                    Gross = gross,
                    TaxPercent = taxPercent,
                    TaxAmount = taxAmount,
                    DiscountPercent = item.DiscountPercent,
                    DiscountAmount = discountAmount,
                    LineTotal = lineTotal,
                    BatchNo = batchNo,
                    ReceivedDate = receivedDate,
                    SaleTaxInclusive = item.SaleTaxInclusive,
                    PurchaseTaxInclusive = item.PurchaseTaxInclusive,
                    VariantId = item.VariantId,
                    Multiplier = item.Multiplier,
                    SerialNumbersJson = SerializeSerialNumbers(item.SerialNumbers)
                });

                calculatedSubTotal += cost;
                calculatedTaxAmount += taxAmount;
            }

            existing.SubTotal = RoundCurrency(calculatedSubTotal);
            existing.TaxAmount = RoundCurrency(calculatedTaxAmount);
            existing.DiscountAmount = dto.DiscountAmount;
            existing.InvoiceDiscountPercentage = dto.InvoiceDiscountPercentage;
            // Note: SubTotal already has item-level discounts applied
            existing.GrandTotal = RoundCurrency(existing.SubTotal + existing.TaxAmount);
            existing.PaymentType = paymentType;
            existing.TaxType = dto.TaxType;
            existing.PurchaseType = dto.PurchaseType;
            existing.OtherCharges = dto.OtherCharges;
            existing.FreightCharges = dto.FreightCharges;
            existing.Remarks = dto.Remarks;
            existing.UpdatedByUserId = tenantService.GetCurrentUserId();
            existing.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            // Remove inventory batches tied to the old purchase items before those items are
            // deleted, otherwise the FK_InventoryBatches_PurchaseItems_PurchaseItemId constraint
            // blocks the delete. Both contexts are the same scoped DbContext, so these removals
            // are part of the same SaveChanges as the purchase item deletes below; EF orders the
            // dependent (InventoryBatch) deletes before the principal (PurchaseItem) deletes.
            var oldPurchaseItemIds = existing.PurchaseItems.Select(pi => pi.PurchaseItemId).ToList();
            if (oldPurchaseItemIds.Count > 0)
            {
                var oldBatches = await db.InventoryBatches
                    .Where(ib => ib.PurchaseItemId.HasValue && oldPurchaseItemIds.Contains(ib.PurchaseItemId.Value))
                    .ToListAsync();
                db.InventoryBatches.RemoveRange(oldBatches);
            }

            // Update items
            existing.PurchaseItems.Clear();
            existing.PurchaseItems = updatedItems;

            await purchaseRepository.UpdateAsync(existing);

            // Apply new stock adjustments
            foreach (var item in dto.PurchaseItems)
            {
                var itemEntity = itemLookup[item.ItemId];
                AdjustStockForPurchaseLine(itemEntity, item.VariantId, item.Quantity, item.Multiplier, add: true);
                await itemRepository.UpdateAsync(itemEntity);
            }

            // Recreate inventory batches for the new purchase items (FIFO tracking).
            // updatedItems was built in the same order as dto.PurchaseItems and now holds the
            // generated PurchaseItemIds after the save above.
            var updateTotalAdditionalCharges = dto.OtherCharges + dto.FreightCharges;
            var updateTotalQuantity = dto.PurchaseItems.Sum(pi => pi.Quantity);
            var updateAdditionalChargesPerUnit = updateTotalQuantity > 0 ? Math.Round(updateTotalAdditionalCharges / updateTotalQuantity, 2) : 0m;

            for (int i = 0; i < updatedItems.Count; i++)
            {
                var savedItem = updatedItems[i];
                var dtoItem = dto.PurchaseItems[i];
                var itemEntity = itemLookup[dtoItem.ItemId];

                // Per-unit exclusive cost rate after discount, mirroring the create flow.
                var discountMul = 1 - (dtoItem.DiscountPercent / 100m);
                decimal perUnitCostRate = dtoItem.PurchaseTaxInclusive
                    ? Math.Round(dtoItem.Rate / (1 + itemEntity.Tax / 100m) * discountMul, 2)
                    : Math.Round(dtoItem.Rate * discountMul, 2);

                db.InventoryBatches.Add(new InventoryBatch
                {
                    StoreId = tenantService.GetCurrentStoreId(),
                    BranchId = existing.BranchId,
                    ItemId = dtoItem.ItemId,
                    VariantId = dtoItem.VariantId,
                    PurchaseItemId = savedItem.PurchaseItemId,
                    BatchNo = savedItem.BatchNo ?? string.Empty,
                    CostRate = perUnitCostRate,
                    OriginalQuantity = dtoItem.Quantity,
                    RemainingQuantity = dtoItem.Quantity,
                    ReceivedDate = existing.InvoiceDate,
                    CreatedAt = DateTimeHelper.Now(tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode())
                });
            }
            await db.SaveChangesAsync();

            // Delete old journal entries and recreate for updated purchase
            var oldJournalEntries = await db.JournalEntries
                .Include(j => j.Details)
                .Where(j => j.ReferenceType == "Purchase" && j.ReferenceId == id && j.StoreId == tenantService.GetCurrentStoreId())
                .ToListAsync();
            foreach (var entry in oldJournalEntries)
                db.JournalEntries.Remove(entry);
            if (oldJournalEntries.Any())
                await db.SaveChangesAsync();

            await CreatePurchaseJournalEntryAsync(
                id,
                dto.InvoiceNumber,
                dto.InvoiceDate,
                existing.BranchId,
                existing.GrandTotal,
                paymentType,
                vendor,
                branch);

            await transaction.CommitAsync();
            // Invalidate category cache so POS reflects updated stock/rates
            categoryService.InvalidateCache();

            return true;
        }

        public async Task<bool> SendPurchaseOrderEmailAsync(int purchaseId)
        {
            // Get purchase details
            var purchase = await purchaseRepository.GetByIdAsync(purchaseId);
            if (purchase == null)
                throw new ArgumentException("Purchase order not found", nameof(purchaseId));

            // Get vendor details
            var vendor = await vendorRepository.GetByIdAsync(purchase.VendorId);
            if (vendor == null)
                throw new ArgumentException("Vendor not found");

            if (string.IsNullOrWhiteSpace(vendor.Email))
                throw new ArgumentException("Vendor email address is not available");

            // Generate email content
            var emailBody = GeneratePurchaseOrderEmailHtml(purchase, vendor, null);
            var subject = $"Purchase Order - {purchase.InvoiceNumber}";

            // Send email
            return await emailSender.SendEmailAsync(vendor.Email, subject, emailBody);
        }

        private string GeneratePurchaseOrderEmailHtml(PurchaseHeader purchase, Vendor vendor, string? additionalMessage)
        {
            var sb = new StringBuilder();
            
            sb.AppendLine(@"
<!DOCTYPE html>
<html>
<head>
    <style>
        body { font-family: Arial, sans-serif; line-height: 1.6; color: #333; }
        .container { max-width: 800px; margin: 0 auto; padding: 20px; }
        .header { background-color: #4F46E5; color: white; padding: 20px; border-radius: 8px 8px 0 0; }
        .header h1 { margin: 0; font-size: 24px; }
        .content { background-color: #f9fafb; padding: 20px; border: 1px solid #e5e7eb; }
        .info-section { background-color: white; padding: 15px; margin-bottom: 20px; border-radius: 6px; border: 1px solid #e5e7eb; }
        .info-row { display: flex; justify-content: space-between; margin-bottom: 10px; }
        .info-label { font-weight: bold; color: #6b7280; }
        .info-value { color: #111827; }
        table { width: 100%; border-collapse: collapse; background-color: white; margin-top: 20px; }
        th { background-color: #f3f4f6; color: #374151; padding: 12px; text-align: left; border-bottom: 2px solid #e5e7eb; font-weight: 600; }
        td { padding: 12px; border-bottom: 1px solid #e5e7eb; }
        tr:hover { background-color: #f9fafb; }
        .total-section { background-color: white; padding: 20px; margin-top: 20px; border-radius: 6px; border: 1px solid #e5e7eb; }
        .total-row { display: flex; justify-content: space-between; padding: 8px 0; }
        .grand-total { font-size: 18px; font-weight: bold; color: #4F46E5; padding-top: 12px; border-top: 2px solid #e5e7eb; margin-top: 8px; }
        .message-box { background-color: #fff7ed; border-left: 4px solid #f59e0b; padding: 15px; margin: 20px 0; border-radius: 4px; }
        .footer { text-align: center; margin-top: 30px; padding-top: 20px; border-top: 1px solid #e5e7eb; color: #6b7280; font-size: 14px; }
    </style>
</head>
<body>
    <div class='container'>
        <div class='header'>
            <h1>Purchase Order</h1>
        </div>
        
        <div class='content'>");

            // Vendor Information
            sb.AppendLine(@"
            <div class='info-section'>
                <h3 style='margin-top: 0; color: #374151;'>Vendor Details</h3>
                <div class='info-row'>
                    <span class='info-label'>Vendor Name:</span>
                    <span class='info-value'>" + vendor.VendorName + @"</span>
                </div>");

            if (!string.IsNullOrWhiteSpace(vendor.ContactPerson))
            {
                sb.AppendLine(@"
                <div class='info-row'>
                    <span class='info-label'>Contact Person:</span>
                    <span class='info-value'>" + vendor.ContactPerson + @"</span>
                </div>");
            }

            if (!string.IsNullOrWhiteSpace(vendor.MobileNumber))
            {
                sb.AppendLine(@"
                <div class='info-row'>
                    <span class='info-label'>Mobile:</span>
                    <span class='info-value'>" + vendor.MobileNumber + @"</span>
                </div>");
            }

            if (!string.IsNullOrWhiteSpace(vendor.GstNumber))
            {
                sb.AppendLine(@"
                <div class='info-row'>
                    <span class='info-label'>GST Number:</span>
                    <span class='info-value'>" + vendor.GstNumber + @"</span>
                </div>");
            }

            sb.AppendLine("</div>");

            // Order Information
            sb.AppendLine(@"
            <div class='info-section'>
                <h3 style='margin-top: 0; color: #374151;'>Order Details</h3>
                <div class='info-row'>
                    <span class='info-label'>PO Number:</span>
                    <span class='info-value'>" + purchase.InvoiceNumber + @"</span>
                </div>
                <div class='info-row'>
                    <span class='info-label'>Order Date:</span>
                    <span class='info-value'>" + purchase.InvoiceDate.ToString("dd/MM/yyyy") + @"</span>
                </div>
                <div class='info-row'>
                    <span class='info-label'>Payment Type:</span>
                    <span class='info-value'>" + purchase.PaymentType + @"</span>
                </div>");

            if (!string.IsNullOrWhiteSpace(purchase.Remarks))
            {
                sb.AppendLine(@"
                <div class='info-row'>
                    <span class='info-label'>Remarks:</span>
                    <span class='info-value'>" + purchase.Remarks + @"</span>
                </div>");
            }

            sb.AppendLine("</div>");

            // Additional Message
            if (!string.IsNullOrWhiteSpace(additionalMessage))
            {
                sb.AppendLine(@"
            <div class='message-box'>
                <strong>Note:</strong> " + additionalMessage + @"
            </div>");
            }

            // Order Items Table
            sb.AppendLine(@"
            <table>
                <thead>
                    <tr>
                        <th>#</th>
                        <th>Item</th>
                        <th style='text-align: center;'>Quantity</th>
                        <th style='text-align: right;'>Rate (?)</th>
                        <th style='text-align: right;'>Amount (?)</th>
                    </tr>
                </thead>
                <tbody>");

            int itemNumber = 1;
            foreach (var item in purchase.PurchaseItems)
            {
                var itemAmount = item.Quantity * item.Rate;
                sb.AppendLine($@"
                    <tr>
                        <td>{itemNumber++}</td>
                        <td>{item.Item?.ItemName ?? "Unknown Item"}</td>
                        <td style='text-align: center;'>{item.Quantity:N2}</td>
                        <td style='text-align: right;'>?{item.Rate:N2}</td>
                        <td style='text-align: right;'>?{itemAmount:N2}</td>
                    </tr>");
            }

            sb.AppendLine(@"
                </tbody>
            </table>");

            // Total Section
            var taxBreakup = CalculateTaxBreakup(purchase.TaxAmount, purchase.TaxType);

            sb.AppendLine(@"
            <div class='total-section'>
                <div class='total-row'>
                    <span>Sub Total:</span>
                    <span>?" + purchase.SubTotal.ToString("N2") + @"</span>
                </div>");

            if (purchase.TaxType == "GST")
            {
                sb.AppendLine(@"
                <div class='total-row'>
                    <span>SGST:</span>
                    <span>?" + taxBreakup.SgstAmount.ToString("N2") + @"</span>
                </div>
                <div class='total-row'>
                    <span>CGST:</span>
                    <span>?" + taxBreakup.CgstAmount.ToString("N2") + @"</span>
                </div>");
            }
            else
            {
                var singleTaxLabel = purchase.TaxType == "VAT" ? "VAT" : "IGST";
                sb.AppendLine(@"
                <div class='total-row'>
                    <span>" + singleTaxLabel + @":</span>
                    <span>?" + taxBreakup.IgstAmount.ToString("N2") + @"</span>
                </div>");
            }

            if (purchase.DiscountAmount > 0)
            {
                sb.AppendLine(@"
                <div class='total-row'>
                    <span>Discount:</span>
                    <span>-?" + purchase.DiscountAmount.ToString("N2") + @"</span>
                </div>");
            }

            sb.AppendLine(@"
                <div class='total-row grand-total'>
                    <span>Grand Total:</span>
                    <span>?" + purchase.GrandTotal.ToString("N2") + @"</span>
                </div>
            </div>");

            // Footer
            sb.AppendLine(@"
            <div class='footer'>
                <p>This is an automatically generated email. Please do not reply to this email.</p>
                <p>If you have any questions, please contact us.</p>
            </div>
        </div>
    </div>
</body>
</html>");

            return sb.ToString();
        }

        // Adjusts item/variant stock for a single purchase line. add=true applies a purchase,
        // add=false reverses one. Keeps reversal and re-application perfectly symmetric.
        private static void AdjustStockForPurchaseLine(Item itemEntity, int? variantId, decimal quantity, decimal multiplier, bool add)
        {
            var sign = add ? 1m : -1m;

            ItemVariant? variant = null;
            if (variantId.HasValue && variantId.Value > 0 && itemEntity.HasVariants && itemEntity.Variants != null)
            {
                variant = itemEntity.Variants.FirstOrDefault(v => v.Id == variantId.Value);
                if (variant == null && add)
                    throw new ArgumentException($"Variant {variantId} not found for item {itemEntity.ItemName}.");
            }

            if (variant != null)
            {
                if (itemEntity.VariantType == Domain.Enums.VariantType.Qty)
                    itemEntity.Stock += sign * quantity * multiplier;
                else if (itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                    variant.Stock += sign * quantity;
            }
            else
            {
                itemEntity.Stock += sign * quantity;
            }
        }

        private async Task<Dictionary<int, Item>> BuildItemLookupAsync(IEnumerable<CreatePurchaseItemDto> purchaseItems)
        {
            var lookup = new Dictionary<int, Item>();

            foreach (var purchaseItem in purchaseItems)
            {
                if (lookup.ContainsKey(purchaseItem.ItemId)) continue;

                // Include variants for variant stock handling
                var item = await db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(tenantService)
                    .FirstOrDefaultAsync(i => i.Id == purchaseItem.ItemId);
                if (item == null)
                {
                    throw new ArgumentException($"Item with ID {purchaseItem.ItemId} not found");
                }

                lookup[purchaseItem.ItemId] = item;
            }

            return lookup;
        }

        /// <summary>
        /// Calculates purchase line totals based on your business logic:
        /// 1. LineAmount = Rate * Quantity
        /// 2. DiscountAmount = LineAmount * DiscountPercent / 100
        /// 3. DiscountedAmount = LineAmount - DiscountAmount
        /// 4. If Inclusive: TaxAmount = 0 (tax already in rate), LineTotal = DiscountedAmount
        /// 5. If Exclusive: TaxAmount = DiscountedAmount * TaxPercent / 100, LineTotal = DiscountedAmount + TaxAmount
        /// </summary>
        private static (decimal LineAmount, decimal DiscountAmount, decimal TaxAmount, decimal LineTotal) CalculatePurchaseLine(
            decimal rate, 
            decimal quantity, 
            decimal taxPercent, 
            decimal discountPercent,
            bool isTaxInclusive = false)
        {
            // Step 1: Calculate base line amount (rate * quantity)
            var lineAmount = RoundCurrency(rate * quantity);
            
            // Step 2: Calculate discount amount
            var discountAmount = RoundCurrency(lineAmount * discountPercent / 100m);
            
            // Step 3: Apply discount
            var discountedAmount = RoundCurrency(lineAmount - discountAmount);

            if (isTaxInclusive)
            {
                // Tax Inclusive: Rate already includes tax, no additional tax to add
                // TaxAmount = 0 (no extra tax), LineTotal = discountedAmount (same as input, tax already in it)
                return (lineAmount, discountAmount, 0m, discountedAmount);
            }
            else
            {
                // Tax Exclusive: Tax is added on top of rate
                // Step 4: Calculate tax on discounted amount
                var taxAmount = RoundCurrency(discountedAmount * taxPercent / 100m);
                
                // Step 5: Calculate final line total
                var lineTotal = RoundCurrency(discountedAmount + taxAmount);

                return (lineAmount, discountAmount, taxAmount, lineTotal);
            }
        }

        private static decimal RoundCurrency(decimal value)
            => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        private sealed record TaxBreakup(decimal SgstAmount, decimal CgstAmount, decimal IgstAmount);

        private static TaxBreakup CalculateTaxBreakup(decimal taxAmount, string taxType)
        {
            var normalizedTax = RoundCurrency(taxAmount);

            // If TaxType is GST, split into SGST and CGST (half each)
            if (taxType == "GST")
            {
                var sgst = RoundCurrency(normalizedTax / 2m);
                var cgst = RoundCurrency(normalizedTax - sgst);
                return new TaxBreakup(sgst, cgst, 0m);
            }

            // If TaxType is IGST, full amount goes to IGST
            return new TaxBreakup(0m, 0m, normalizedTax);
        }

        private static string GenerateNextInvoiceNumber(string? lastInvoiceNumber, string prefix = "INV")
        {
            if (string.IsNullOrWhiteSpace(lastInvoiceNumber))
            {
                return $"{prefix}01";
            }

            var numericPart = new string(lastInvoiceNumber.Where(char.IsDigit).ToArray());
            
            if (int.TryParse(numericPart, out int lastNumber))
            {
                return $"{prefix}{lastNumber + 1:D2}";
            }

            return $"{prefix}01";
        }

        private static int ExtractNumber(string? invoiceNumber)
        {
            if (string.IsNullOrWhiteSpace(invoiceNumber)) return 0;
            var numericPart = new string(invoiceNumber.Where(char.IsDigit).ToArray());
            return int.TryParse(numericPart, out int n) ? n : 0;
        }

        private async Task<string> GenerateBatchNumberAsync(DateTime receivedDate)
        {
            var dateStr = receivedDate.ToString("yyyy-MM-dd");
            var basePrefix = $"BATCH-{dateStr}";
            
            // Get all purchase items with batch numbers for today
            var todaysPurchases = await purchaseRepository.GetByDateRangeAsync(
                receivedDate.Date, 
                receivedDate.Date.AddDays(1).AddSeconds(-1));
            
            var existingBatchNumbers = todaysPurchases
                .SelectMany(p => p.PurchaseItems)
                .Where(pi => pi.BatchNo != null && pi.BatchNo.StartsWith(basePrefix))
                .Select(pi => pi.BatchNo!)
                .ToList();

            if (!existingBatchNumbers.Any())
            {
                return $"{basePrefix}-A";
            }

            // Extract suffix letters and find the next one
            var suffixes = existingBatchNumbers
                .Select(bn => bn.Split('-').LastOrDefault())
                .Where(s => !string.IsNullOrEmpty(s) && s!.Length == 1 && char.IsLetter(s[0]))
                .Select(s => s![0])
                .OrderBy(c => c)
                .ToList();

            if (!suffixes.Any())
            {
                return $"{basePrefix}-A";
            }

            var lastSuffix = suffixes.Last();
            var nextSuffix = lastSuffix == 'Z' ? 'A' : (char)(lastSuffix + 1);
            
            return $"{basePrefix}-{nextSuffix}";
        }

        private static bool IsKeralaGst(string? gstNumber)
        {
            if (string.IsNullOrWhiteSpace(gstNumber))
            {
                return false;
            }

            return gstNumber.Trim().StartsWith("32");
        }

        /// <summary>
        /// Computes the item-master GST-inclusive rates and base values for display.
        /// Mirrors the logic used in ItemService / CategoryService so the snapshot fields
        /// on a purchase line match the item master. Read-only; does not affect any flow.
        /// </summary>
        private static (decimal gstInPurchaseRate, decimal gstInSalesRate, decimal costValue, decimal saleValue)
            CalculateItemMasterGstValues(Item? item)
        {
            if (item == null)
                return (0m, 0m, 0m, 0m);

            decimal tax = item.Tax;
            decimal taxMultiplier = 1 + (tax / 100);

            decimal gstInPurchaseRate, costValue;
            if (item.PurchaseInclusive)
            {
                gstInPurchaseRate = item.PurchaseRate;
                costValue = tax > 0 ? Math.Round(item.PurchaseRate / taxMultiplier, 2) : item.PurchaseRate;
            }
            else
            {
                gstInPurchaseRate = Math.Round(item.PurchaseRate * taxMultiplier, 2);
                costValue = item.PurchaseRate;
            }

            decimal gstInSalesRate, saleValue;
            if (item.SalesInclusive)
            {
                gstInSalesRate = item.SalesRate;
                saleValue = tax > 0 ? Math.Round(item.SalesRate / taxMultiplier, 2) : item.SalesRate;
            }
            else
            {
                gstInSalesRate = Math.Round(item.SalesRate * taxMultiplier, 2);
                saleValue = item.SalesRate;
            }

            return (gstInPurchaseRate, gstInSalesRate, costValue, saleValue);
        }

        private async Task<PurchaseHeaderDto> MapToDto(PurchaseHeader purchase, Branch? branch = null)
        {
            var headerTaxBreakup = CalculateTaxBreakup(purchase.TaxAmount, purchase.TaxType);
            // VAT amount is carried in the Igst bucket internally; expose it as VatAmount only
            var isVatPurchase = purchase.TaxType == "VAT";

            // Get all returns for this purchase
            var purchaseReturns = await purchaseReturnRepository.GetByPurchaseIdAsync(purchase.PurchaseId);
            
            // Build a dictionary of returned quantities per purchase item
            var returnedQuantitiesPerItem = purchaseReturns
                .SelectMany(pr => pr.PurchaseReturnItems)
                .GroupBy(pri => pri.PurchaseItemId)
                .ToDictionary(g => g.Key, g => g.Sum(pri => pri.Quantity));

            // Calculate return financial totals
            var returnSubTotal = purchaseReturns.Sum(pr => pr.SubTotal);
            var returnTaxAmount = purchaseReturns.Sum(pr => pr.TaxAmount);
            var returnGrandTotal = purchaseReturns.Sum(pr => pr.GrandTotal);

            var additionCharges = purchase.OtherCharges + purchase.FreightCharges;
            var invoiceDiscountAmount = RoundCurrency(purchase.SubTotal * purchase.InvoiceDiscountPercentage / 100m);

            return new PurchaseHeaderDto
            {
                PurchaseId = purchase.PurchaseId,
                BranchId = purchase.BranchId ?? 0,
                BranchName = branch?.BranchName ?? string.Empty,
                VendorId = purchase.VendorId,
                VendorName = purchase.Vendor?.VendorName ?? string.Empty,
                InvoiceNumber = purchase.InvoiceNumber,
                InvoiceDate = purchase.InvoiceDate,
                BatchNo = purchase.PurchaseItems.FirstOrDefault()?.BatchNo,
                SubTotal = purchase.SubTotal,
                TaxAmount = purchase.TaxAmount,
                SgstAmount = headerTaxBreakup.SgstAmount,
                CgstAmount = headerTaxBreakup.CgstAmount,
                IgstAmount = isVatPurchase ? 0m : headerTaxBreakup.IgstAmount,
                VatAmount = isVatPurchase ? headerTaxBreakup.IgstAmount : 0m,
                DiscountAmount = purchase.DiscountAmount,
                InvoiceDiscountPercentage = purchase.InvoiceDiscountPercentage,
                InvoiceDiscountAmount = invoiceDiscountAmount,
                AdditionCharges = additionCharges,
                GrandTotal = purchase.GrandTotal + additionCharges - invoiceDiscountAmount,
                ReturnedQuantityTotal = purchase.ReturnedQuantityTotal,
                ReturnSubTotal = returnSubTotal,
                ReturnTaxAmount = returnTaxAmount,
                ReturnGrandTotal = returnGrandTotal,
                FinalSubTotal = purchase.SubTotal - returnSubTotal,
                FinalTaxAmount = purchase.TaxAmount - returnTaxAmount,
                FinalGrandTotal = purchase.GrandTotal + additionCharges - invoiceDiscountAmount - returnGrandTotal,
                PaymentType = purchase.PaymentType,
                PurchaseType = purchase.PurchaseType,
                OtherCharges = purchase.OtherCharges,
                FreightCharges = purchase.FreightCharges,
                TaxType = purchase.TaxType,
                Remarks = purchase.Remarks,
                PurchaseNumber = purchase.PurchaseNumber,
                CreatedDate = purchase.CreatedDate,
                CreatedByUserId = purchase.CreatedByUserId,
                CreatedByUserName = purchase.CreatedByUser?.FullName,
                CreatedByUserEmail = purchase.CreatedByUser?.Email,
                UpdatedByUserId = purchase.UpdatedByUserId,
                UpdatedByUserName = purchase.UpdatedByUser?.FullName,
                UpdatedByUserEmail = purchase.UpdatedByUser?.Email,
                UpdatedAt = purchase.UpdatedAt,
                PurchaseItems = purchase.PurchaseItems.Select(pi =>
                {
                    var lineTaxBreakup = CalculateTaxBreakup(pi.TaxAmount, purchase.TaxType);
                    
                    // Get actual returned quantity for this purchase item
                    var returnedQty = returnedQuantitiesPerItem.TryGetValue(pi.PurchaseItemId, out var qty) ? qty : 0m;

                    // Item master snapshot (read-only, additive fields)
                    var itemMaster = pi.Item;
                    var masterRates = CalculateItemMasterGstValues(itemMaster);

                    return new PurchaseItemDto
                    {
                        PurchaseItemId = pi.PurchaseItemId,
                        ItemId = pi.ItemId,
                        ItemName = pi.Item?.ItemName ?? string.Empty,
                        ItemImageUrl = pi.Item?.ImageUrl,
                        ItemCode = pi.Item?.ItemCode ?? string.Empty,
                        CategoryName = itemMaster?.Category?.CategoryName,
                        BaseUnit = itemMaster?.BaseUnit,
                        Stock = itemMaster?.Stock ?? 0m,
                        GstInSalesRate = masterRates.gstInSalesRate,
                        GstInPurchaseRate = masterRates.gstInPurchaseRate,
                        SaleValue = masterRates.saleValue,
                        CostValue = masterRates.costValue,
                        RegionalName = itemMaster?.RegionalName,
                        Barcode = itemMaster?.Barcode,
                        Quantity = pi.Quantity,
                        ReturnedQuantity = returnedQty,
                        AvailableQuantity = pi.Quantity - returnedQty,
                        Rate = pi.Rate,
                        SaleRate = pi.SaleRate,
                        MRP = pi.MRP,
                        Cost = pi.Cost,
                        CostInc = pi.CostInc,
                        Gross = pi.Gross,
                        DiscountPercent = pi.DiscountPercent,
                        DiscountAmount = pi.DiscountAmount,
                        TaxPercent = pi.TaxPercent,
                        TaxAmount = pi.TaxAmount,
                        SgstAmount = lineTaxBreakup.SgstAmount,
                        CgstAmount = lineTaxBreakup.CgstAmount,
                        IgstAmount = isVatPurchase ? 0m : lineTaxBreakup.IgstAmount,
                        VatAmount = isVatPurchase ? lineTaxBreakup.IgstAmount : 0m,
                        TaxType = purchase.TaxType,
                        LineTotal = pi.LineTotal,
                        BatchNo = pi.BatchNo,
                        ReceivedDate = pi.ReceivedDate,
                        SaleTaxInclusive = pi.SaleTaxInclusive,
                        PurchaseTaxInclusive = pi.PurchaseTaxInclusive,
                        VariantId = pi.VariantId,
                        Multiplier = pi.Multiplier,
                        VariantName = pi.Variant?.Name,
                        SerialNumberAvailable = itemMaster?.SerialNumberAvailable ?? false,
                        SerialNumbers = DeserializeSerialNumbers(pi.SerialNumbersJson)
                    };
                }).ToList()
            };
        }

        public async Task<bool> DeletePurchaseItemAsync(int purchaseItemId)
        {
            var purchaseItem = await purchaseRepository.GetPurchaseItemByIdAsync(purchaseItemId);
            if (purchaseItem == null) return false;

            // Check if there are any purchase return items referencing this purchase item
            // FK constraint on PurchaseReturnItem -> PurchaseItem is NoAction, so we must prevent deletion
            var relatedReturnItems = await db.Set<PurchaseReturnItem>()
                .Where(pri => pri.PurchaseItemId == purchaseItemId)
                .ToListAsync();
            
            if (relatedReturnItems.Any())
            {
                throw new InvalidOperationException(
                    "Cannot delete this purchase item. " +
                    $"There are {relatedReturnItems.Count()} purchase return line(s) referencing this item. " +
                    "Please delete or modify the purchase returns first.");
            }

            // Get the purchase header to recalculate totals
            var purchase = await purchaseRepository.GetByIdAsync(purchaseItem.PurchaseId);
            if (purchase == null) return false;

            // Reduce stock for the deleted item with variant support
            var item = await db.Items
                .Include(i => i.Variants)
                .FirstOrDefaultAsync(i => i.Id == purchaseItem.ItemId);
            if (item != null)
            {
                if (item.HasVariants && purchaseItem.VariantId.HasValue)
                {
                    if (item.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        // Qty variant - reduce parent stock by qty � multiplier
                        item.Stock -= purchaseItem.Quantity * purchaseItem.Multiplier;
                    }
                    else if (item.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        // Feature variant - reduce variant's own stock
                        var variant = item.Variants?.FirstOrDefault(v => v.Id == purchaseItem.VariantId.Value);
                        if (variant != null)
                        {
                            variant.Stock -= purchaseItem.Quantity;
                        }
                    }
                }
                else
                {
                    // Simple item - reduce stock directly
                    item.Stock -= purchaseItem.Quantity;
                }
                await db.SaveChangesAsync();
            }

            // Delete the purchase item
            await purchaseRepository.DeletePurchaseItemAsync(purchaseItemId);

            // Invalidate category cache so POS reflects updated stock
            categoryService.InvalidateCache();

            // Recalculate purchase totals
            var remainingItems = purchase.PurchaseItems.Where(pi => pi.PurchaseItemId != purchaseItemId).ToList();
            
            if (remainingItems.Count == 0)
            {
                // If no items left, delete the entire purchase
                await purchaseRepository.DeleteAsync(purchase.PurchaseId);
            }
            else
            {
                // Recalculate totals
                decimal newSubTotal = 0m;
                decimal newTaxAmount = 0m;

                foreach (var remainingItem in remainingItems)
                {
                    var lineAmount = remainingItem.Quantity * remainingItem.Rate;
                    newSubTotal += lineAmount;
                    newTaxAmount += remainingItem.TaxAmount;
                }

                purchase.SubTotal = RoundCurrency(newSubTotal);
                purchase.TaxAmount = RoundCurrency(newTaxAmount);
                // Note: newSubTotal already has item-level discounts applied
                purchase.GrandTotal = RoundCurrency(newSubTotal + newTaxAmount);

                await purchaseRepository.UpdateAsync(purchase);
            }

            return true;
        }

        public async Task<bool> UpdatePurchaseItemAsync(int purchaseItemId, decimal quantity, decimal rate)
        {
            var purchaseItem = await purchaseRepository.GetPurchaseItemByIdAsync(purchaseItemId);
            if (purchaseItem == null) return false;

            // Get the purchase header
            var purchase = await purchaseRepository.GetByIdAsync(purchaseItem.PurchaseId);
            if (purchase == null) return false;

            // Get the item with variants
            var item = await db.Items
                .Include(i => i.Variants)
                .FirstOrDefaultAsync(i => i.Id == purchaseItem.ItemId);
            if (item == null) return false;

            // Update stock with variant support: remove old quantity and add new quantity
            if (item.HasVariants && purchaseItem.VariantId.HasValue)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                {
                    // Qty variant - update parent stock by (old qty - new qty) � multiplier
                    decimal oldStockEffect = purchaseItem.Quantity * purchaseItem.Multiplier;
                    decimal newStockEffect = quantity * purchaseItem.Multiplier;
                    item.Stock = item.Stock - oldStockEffect + newStockEffect;
                }
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    // Feature variant - update variant's own stock
                    var variant = item.Variants?.FirstOrDefault(v => v.Id == purchaseItem.VariantId.Value);
                    if (variant != null)
                    {
                        variant.Stock = variant.Stock - purchaseItem.Quantity + quantity;
                    }
                }
            }
            else
            {
                // Simple item - update stock directly
                item.Stock = item.Stock - purchaseItem.Quantity + quantity;
            }
            await db.SaveChangesAsync();

            // Calculate new values
            var lineAmount = rate * quantity;
            var taxAmount = RoundCurrency(lineAmount * (purchaseItem.TaxPercent / 100));
            var lineTotal = lineAmount + taxAmount;

            // Update purchase item
            purchaseItem.Quantity = quantity;
            purchaseItem.Rate = rate;
            purchaseItem.TaxAmount = taxAmount;
            purchaseItem.LineTotal = lineTotal;

            // Recalculate purchase header totals
            decimal newSubTotal = 0m;
            decimal newTaxAmount = 0m;

            foreach (var pi in purchase.PurchaseItems)
            {
                var piLineAmount = pi.Quantity * pi.Rate;
                newSubTotal += piLineAmount;
                newTaxAmount += pi.TaxAmount;
            }

            purchase.SubTotal = RoundCurrency(newSubTotal);
            purchase.TaxAmount = RoundCurrency(newTaxAmount);
            // Note: newSubTotal already has item-level discounts applied
            purchase.GrandTotal = RoundCurrency(newSubTotal + newTaxAmount);

            await purchaseRepository.UpdateAsync(purchase);

            // Invalidate category cache so POS reflects updated stock
            categoryService.InvalidateCache();

            return true;
        }

        /// <summary>
        /// Debits Purchase and credits the ledger selected by the purchase payment type.
        /// </summary>
        private async Task CreatePurchaseJournalEntryAsync(
            int purchaseId,
            string invoiceNumber,
            DateTime invoiceDate,
            int? branchId,
            decimal grandTotal,
            string paymentType,
            Vendor vendor,
            Branch? branch)
        {
            var storeId = tenantService.GetCurrentStoreId();

            // Get or create Purchase ledger
            var purchaseLedger = await GetOrCreateLedgerAsync("Purchase", PURCHASE_ACCOUNT_GROUP, storeId, branchId);
            if (purchaseLedger == null)
                throw new InvalidOperationException("Unable to find or create Purchase ledger");

            var creditLedger = paymentType switch
            {
                "Cash" => await GetOrCreateLedgerAsync("Cash", CASH_ACCOUNT_GROUP, storeId, branchId),
                "Credit" => await GetOrCreateVendorLedgerAsync(vendor, storeId, branchId),
                "Bank" or "UPI" when branch != null => await PaymentLedgerResolver.GetOrCreateAsync(
                    db, paymentType, storeId, branch, tenantService.GetCountryCode()),
                _ => throw new InvalidOperationException($"Unable to resolve the ledger for {paymentType} purchases.")
            };
            if (creditLedger == null)
                throw new InvalidOperationException($"Unable to find or create the ledger for {paymentType} purchases.");

            // Create journal entry
            var voucherNo = await GenerateVoucherNoAsync(storeId, branchId);
            var journalEntry = new JournalEntry
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = invoiceDate,
                Description = $"Purchase - {invoiceNumber}",
                ReferenceType = "Purchase",
                ReferenceId = purchaseId,
                CreatedDate = DateTimeHelper.Now(tenantService.GetCountryCode()),
                CreatedByUserId = tenantService.GetCurrentUserId()
            };

            // Debit Purchase A/c (with grand total - full amount including tax)
            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = purchaseLedger.Id,
                DebitAmount = grandTotal,
                CreditAmount = 0,
                Narration = $"Purchase {invoiceNumber}"
            });

            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = creditLedger.Id,
                DebitAmount = 0,
                CreditAmount = grandTotal,
                Narration = paymentType switch
                {
                    "Cash" => $"Cash paid for Purchase {invoiceNumber}",
                    "Credit" => $"Credit Purchase from {vendor.VendorName} - {invoiceNumber}",
                    _ => $"Paid by {paymentType} for Purchase {invoiceNumber}"
                }
            });

            db.JournalEntries.Add(journalEntry);
            await db.SaveChangesAsync();
        }

        private async Task<string> GenerateVoucherNoAsync(int? storeId, int? branchId)
        {
            var lastEntry = await db.JournalEntries
                .Where(j => j.StoreId == storeId && j.BranchId == branchId)
                .OrderByDescending(j => j.Id)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (lastEntry != null && !string.IsNullOrEmpty(lastEntry.VoucherNo))
            {
                var parts = lastEntry.VoucherNo.Split('-');
                if (parts.Length > 0 && int.TryParse(parts[^1], out int lastNumber))
                {
                    nextNumber = lastNumber + 1;
                }
            }

            return $"PUR-{nextNumber:D6}";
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

            // If account group doesn't exist, create it automatically
            if (accountGroup == null)
            {
                var category = accountGroupName switch
                {
                    "Purchase" => Domain.Enums.AccountGroupCategory.Expense,
                    "Cash" => Domain.Enums.AccountGroupCategory.Asset,
                    "Sales" => Domain.Enums.AccountGroupCategory.Income,
                    _ => Domain.Enums.AccountGroupCategory.Expense
                };
                var groupCode = accountGroupName.ToUpperInvariant().Replace(" ", "");

                accountGroup = new AccountGroup
                {
                    GroupCode = groupCode,
                    GroupName = accountGroupName,
                    BaseGroupId = 0,
                    Category = category,
                    StoreId = storeId,
                    CreatedDate = DateTimeHelper.Now(tenantService.GetCountryCode())
                };
                db.AccountGroups.Add(accountGroup);
                await db.SaveChangesAsync();
            }

            // Generate ledger code
            var ledgerCode = await GenerateLedgerCodeAsync(ledgerTitle, storeId);

            // Create ledger for the specific branch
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
                var existingLedger = await db.Ledgers.FindAsync(vendor.LedgerId.Value);
                // Update branchId if it's null (vendor created without branch context)
                if (existingLedger != null && existingLedger.BranchId == null && branchId.HasValue)
                {
                    existingLedger.BranchId = branchId;
                    db.Ledgers.Update(existingLedger);
                    await db.SaveChangesAsync();
                }
                return existingLedger;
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

            // If no vendor/supplier group found, create one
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

            // Create vendor ledger for the specific branch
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
        /// Format: PREFIX-XXXX (e.g., CASH-0001, PUR-0001, VND-0001)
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

        public async Task<PurchaseDayBookResponseDto> GetPurchaseDayBookAsync(PurchaseDayBookRequestDto request)
        {
            var storeId = tenantService.GetCurrentStoreId();
            
            // Build query with filters
            var query = db.PurchaseHeaders
                .Include(p => p.Vendor)
                .Where(p => p.StoreId == storeId)
                .Where(p => p.InvoiceDate >= request.FromDate.Date && p.InvoiceDate <= request.ToDate.Date.AddDays(1).AddTicks(-1));

            if (request.VendorId.HasValue && request.VendorId.Value > 0)
            {
                query = query.Where(p => p.VendorId == request.VendorId.Value);
            }

            if (request.BranchId.HasValue && request.BranchId.Value > 0)
            {
                query = query.Where(p => p.BranchId == request.BranchId.Value);
            }

            if (!string.IsNullOrWhiteSpace(request.PurchaseType) && !request.PurchaseType.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(p => p.PurchaseType == request.PurchaseType);
            }

            var purchases = await query.OrderBy(p => p.InvoiceDate).ThenBy(p => p.InvoiceNumber).ToListAsync();

            var items = new List<PurchaseDayBookDto>();

            foreach (var purchase in purchases)
            {
                var vendor = purchase.Vendor;
                
                // Calculate gross amount (SubTotal + TaxAmount)
                var grossAmount = purchase.SubTotal + purchase.TaxAmount;
                
                // Calculate bill amount (GrandTotal after discount)
                var billAmount = purchase.GrandTotal;
                
                // Calculate round off (difference between calculated and actual bill amount)
                var calculatedTotal = purchase.SubTotal + purchase.TaxAmount - purchase.DiscountAmount;
                var roundOff = billAmount - calculatedTotal;

                var paymentType = purchase.PaymentType.Trim().ToUpperInvariant();

                items.Add(new PurchaseDayBookDto
                {
                    InvoiceDate = purchase.InvoiceDate,
                    InvoiceType = "LocalPurchase",
                    InvoiceNo = purchase.InvoiceNumber,
                    RefNo = null, // Reference number if available
                    MOP = purchase.PaymentType,
                    VendorCode = vendor?.VendorCode ?? string.Empty,
                    VendorName = vendor?.VendorName ?? string.Empty,
                    GSTIN = vendor?.GstNumber,
                    TaxType = purchase.TaxType,
                    ContactNo = vendor?.MobileNumber,
                    Remarks = purchase.Remarks,
                    EmailId = vendor?.Email,
                    Address = vendor?.Address,
                    GrossAmount = RoundCurrency(grossAmount),
                    Discount = RoundCurrency(purchase.DiscountAmount),
                    TaxableAmount = RoundCurrency(purchase.SubTotal),
                    Exempted = 0m, // Non-taxable items exempted amount
                    TaxAmount = RoundCurrency(purchase.TaxAmount),
                    RoundOff = RoundCurrency(roundOff),
                    CashDiscount = 0m, // Cash discount if any
                    CashAmount = paymentType == "CASH" ? RoundCurrency(billAmount) : 0m,
                    CardAmount = 0m, // Card payment not tracked separately
                    CreditAmount = paymentType == "CREDIT" ? RoundCurrency(billAmount) : 0m,
                    BankAmount = paymentType == "BANK" ? RoundCurrency(billAmount) : 0m,
                    UpiAmount = paymentType == "UPI" ? RoundCurrency(billAmount) : 0m,
                    BillAmount = RoundCurrency(billAmount)
                });
            }

            // Calculate summary
            var summary = new PurchaseDayBookSummaryDto
            {
                TotalGrossAmount = RoundCurrency(items.Sum(i => i.GrossAmount)),
                TotalDiscount = RoundCurrency(items.Sum(i => i.Discount)),
                TotalTaxableAmount = RoundCurrency(items.Sum(i => i.TaxableAmount)),
                TotalExempted = RoundCurrency(items.Sum(i => i.Exempted)),
                TotalTaxAmount = RoundCurrency(items.Sum(i => i.TaxAmount)),
                TotalRoundOff = RoundCurrency(items.Sum(i => i.RoundOff)),
                TotalCashDiscount = RoundCurrency(items.Sum(i => i.CashDiscount)),
                TotalCashAmount = RoundCurrency(items.Sum(i => i.CashAmount)),
                TotalCardAmount = RoundCurrency(items.Sum(i => i.CardAmount)),
                TotalCreditAmount = RoundCurrency(items.Sum(i => i.CreditAmount)),
                TotalBankAmount = RoundCurrency(items.Sum(i => i.BankAmount)),
                TotalUpiAmount = RoundCurrency(items.Sum(i => i.UpiAmount)),
                TotalBillAmount = RoundCurrency(items.Sum(i => i.BillAmount)),
                TotalRecords = items.Count
            };

            return new PurchaseDayBookResponseDto
            {
                Items = items,
                Summary = summary
            };
        }

        public async Task<PurchaseItemDetailsResponseDto> GetPurchaseItemDetailsAsync(PurchaseItemDetailsRequestDto request)
        {
            var storeId = tenantService.GetCurrentStoreId();

            // Build query with filters
            var query = db.PurchaseItems
                .Include(pi => pi.PurchaseHeader)
                    .ThenInclude(ph => ph!.Vendor)
                .Include(pi => pi.Item)
                .Include(pi => pi.Variant)
                .Where(pi => pi.PurchaseHeader != null && pi.PurchaseHeader.StoreId == storeId);

            // Apply optional filters
            if (request.BranchId.HasValue && request.BranchId.Value > 0)
            {
                query = query.Where(pi => pi.PurchaseHeader!.BranchId == request.BranchId.Value);
            }

            if (request.ItemId.HasValue && request.ItemId.Value > 0)
            {
                query = query.Where(pi => pi.ItemId == request.ItemId.Value);
            }

            if (request.VendorId.HasValue && request.VendorId.Value > 0)
            {
                query = query.Where(pi => pi.PurchaseHeader!.VendorId == request.VendorId.Value);
            }

            if (request.FromDate.HasValue)
            {
                query = query.Where(pi => pi.PurchaseHeader!.InvoiceDate >= request.FromDate.Value.Date);
            }

            if (request.ToDate.HasValue)
            {
                query = query.Where(pi => pi.PurchaseHeader!.InvoiceDate <= request.ToDate.Value.Date.AddDays(1).AddTicks(-1));
            }

            if (!string.IsNullOrWhiteSpace(request.PurchaseType) && !request.PurchaseType.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(pi => pi.PurchaseHeader!.PurchaseType == request.PurchaseType);
            }

            var purchaseItems = await query
                .OrderBy(pi => pi.PurchaseHeader!.InvoiceDate)
                .ThenBy(pi => pi.PurchaseHeader!.InvoiceNumber)
                .ToListAsync();

            var items = purchaseItems.Select(pi => new PurchaseItemDetailsDto
            {
                InvDate = pi.PurchaseHeader!.InvoiceDate,
                InvNo = pi.PurchaseHeader.InvoiceNumber,
                VendorCode = pi.PurchaseHeader.Vendor?.VendorCode ?? string.Empty,
                VendorName = pi.PurchaseHeader.Vendor?.VendorName ?? string.Empty,
                ItemCode = pi.Item?.ItemCode ?? string.Empty,
                ItemName = pi.Item?.ItemName ?? string.Empty,
                VariantId = pi.VariantId,
                VariantName = pi.Variant?.Name,
                Price = RoundCurrency(pi.Rate),
                Quantity = pi.Quantity,
                TotalAmount = RoundCurrency(pi.LineTotal)
            }).ToList();

            // Calculate summary
            var summary = new PurchaseItemDetailsSummaryDto
            {
                TotalQuantity = items.Sum(i => i.Quantity),
                TotalAmount = RoundCurrency(items.Sum(i => i.TotalAmount)),
                TotalRecords = items.Count
            };

            return new PurchaseItemDetailsResponseDto
            {
                Items = items,
                Summary = summary
            };
        }

        public async Task<PurchaseCategoryDetailsResponseDto> GetPurchaseCategoryDetailsAsync(PurchaseCategoryDetailsRequestDto request)
        {
            var storeId = tenantService.GetCurrentStoreId();

            // Build query with filters
            var query = db.PurchaseItems
                .Include(pi => pi.PurchaseHeader)
                .Include(pi => pi.Item)
                    .ThenInclude(i => i!.Category)
                .Include(pi => pi.Item)
                    .ThenInclude(i => i!.Manufacturer)
                .Include(pi => pi.Variant)
                .Where(pi => pi.PurchaseHeader != null && pi.PurchaseHeader.StoreId == storeId);

            // Apply optional filters
            if (request.BranchId.HasValue && request.BranchId.Value > 0)
            {
                query = query.Where(pi => pi.PurchaseHeader!.BranchId == request.BranchId.Value);
            }

            if (request.CategoryId.HasValue && request.CategoryId.Value > 0)
            {
                query = query.Where(pi => pi.Item != null && pi.Item.CategoryId == request.CategoryId.Value);
            }

            if (request.FromDate.HasValue)
            {
                query = query.Where(pi => pi.PurchaseHeader!.InvoiceDate >= request.FromDate.Value.Date);
            }

            if (request.ToDate.HasValue)
            {
                query = query.Where(pi => pi.PurchaseHeader!.InvoiceDate <= request.ToDate.Value.Date.AddDays(1).AddTicks(-1));
            }

            if (!string.IsNullOrWhiteSpace(request.PurchaseType) && !request.PurchaseType.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(pi => pi.PurchaseHeader!.PurchaseType == request.PurchaseType);
            }

            var purchaseItems = await query.ToListAsync();

            // Group by ItemId and VariantId to separate different variants
            var groupedItems = purchaseItems
                .GroupBy(pi => new { pi.ItemId, pi.VariantId })
                .Select(g => {
                    var firstItem = g.First();
                    var totalQuantity = g.Sum(pi => pi.Quantity);
                    var totalAmount = g.Sum(pi => pi.LineTotal);
                    var avgPrice = totalQuantity > 0 ? totalAmount / totalQuantity : firstItem.Rate;
                    
                    return new PurchaseCategoryDetailsDto
                    {
                        ItemCode = firstItem.Item?.ItemCode ?? string.Empty,
                        ItemName = firstItem.Item?.ItemName ?? string.Empty,
                        VariantId = firstItem.VariantId,
                        VariantName = firstItem.Variant?.Name,
                        Category = firstItem.Item?.Category?.CategoryName ?? string.Empty,
                        Manufacturer = firstItem.Item?.Manufacturer?.Name ?? string.Empty,
                        Price = RoundCurrency(avgPrice),
                        Quantity = totalQuantity,
                        TotalAmount = RoundCurrency(totalAmount)
                    };
                })
                .OrderBy(i => i.ItemCode)
                .ToList();

            // Calculate summary
            var summary = new PurchaseCategoryDetailsSummaryDto
            {
                TotalQuantity = groupedItems.Sum(i => i.Quantity),
                TotalAmount = RoundCurrency(groupedItems.Sum(i => i.TotalAmount)),
                TotalRecords = groupedItems.Count
            };

            return new PurchaseCategoryDetailsResponseDto
            {
                Items = groupedItems,
                Summary = summary
            };
        }

        public async Task<PurchaseManufacturerDetailsResponseDto> GetPurchaseManufacturerDetailsAsync(PurchaseManufacturerDetailsRequestDto request)
        {
            var storeId = tenantService.GetCurrentStoreId();

            // Build query with filters
            var query = db.PurchaseItems
                .Include(pi => pi.PurchaseHeader)
                .Include(pi => pi.Item)
                    .ThenInclude(i => i!.Category)
                .Include(pi => pi.Item)
                    .ThenInclude(i => i!.Manufacturer)
                .Include(pi => pi.Variant)
                .Where(pi => pi.PurchaseHeader != null && pi.PurchaseHeader.StoreId == storeId);

            // Apply optional filters
            if (request.BranchId.HasValue && request.BranchId.Value > 0)
            {
                query = query.Where(pi => pi.PurchaseHeader!.BranchId == request.BranchId.Value);
            }

            if (request.ManufacturerId.HasValue && request.ManufacturerId.Value > 0)
            {
                query = query.Where(pi => pi.Item!.ManufacturerId == request.ManufacturerId.Value);
            }

            if (request.FromDate.HasValue)
            {
                query = query.Where(pi => pi.PurchaseHeader!.InvoiceDate >= request.FromDate.Value.Date);
            }

            if (request.ToDate.HasValue)
            {
                query = query.Where(pi => pi.PurchaseHeader!.InvoiceDate <= request.ToDate.Value.Date.AddDays(1).AddTicks(-1));
            }

            if (!string.IsNullOrWhiteSpace(request.PurchaseType) && !request.PurchaseType.Equals("all", StringComparison.OrdinalIgnoreCase))
            {
                query = query.Where(pi => pi.PurchaseHeader!.PurchaseType == request.PurchaseType);
            }

            var purchaseItems = await query.ToListAsync();

            // Group by ItemId and VariantId to separate different variants
            var groupedItems = purchaseItems
                .GroupBy(pi => new { pi.ItemId, pi.VariantId })
                .Select(g => {
                    var firstItem = g.First();
                    var totalQuantity = g.Sum(pi => pi.Quantity);
                    var totalAmount = g.Sum(pi => pi.LineTotal);
                    var avgPrice = totalQuantity > 0 ? totalAmount / totalQuantity : firstItem.Rate;
                    
                    return new PurchaseManufacturerDetailsDto
                    {
                        ItemCode = firstItem.Item?.ItemCode ?? string.Empty,
                        ItemName = firstItem.Item?.ItemName ?? string.Empty,
                        VariantId = firstItem.VariantId,
                        VariantName = firstItem.Variant?.Name,
                        Category = firstItem.Item?.Category?.CategoryName ?? string.Empty,
                        Manufacturer = firstItem.Item?.Manufacturer?.Name ?? string.Empty,
                        Price = RoundCurrency(avgPrice),
                        Quantity = totalQuantity,
                        TotalAmount = RoundCurrency(totalAmount)
                    };
                })
                .OrderBy(i => i.ItemCode)
                .ToList();

            // Calculate summary
            var summary = new PurchaseManufacturerDetailsSummaryDto
            {
                TotalQuantity = groupedItems.Sum(i => i.Quantity),
                TotalAmount = RoundCurrency(groupedItems.Sum(i => i.TotalAmount)),
                TotalRecords = groupedItems.Count
            };

            return new PurchaseManufacturerDetailsResponseDto
            {
                Items = groupedItems,
                Summary = summary
            };
        }
    }
}
