using BillingManagementSystem.Application.Dtos.Invoice;
using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Application.Dtos.ServiceRegisterEntry;
using BillingManagementSystem.Application.Exceptions;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class PosService : IPosService
    {
        private readonly BillingManagementSystem.Infrastructure.ApplicationDbContext _db;
        private readonly ITenantService _tenantService;
        private readonly IInvoicePdfService _pdfService;
        private readonly IHttpContextAccessor? _httpContextAccessor;

        // Constants for ledger account group names
        private const string SALES_ACCOUNT_GROUP = "Sales";
        private const string TAX_COLLECTED_ACCOUNT_GROUP = "Tax Collected";
        private const string CASH_ACCOUNT_GROUP = "Cash";
        private const string BANK_ACCOUNT_GROUP = "Bank";
        private const string CURRENT_ASSET_GROUP = "Current Asset";
        private const string INDIRECT_EXPENSES_GROUP = "Indirect Expenses";
        private const string INDIRECT_INCOME_GROUP = "Indirect Income";

        /// <summary>
        /// Checks if the payment method is a split payment.
        /// Frontend may send "Other" or "Split Payment" for split payments.
        /// </summary>
        private static bool IsSplitPayment(string? paymentMethod)
        {
            if (string.IsNullOrEmpty(paymentMethod)) return false;
            return paymentMethod.Equals("Other", StringComparison.OrdinalIgnoreCase) ||
                   paymentMethod.Equals("Split Payment", StringComparison.OrdinalIgnoreCase);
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

        private static void ValidateSerialNumbersForSale(Item item, SaleItemDto saleItem)
        {
            var serialNumbers = NormalizeSerialNumbers(saleItem.SerialNumbers);

            if (!item.SerialNumberAvailable)
            {
                saleItem.SerialNumbers = null;
                return;
            }

            if (saleItem.Quantity != Math.Truncate(saleItem.Quantity))
                throw new SaleValidationException($"Serial-tracked item '{item.ItemName}' must have whole number quantity.");

            var requiredCount = (int)saleItem.Quantity;
            if (requiredCount <= 0)
                throw new SaleValidationException($"Serial-tracked item '{item.ItemName}' must have quantity greater than zero.");

            if (serialNumbers == null || serialNumbers.Count != requiredCount)
                throw new SaleValidationException($"Item '{item.ItemName}' requires exactly {requiredCount} serial numbers.");

            saleItem.SerialNumbers = serialNumbers;
        }

        /// <summary>
        /// Validates that the provided serial numbers exist in the inventory pool
        /// (variant's SerialNumbersJson for Feature variants, item's SerialNumbersJson for simple items)
        /// and removes them from the pool upon sale.
        /// </summary>
        private static void ConsumeSerialNumbersFromInventory(Item dbItem, ItemVariant? variant, List<string> serialNumbers)
        {
            if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Feature)
            {
                var pool = DeserializeSerialNumbers(variant.SerialNumbersJson) ?? new List<string>();
                foreach (var serial in serialNumbers)
                {
                    if (!pool.Any(s => s.Equals(serial, StringComparison.OrdinalIgnoreCase)))
                        throw new SaleValidationException(
                            $"Serial number '{serial}' for variant '{variant.Name}' of '{dbItem.ItemName}' is not available in stock.");
                }
                var remaining = pool
                    .Where(s => !serialNumbers.Any(sold => sold.Equals(s, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                variant.SerialNumbersJson = remaining.Count > 0 ? SerializeSerialNumbers(remaining) : null;
            }
            else
            {
                var pool = DeserializeSerialNumbers(dbItem.SerialNumbersJson) ?? new List<string>();
                foreach (var serial in serialNumbers)
                {
                    if (!pool.Any(s => s.Equals(serial, StringComparison.OrdinalIgnoreCase)))
                        throw new SaleValidationException(
                            $"Serial number '{serial}' for item '{dbItem.ItemName}' is not available in stock.");
                }
                var remaining = pool
                    .Where(s => !serialNumbers.Any(sold => sold.Equals(s, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                dbItem.SerialNumbersJson = remaining.Count > 0 ? SerializeSerialNumbers(remaining) : null;
            }
        }

        /// <summary>
        /// Restores serial numbers back to the inventory pool when a sale is reversed/deleted.
        /// </summary>
        private static void RestoreSerialNumbersToInventory(Item dbItem, ItemVariant? variant, string? serialNumbersJson)
        {
            if (string.IsNullOrWhiteSpace(serialNumbersJson)) return;
            var soldSerials = DeserializeSerialNumbers(serialNumbersJson);
            if (soldSerials == null || soldSerials.Count == 0) return;

            if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Feature)
            {
                var existing = DeserializeSerialNumbers(variant.SerialNumbersJson) ?? new List<string>();
                existing.AddRange(soldSerials.Where(s => !existing.Any(e => e.Equals(s, StringComparison.OrdinalIgnoreCase))));
                variant.SerialNumbersJson = SerializeSerialNumbers(existing);
            }
            else
            {
                var existing = DeserializeSerialNumbers(dbItem.SerialNumbersJson) ?? new List<string>();
                existing.AddRange(soldSerials.Where(s => !existing.Any(e => e.Equals(s, StringComparison.OrdinalIgnoreCase))));
                dbItem.SerialNumbersJson = SerializeSerialNumbers(existing);
            }
        }

        public PosService(BillingManagementSystem.Infrastructure.ApplicationDbContext db, ITenantService tenantService, IInvoicePdfService pdfService, IHttpContextAccessor? httpContextAccessor = null)
        {
            _db = db;
            _tenantService = tenantService;
            _pdfService = pdfService;
            _httpContextAccessor = httpContextAccessor;
        }

        // Stashes change details for the current request so the activity-log filter can persist them.
        private void StashActivityChanges(string? changes, decimal? amountBefore, decimal? amountAfter)
        {
            var items = _httpContextAccessor?.HttpContext?.Items;
            if (items == null) return;
            items["ActivityChanges"] = changes;
            items["ActivityAmountBefore"] = amountBefore;
            items["ActivityAmountAfter"] = amountAfter;
        }

        public async Task<IEnumerable<PosItemDto>> GetItemsAsync()
        {
            // Mock data for testing integration
            return new List<PosItemDto>
            {
                new PosItemDto { Id = 1, Name = "Item A", Barcode = "123456", Price = 100, Stock = 10 },
                new PosItemDto { Id = 2, Name = "Item B", Barcode = "789012", Price = 200, Stock = 5 },
                new PosItemDto { Id = 3, Name = "Item C", Barcode = "345678", Price = 150, Stock = 8 }
            };
        }

        public async Task<PosItemDto?> GetItemByBarcodeAsync(string barcode)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            
            // First, search in parent items
            var item = await _db.Items
                .FilterByTenant(_tenantService)
                .Include(i => i.Variants!.Where(v => v.IsActive))
                .FirstOrDefaultAsync(i => i.Barcode == barcode);

            if (item != null)
            {
                return MapItemToPosDto(item, null);
            }

            // If not found, search in variants
            var variant = await _db.ItemVariants
                .Where(v => v.StoreId == storeId)
                .Include(v => v.Item)
                .ThenInclude(i => i!.Variants!.Where(v => v.IsActive))
                .FirstOrDefaultAsync(v => v.Barcode == barcode && v.IsActive);

            if (variant?.Item != null)
            {
                return MapItemToPosDto(variant.Item, variant);
            }

            return null;
        }

        /// <summary>
        /// Maps an Item (and optionally a specific variant) to PosItemDto
        /// </summary>
        private PosItemDto MapItemToPosDto(Item item, ItemVariant? matchedVariant)
        {
            var dto = new PosItemDto
            {
                Id = item.Id,
                Name = item.ItemName,
                Barcode = item.Barcode ?? string.Empty,
                Price = item.SalesRate,
                Stock = item.Stock,
                SerialNumberAvailable = item.SerialNumberAvailable,
                VariantType = item.VariantType,
                BaseUnit = item.BaseUnit,
                HasVariants = item.HasVariants
            };

            // If a specific variant was matched (by barcode), include variant info
            if (matchedVariant != null)
            {
                dto.Variants = new List<PosVariantDto>
                {
                    new PosVariantDto
                    {
                        Id = matchedVariant.Id,
                        Name = matchedVariant.Name,
                        Multiplier = matchedVariant.Multiplier,
                        Price = item.VariantType == Domain.Enums.VariantType.Feature 
                            ? (matchedVariant.SaleRate ?? matchedVariant.Price ?? item.SalesRate)
                            : (matchedVariant.Price ?? item.SalesRate * matchedVariant.Multiplier),
                        Stock = item.VariantType == Domain.Enums.VariantType.Feature 
                            ? matchedVariant.Stock 
                            : item.Stock,
                        Barcode = matchedVariant.Barcode
                    }
                };
            }
            else if (item.HasVariants && item.Variants != null && item.Variants.Any())
            {
                // Include all variants for the item
                var variants = new List<PosVariantDto>();
                
                // For Qty variants, add base unit first
                if (item.VariantType == Domain.Enums.VariantType.Qty)
                {
                    var baseUnitName = item.BaseUnit ?? item.Unit ?? "Base";
                    variants.Add(new PosVariantDto
                    {
                        Id = 0,
                        Name = $"1{baseUnitName}",
                        Multiplier = 1,
                        Price = item.SalesRate,
                        Stock = item.Stock,
                        Barcode = item.Barcode
                    });
                }

                // Add other variants
                foreach (var v in item.Variants.OrderBy(v => v.SortOrder).ThenBy(v => v.Name))
                {
                    variants.Add(new PosVariantDto
                    {
                        Id = v.Id,
                        Name = v.Name,
                        Multiplier = v.Multiplier,
                        Price = item.VariantType == Domain.Enums.VariantType.Feature 
                            ? (v.SaleRate ?? v.Price ?? item.SalesRate)
                            : (v.Price ?? item.SalesRate * v.Multiplier),
                        Stock = item.VariantType == Domain.Enums.VariantType.Feature 
                            ? v.Stock 
                            : item.Stock,
                        Barcode = v.Barcode
                    });
                }

                dto.Variants = variants;
            }

            return dto;
        }

        public async Task<SaleDetailsDto?> GetSaleByBillNoAsync(string billNo)
        {
            var sale = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(h => h.SalesItems!)
                .ThenInclude(i => i.Item)
                .Include(h => h.SalesItems!)
                .ThenInclude(i => i.Variant)
                .Include(h => h.PaymentDetails)
                .Include(h => h.CreatedByUser)
                .Include(h => h.Staff)
                .FirstOrDefaultAsync(h => h.BillNo == billNo);
            if (sale == null) return null;

            // Get branch name if BranchId exists
            string? branchName = null;
            if (sale.BranchId.HasValue)
            {
                var branch = await _db.Branches
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(b => b.Id == sale.BranchId.Value);
                branchName = branch?.BranchName;
            }

            // Get returned quantities for this invoice
            var returnedItems = await _db.SalesReturnItems
                .Include(sri => sri.SalesReturnHeader)
                .Where(sri => sri.SalesReturnHeader != null && sri.SalesReturnHeader.InvoiceId == sale.Id)
                .GroupBy(sri => sri.ItemId)
                .Select(g => new { ItemId = g.Key, TotalReturned = g.Sum(x => x.Quantity) })
                .ToDictionaryAsync(x => x.ItemId, x => x.TotalReturned);

            var customerName = string.Empty;
            string? customerPhone = null;
            if (sale.CustomerId.HasValue)
            {
                var customer = await _db.Customers.FirstOrDefaultAsync(c => c.Id == sale.CustomerId);
                customerName = customer?.Name ?? string.Empty;
                customerPhone = customer?.MobileNumber;
            }

            string? vendorName = null;
            string? vendorPhone = null;
            if (sale.VendorId.HasValue)
            {
                var vendor = await _db.Vendors.FirstOrDefaultAsync(v => v.Id == sale.VendorId);
                vendorName = vendor?.VendorName;
                vendorPhone = vendor?.MobileNumber;
                // Fallback so receipts that only read customerName/customerPhone still show the party
                if (string.IsNullOrEmpty(customerName))
                {
                    customerName = vendorName ?? string.Empty;
                    customerPhone = vendorPhone;
                }
            }

            // Calculate items with MRP and savings — always recalculate tax/amount from item master SalesInclusive
            decimal recalcSubtotal = 0m, recalcTax = 0m, recalcTotal = 0m;

            var items = sale.SalesItems?.Select(i => {
                var baseMrp = i.Item?.MRP ?? 0;

                // For Qty variants, apply multiplier to MRP
                // For Feature variants, use variant's own MRP if available
                decimal mrp;
                if (i.Item?.VariantType == Domain.Enums.VariantType.Qty && i.Multiplier != 1)
                    mrp = Math.Round(baseMrp * i.Multiplier, 2);
                else if (i.Item?.VariantType == Domain.Enums.VariantType.Feature && i.Variant != null)
                    mrp = i.Variant.MRP ?? baseMrp;
                else
                    mrp = baseMrp;

                // Recalculate tax/amount using stored GstType from sale item (respects what was used at sale time),
                // falling back to item master SalesInclusive only if GstType wasn't stored
                var salesInclusive = !string.IsNullOrEmpty(i.GstType)
                    ? i.GstType.Equals("Inclusive", StringComparison.OrdinalIgnoreCase)
                    : (i.Item?.SalesInclusive ?? false);
                var taxPercent = i.TaxPercent;
                var grossAmount = i.Rate * i.Quantity;

                // Stored rate is the sale rate the user entered:
                //   Inclusive items: rate already contains tax → extract base by dividing
                //   Exclusive items: rate IS the base (tax is separate) → use as-is
                var baseAmount = salesInclusive
                    ? Math.Round(grossAmount / (1 + taxPercent / 100m), 2)
                    : grossAmount;

                // Display rate is always the stored sale rate (inclusive or exclusive as entered)
                var displayRate = i.Rate;

                var savings = (mrp - displayRate) * i.Quantity;
                if (savings < 0) savings = 0;

                var discountAmount = Math.Round(baseAmount * (i.DiscountPercent / 100m), 2);
                var taxableAmount = baseAmount - discountAmount;
                var lineTax = Math.Round(taxableAmount * taxPercent / 100m, 2, MidpointRounding.AwayFromZero);
                var lineTotal = Math.Round(taxableAmount + lineTax, 2, MidpointRounding.AwayFromZero);

                recalcSubtotal += Math.Round(taxableAmount, 2);
                recalcTax += lineTax;
                recalcTotal += lineTotal;

                return new SaleItemDetailsDto
                {
                    ItemId = i.ItemId ?? 0,
                    ItemName = i.Item != null ? i.Item.ItemName : i.CustomItemName ?? string.Empty,
                    RegionalName = i.Item?.RegionalName,
                    SalesInclusive = salesInclusive,
                    HSNCode = i.Item?.HSNCode,
                    Quantity = i.Quantity,
                    ReturnedQuantity = i.ItemId.HasValue && returnedItems.ContainsKey(i.ItemId.Value) ? returnedItems[i.ItemId.Value] : 0,
                    MRP = mrp,
                    Rate = displayRate,
                    SalesRate = i.SalesRate > 0 ? i.SalesRate : (i.Item?.SalesRate ?? 0),
                    Savings = savings,
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = taxPercent,
                    Tax = lineTax,
                    Amount = lineTotal,
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantName ?? i.Variant?.Name,
                    SerialNumbers = DeserializeSerialNumbers(i.SerialNumbersJson),
                    RemainingSerialNumbers = i.VariantId.HasValue && i.Variant != null
                        ? DeserializeSerialNumbers(i.Variant.SerialNumbersJson)
                        : (i.Item != null ? DeserializeSerialNumbers(i.Item.SerialNumbersJson) : null),
                    StaffId = i.StaffId
                };
            }).ToList() ?? new List<SaleItemDetailsDto>();

            // Populate staff names for item-level staffIds
            var itemStaffIds = items.Where(i => !string.IsNullOrEmpty(i.StaffId)).Select(i => i.StaffId!).Distinct().ToList();
            if (itemStaffIds.Count > 0)
            {
                var staffNames = await _db.Users
                    .Where(u => itemStaffIds.Contains(u.Id))
                    .Select(u => new { u.Id, Name = u.FullName ?? u.UserName })
                    .ToDictionaryAsync(u => u.Id, u => u.Name);
                foreach (var item in items)
                {
                    if (!string.IsNullOrEmpty(item.StaffId) && staffNames.TryGetValue(item.StaffId, out var name))
                        item.StaffName = name;
                }
            }

            recalcSubtotal = Math.Round(recalcSubtotal, 2);
            recalcTax = Math.Round(recalcTax, 2);
            recalcTotal = Math.Round(recalcTotal, 2);

            // Recalculate CGST/SGST/IGST/VAT (IGST and VAT are single-bucket; GST and legacy values split)
            var taxType = sale.TaxType ?? "GST";
            decimal recalcCgst = 0m, recalcSgst = 0m, recalcIgst = 0m, recalcVat = 0m;
            if (taxType.Equals("IGST", StringComparison.OrdinalIgnoreCase))
                recalcIgst = recalcTax;
            else if (taxType.Equals("VAT", StringComparison.OrdinalIgnoreCase))
                recalcVat = recalcTax;
            else
            {
                recalcCgst = Math.Round(recalcTax / 2m, 2);
                recalcSgst = recalcTax - recalcCgst;
            }

            // Apply invoice discount to recalculated total
            decimal cashDiscountAmount = 0m;
            var invoiceDiscountPercent = sale.InvoiceDiscountPercent;
            if (invoiceDiscountPercent > 0m)
            {
                cashDiscountAmount = Math.Round(recalcTotal * (invoiceDiscountPercent / 100m), 2);
                recalcTotal = Math.Round(recalcTotal - cashDiscountAmount, 2);
            }

            // Apply invoice items discount to recalculated total (applied to subtotal only)
            decimal invoiceDiscountAmount = 0m;
            var invoiceItemsDiscountPercent = sale.InvoiceItemsDiscountPercent;
            if (invoiceItemsDiscountPercent > 0m)
            {
                invoiceDiscountAmount = Math.Round(recalcSubtotal * (invoiceItemsDiscountPercent / 100m), 2);
                recalcTotal = Math.Round(recalcTotal - invoiceDiscountAmount, 2);
            }

            // Service charge is part of Total for sales saved since it was added to the total.
            // Older bills stored it for display only, so add it only when the saved Total includes it.
            if (sale.ServiceCharge > 0m && (sale.Total ?? 0m) - recalcTotal >= sale.ServiceCharge - 0.01m)
                recalcTotal = Math.Round(recalcTotal + sale.ServiceCharge, 2);

            // Calculate total savings
            var totalSavings = items.Sum(i => i.Savings);

            // Get store details
            var storeId = _tenantService.GetCurrentStoreId();
            var store = storeId.HasValue 
                ? await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value)
                : null;

            // Get payment services for UPI ID
            var paymentServices = storeId.HasValue
                ? await _db.PaymentServices
                    .FirstOrDefaultAsync(ps => ps.StoreId == storeId.Value && ps.BranchId == sale.BranchId)
                  ?? await _db.PaymentServices
                    .FirstOrDefaultAsync(ps => ps.StoreId == storeId.Value && ps.BranchId == null)
                : null;

            // Build store details
            var storeDetails = store != null ? new StoreDetailsDto
            {
                StoreName = store.StoreName,
                Logo = store.Logo,
                Address = store.Address,
                City = store.City,
                Phone = store.Phone,
                Email = store.Email,
                GSTIN = store.GSTIN,
                UpiId = paymentServices?.UpiId,
                BankAccountNumber = paymentServices?.BankAccountNumber
            } : null;

            // Generate barcode data (Bill Number for human readability)
            var barcodeData = sale.BillNo ?? string.Empty;

            // Generate UPI QR code data (UPI deep link format)
            string? qrCodeData = null;
            if (!string.IsNullOrEmpty(paymentServices?.UpiId) && sale.Total.HasValue && sale.Total.Value > 0)
            {
                // UPI QR code format: upi://pay?pa={upiId}&pn={payeeName}&am={amount}&tn={transactionNote}&cu=INR
                var payeeName = Uri.EscapeDataString(store?.StoreName ?? "Store");
                var transactionNote = Uri.EscapeDataString($"Invoice {sale.BillNo}");
                qrCodeData = $"upi://pay?pa={paymentServices.UpiId}&pn={payeeName}&am={recalcTotal:F2}&tn={transactionNote}&cu=INR";
            }

            // Resolve selected ice production sub-racks (stored as comma-separated ids) to id + name
            List<IceProductionRackItemDto>? iceProductionRack = null;
            if (!string.IsNullOrWhiteSpace(sale.IceProductionRack))
            {
                var rackIds = sale.IceProductionRack
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .Select(x => int.TryParse(x, out var id) ? id : (int?)null)
                    .Where(x => x.HasValue)
                    .Select(x => x!.Value)
                    .ToList();

                if (rackIds.Count > 0)
                {
                    var subRackNames = await _db.SubRacks
                        .Where(s => rackIds.Contains(s.SubRackId))
                        .ToDictionaryAsync(s => s.SubRackId, s => s.SubRackName);

                    iceProductionRack = rackIds
                        .Select(id => new IceProductionRackItemDto
                        {
                            SubRackId = id,
                            SubRackName = subRackNames.TryGetValue(id, out var name) ? name : string.Empty
                        })
                        .ToList();
                }
            }

            return new SaleDetailsDto
            {
                Id = sale.Id,
                CustomerId = sale.CustomerId,
                CustomerName = customerName,
                CustomerPhone = customerPhone,
                VendorId = sale.VendorId,
                VendorName = vendorName,
                VendorPhone = vendorPhone,
                BillNo = sale.BillNo ?? string.Empty,
                BillDates = sale.BillDates ?? DateTime.Now,
                BranchId = sale.BranchId,
                BranchName = branchName,
                PaymentMethod = sale.PaymentMethod ?? string.Empty,
                PaymentDetails = sale.PaymentDetails?.Count > 0 
                    ? sale.PaymentDetails.Select(pd => new PaymentDetailResponseDto
                    {
                        PaymentMethod = pd.PaymentMethod,
                        Amount = pd.Amount
                    }).ToList()
                    : null,
                Subtotal = recalcSubtotal,
                Tax = recalcTax,
                Total = recalcTotal,
                Discount = sale.Discount,
                CashDiscountAmount = cashDiscountAmount,
                InvoiceDiscountAmount = invoiceDiscountAmount,
                InvoiceDiscountPercent = sale.InvoiceDiscountPercent,
                InvoiceItemsDiscountPercent = sale.InvoiceItemsDiscountPercent,
                TaxType = taxType,
                CgstAmount = recalcCgst,
                SgstAmount = recalcSgst,
                IgstAmount = recalcIgst,
                VatAmount = recalcVat,
                CashGiven = sale.CashGiven,
                BalanceGiven = sale.BalanceGiven,
                TotalInWords = ConvertAmountToWords(recalcTotal),
                Status = sale.Status,
                CreatedByUserId = sale.CreatedByUserId,
                CreatedByUserName = sale.CreatedByUser?.FullName,
                CreatedByUserEmail = sale.CreatedByUser?.Email,
                StaffId = sale.StaffId,
                StaffName = sale.Staff?.FullName,
                TotalSavings = totalSavings,
                TransportMode = sale.TransportMode,
                VehicleNumber = sale.VehicleNumber,
                DeliveryLocation = sale.DeliveryLocation,
                DeliveryDate = sale.DeliveryDate,
                ServiceCharge = sale.ServiceCharge,
                IceProductionRack = iceProductionRack,
                Items = items,
                StoreDetails = storeDetails,
                BarcodeData = barcodeData,
                QrCodeData = qrCodeData
            };
        }

        public async Task<IEnumerable<PosCustomerDto>> GetCustomersAsync()
        {
            // Mock data for testing integration
            return new List<PosCustomerDto>
            {
                new PosCustomerDto { Id = 1, Name = "Customer X" },
                new PosCustomerDto { Id = 2, Name = "Customer Y" },
                new PosCustomerDto { Id = 3, Name = "Customer Z" }
            };
        }

        public async Task<PosSaleResultDto> ProcessSaleAsync(SaleDto sale)
        {
            const int maxRetries = 3;
            int retryCount = 0;

            while (retryCount < maxRetries)
            {
                using var transaction = await _db.Database.BeginTransactionAsync();
                try
                {
                    var result = await ProcessSaleInternalAsync(sale);
                    await transaction.CommitAsync();
                    return result;
                }
                catch (Microsoft.EntityFrameworkCore.DbUpdateException ex) 
                    when (ex.InnerException?.Message.Contains("duplicate", StringComparison.OrdinalIgnoreCase) == true ||
                          ex.InnerException?.Message.Contains("unique", StringComparison.OrdinalIgnoreCase) == true)
                {
                    // Race condition: another transaction inserted the same BillNo
                    await transaction.RollbackAsync();
                    retryCount++;
                    
                    if (retryCount >= maxRetries)
                    {
                        return new PosSaleResultDto
                        {
                            Success = false,
                            Message = "Unable to generate unique invoice number. Please try again."
                        };
                    }
                    
                    // Small delay before retry to reduce collision chance
                    await Task.Delay(50 * retryCount);
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    string errorMsg = ex.Message;
                    if (ex.InnerException != null)
                    {
                        errorMsg += " | Inner: " + ex.InnerException.Message;
                    }
                    return new PosSaleResultDto
                    {
                        Success = false,
                        Message = errorMsg
                    };
                }
            }

            return new PosSaleResultDto
            {
                Success = false,
                Message = "Unable to process sale after multiple attempts."
            };
        }

        public async Task<PosSaleResultDto> UpdateSaleAsync(int saleId, SaleDto sale)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                var result = await UpdateSaleInternalAsync(saleId, sale);
                await transaction.CommitAsync();
                return result;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                string errorMsg = ex.Message;
                if (ex.InnerException != null)
                    errorMsg += " | Inner: " + ex.InnerException.Message;
                return new PosSaleResultDto
                {
                    Success = false,
                    Message = errorMsg
                };
            }
        }

        public async Task<PosSaleResultDto> DeleteSaleAsync(int saleId)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                // 1. Fetch existing sale with items and payment details
                var existingHeader = await _db.SalesHeaders
                    .Include(s => s.SalesItems)
                    .Include(s => s.PaymentDetails)
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(s => s.Id == saleId);

                if (existingHeader == null)
                    return new PosSaleResultDto { Success = false, Message = $"Sale with ID {saleId} not found." };

                if (existingHeader.Status == Domain.Enums.InvoiceStatus.FullyReturned)
                    return new PosSaleResultDto { Success = false, Message = "Cannot delete a fully returned sale." };

                if (existingHeader.Status == Domain.Enums.InvoiceStatus.PartiallyReturned)
                    return new PosSaleResultDto { Success = false, Message = "Cannot delete a sale with returns. Please reverse the returns first." };

                // Hard DB check: ensure no sales return records exist (race condition safety)
                var hasReturns = await _db.SalesReturnHeaders
                    .AnyAsync(sr => sr.InvoiceId == saleId);
                if (hasReturns)
                    return new PosSaleResultDto { Success = false, Message = "Cannot delete a sale that has return records. Please reverse the returns first." };

                int? branchId = existingHeader.BranchId;
                var storeId = existingHeader.StoreId;

                // 1b. Reset KotHeader references and cancel KOT
                var relatedKots = await _db.KotHeaders
                    .Where(k => k.SalesHeaderId == saleId)
                    .ToListAsync();
                foreach (var kot in relatedKots)
                {
                    kot.SalesHeaderId = null;
                    kot.Status = Domain.Enums.KotStatus.Cancelled;
                    kot.GenerateBillStatus = false;
                    kot.PaymentStatus = Domain.Enums.PaymentStatus.Unpaid;
                    kot.PaymentMethod = null;
                    kot.BillDates = null;
                }

                // 1c. Nullify SalesReturn references (FK: InvoiceId)
                var relatedReturns = await _db.SalesReturns
                    .Where(r => r.InvoiceId == saleId)
                    .ToListAsync();
                foreach (var sr in relatedReturns)
                    sr.InvoiceId = null;

                // 2. Reverse stock and FIFO batches
                if (existingHeader.SalesItems != null)
                {
                    foreach (var oldItem in existingHeader.SalesItems)
                    {
                        await UpdateSaleInternalAsync_ReverseStock(oldItem, branchId);
                    }
                }

                // 3. Remove journal entries
                var journalEntries = await _db.JournalEntries
                    .Include(j => j.Details)
                    .Where(j => j.ReferenceType == "Sales" && j.ReferenceId == saleId && j.StoreId == storeId)
                    .ToListAsync();

                foreach (var je in journalEntries)
                {
                    _db.JournalEntryDetails.RemoveRange(je.Details);
                    _db.JournalEntries.Remove(je);
                }

                // 4. Reverse customer total purchases
                decimal oldTotal = existingHeader.Total ?? 0m;
                if (existingHeader.CustomerId.HasValue)
                {
                    var customer = await _db.Customers
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(c => c.Id == existingHeader.CustomerId.Value);
                    if (customer != null)
                    {
                        customer.TotalPurchases -= oldTotal;
                        _db.Customers.Update(customer);
                    }
                }

                // 5. Remove payment details
                if (existingHeader.PaymentDetails != null && existingHeader.PaymentDetails.Any())
                {
                    _db.PaymentDetails.RemoveRange(existingHeader.PaymentDetails);
                }

                // 5b. Remove invoice payments (receipt voucher allocations)
                var invoicePayments = await _db.InvoicePayments
                    .Where(ip => ip.InvoiceId == saleId)
                    .ToListAsync();
                if (invoicePayments.Any())
                {
                    _db.InvoicePayments.RemoveRange(invoicePayments);
                }

                // 5c. Revert quotation conversion if this sale was created from a quotation
                var linkedQuotation = await _db.QuotationHeaders
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(q => q.ConvertedSaleId == saleId && q.IsConvertedToSale);
                if (linkedQuotation != null)
                {
                    linkedQuotation.IsConvertedToSale = false;
                    linkedQuotation.ConvertedSaleId = null;
                    linkedQuotation.ConvertedAt = null;
                    _db.QuotationHeaders.Update(linkedQuotation);
                }

                // 6. Log cancellation before removing
                _db.Set<Domain.Models.CancellationLog>().Add(new Domain.Models.CancellationLog
                {
                    StoreId = existingHeader.StoreId,
                    BranchId = existingHeader.BranchId,
                    Type = "InvoiceDelete",
                    InvoiceNumber = existingHeader.InvoiceNumber,
                    Amount = existingHeader.Total ?? 0m,
                    CancelledByUserId = _tenantService.GetCurrentUserId(),
                    CancelledAt = Domain.Helpers.DateTimeHelper.Now(_tenantService.GetCountryCode())
                });

                // 7. Remove sales items
                if (existingHeader.SalesItems != null)
                {
                    _db.SalesItems.RemoveRange(existingHeader.SalesItems);
                }

                // 8. Remove the sales header itself
                _db.SalesHeaders.Remove(existingHeader);

                await _db.SaveChangesAsync();
                await transaction.CommitAsync();

                // 8. Clean up generated PDF (after commit, non-critical)
                try
                {
                    if (!string.IsNullOrEmpty(existingHeader.BillNo))
                        await _pdfService.DeletePdfAsync(existingHeader.BillNo);
                }
                catch { /* PDF cleanup is non-critical */ }

                return new PosSaleResultDto
                {
                    Success = true,
                    Message = $"Invoice {existingHeader.BillNo} deleted successfully.",
                    BillNo = existingHeader.BillNo ?? ""
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                var innerMsg = ex.InnerException?.Message;
                return new PosSaleResultDto
                {
                    Success = false,
                    Message = $"Failed to delete sale: {ex.Message}{(innerMsg != null ? $" | Inner: {innerMsg}" : "")}"
                };
            }
        }

        private async Task UpdateSaleInternalAsync_ReverseStock(BillingManagementSystem.Domain.Models.SalesItem oldItem, int? branchId)
        {
            var dbItem = await _db.Items
                .Include(i => i.Variants)
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(i => i.Id == oldItem.ItemId);
            if (dbItem == null) return;

            ItemVariant? variant = null;
            if (oldItem.VariantId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                variant = dbItem.Variants.FirstOrDefault(v => v.Id == oldItem.VariantId.Value);

            if (variant != null)
            {
                if (dbItem.VariantType == Domain.Enums.VariantType.Qty)
                {
                    // Restore parent stock: quantity * multiplier
                    dbItem.Stock += oldItem.Quantity * oldItem.Multiplier;
                }
                else if (dbItem.VariantType == Domain.Enums.VariantType.Feature)
                {
                    // Restore variant stock
                    variant.Stock += oldItem.Quantity;
                }
            }
            else
            {
                // Simple item: restore item stock
                dbItem.Stock += oldItem.Quantity;
            }

            // Restore FIFO batches
            await RestoreFifoBatchesAsync(
                oldItem.ItemId ?? 0, oldItem.Quantity,
                _tenantService.GetCurrentStoreId(), branchId,
                oldItem.CostRate, oldItem.VariantId);

            // Restore serial numbers back to inventory pool
            RestoreSerialNumbersToInventory(dbItem, variant, oldItem.SerialNumbersJson);
        }

        private async Task<PosSaleResultDto> UpdateSaleInternalAsync(int saleId, SaleDto sale)
        {
            // 1. Fetch existing sale with items and payment details
            var existingHeader = await _db.SalesHeaders
                .Include(s => s.SalesItems)
                .Include(s => s.PaymentDetails)
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(s => s.Id == saleId);

            if (existingHeader == null)
                return new PosSaleResultDto { Success = false, Message = $"Sale with ID {saleId} not found." };

            if (existingHeader.Status == Domain.Enums.InvoiceStatus.FullyReturned)
                return new PosSaleResultDto { Success = false, Message = "Cannot update a fully returned sale." };

            if (existingHeader.Status == Domain.Enums.InvoiceStatus.PartiallyReturned)
                return new PosSaleResultDto { Success = false, Message = "Cannot update a sale with returns. Please reverse the returns first." };

            // Hard DB check: ensure no sales return records exist for this sale (race condition safety)
            var hasReturns = await _db.SalesReturnHeaders
                .AnyAsync(sr => sr.InvoiceId == saleId);
            if (hasReturns)
                return new PosSaleResultDto { Success = false, Message = "Cannot update a sale that has return records. Please reverse the returns first." };

            if (sale.Items == null || sale.Items.Count == 0)
                throw new SaleValidationException("At least one item is required.");

            await NormalizeSalePartyAsync(sale);

            // Validate items
            foreach (var item in sale.Items)
            {
                if (item.Quantity <= 0)
                    throw new SaleValidationException($"Invalid Quantity for item {item.ItemId}. Must be greater than 0.");
                if (item.Quantity > 999999.999m)
                    throw new SaleValidationException($"Invalid Quantity for item {item.ItemId}. Maximum allowed is 999,999.999.");
                if (item.Rate < 0m)
                    throw new SaleValidationException($"Invalid Rate for item {item.ItemId}. Must be 0 or greater.");
                if (item.DiscountPercent.HasValue && (item.DiscountPercent.Value < 0m || item.DiscountPercent.Value > 100m))
                    throw new SaleValidationException($"Invalid DiscountPercent for item {item.ItemId}. Must be between 0 and 100.");
                if (item.Tax < 0m || item.Tax > 100m)
                    throw new SaleValidationException($"Invalid Tax (percent) for item {item.ItemId}. Must be between 0 and 100.");
            }

            if (sale.InvoiceDiscountPercent.HasValue && (sale.InvoiceDiscountPercent.Value < 0m || sale.InvoiceDiscountPercent.Value > 100m))
                throw new SaleValidationException("Invalid InvoiceDiscountPercent. Must be between 0 and 100.");

            if (sale.InvoiceItemsDiscountPercent.HasValue && (sale.InvoiceItemsDiscountPercent.Value < 0m || sale.InvoiceItemsDiscountPercent.Value > 100m))
                throw new SaleValidationException("Invalid InvoiceItemsDiscountPercent. Must be between 0 and 100.");

            if (IsSplitPayment(sale.PaymentMethod) && (sale.PaymentDetails == null || sale.PaymentDetails.Count == 0))
                throw new PaymentValidationException("PaymentDetails are required when PaymentMethod is 'Split Payment' or 'Other'");

            int? branchId = existingHeader.BranchId;
            var storeId = existingHeader.StoreId;

            var generalSettings = await _db.GeneralSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId);
            bool allowNegativeStock = generalSettings?.NegativeStockEntry ?? true;

            // ===== STEP 2: Reverse old stock and FIFO batches =====
            if (existingHeader.SalesItems != null)
            {
                foreach (var oldItem in existingHeader.SalesItems)
                {
                    await UpdateSaleInternalAsync_ReverseStock(oldItem, branchId);
                }
            }

            // ===== STEP 3: Reverse old journal entries =====
            var oldJournalEntries = await _db.JournalEntries
                .Include(j => j.Details)
                .Where(j => j.ReferenceType == "Sales" && j.ReferenceId == saleId && j.StoreId == storeId)
                .ToListAsync();

            foreach (var je in oldJournalEntries)
            {
                _db.JournalEntryDetails.RemoveRange(je.Details);
                _db.JournalEntries.Remove(je);
            }

            // ===== STEP 4: Reverse customer total purchases =====
            decimal oldTotal = existingHeader.Total ?? 0m;
            if (existingHeader.CustomerId.HasValue)
            {
                var oldCustomer = await _db.Customers
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(c => c.Id == existingHeader.CustomerId.Value);
                if (oldCustomer != null)
                {
                    oldCustomer.TotalPurchases -= oldTotal;
                    _db.Customers.Update(oldCustomer);
                }
            }

            // ===== STEP 5: Remove old payment details =====
            if (existingHeader.PaymentDetails != null && existingHeader.PaymentDetails.Any())
            {
                _db.PaymentDetails.RemoveRange(existingHeader.PaymentDetails);
            }

            // ===== STEP 6: Remove old sales items =====
            if (existingHeader.SalesItems != null)
            {
                _db.SalesItems.RemoveRange(existingHeader.SalesItems);
            }
            await _db.SaveChangesAsync();

            // ===== STEP 7: Recalculate and add new items (same logic as create) =====
            decimal computedSubtotal = 0m;
            decimal computedTax = 0m;
            decimal computedTotal = 0m;
            var salesItems = new List<BillingManagementSystem.Domain.Models.SalesItem>();

            // Pre-validate stock for ALL items before processing (collect all errors at once)
            if (!allowNegativeStock)
            {
                var stockErrors = new List<string>();
                var itemQuantities = new Dictionary<int, decimal>();
                var variantQuantities = new Dictionary<int, decimal>();

                foreach (var item in sale.Items)
                {
                    var dbItem = await _db.Items
                        .Include(i => i.Variants)
                        .FilterByTenant(_tenantService)
                        .AsNoTracking()
                        .FirstOrDefaultAsync(i => i.Id == item.ItemId);
                    if (dbItem == null) continue;
                    if (dbItem.ItemClass == Domain.Enums.ItemClass.Service) continue;

                    var effVariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null;
                    ItemVariant? variant = null;
                    if (effVariantId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                        variant = dbItem.Variants.FirstOrDefault(v => v.Id == effVariantId.Value);

                    var mul = item.Multiplier ?? 1m;
                    if (variant != null)
                    {
                        if (dbItem.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            var needed = item.Quantity * mul;
                            if (!itemQuantities.ContainsKey(dbItem.Id))
                                itemQuantities[dbItem.Id] = 0;
                            itemQuantities[dbItem.Id] += needed;
                        }
                        else if (dbItem.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            if (!variantQuantities.ContainsKey(variant.Id))
                                variantQuantities[variant.Id] = 0;
                            variantQuantities[variant.Id] += item.Quantity;
                        }
                    }
                    else
                    {
                        if (!itemQuantities.ContainsKey(dbItem.Id))
                            itemQuantities[dbItem.Id] = 0;
                        itemQuantities[dbItem.Id] += item.Quantity;
                    }
                }

                foreach (var (itemId, totalNeeded) in itemQuantities)
                {
                    var dbItem = await _db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId);
                    if (dbItem != null && dbItem.Stock < totalNeeded)
                        stockErrors.Add($"{dbItem.ItemName} (need: {totalNeeded}, available: {dbItem.Stock})");
                }
                foreach (var (variantId, totalNeeded) in variantQuantities)
                {
                    var variant = await _db.ItemVariants.Include(v => v.Item).AsNoTracking().FirstOrDefaultAsync(v => v.Id == variantId);
                    if (variant != null && variant.Stock < totalNeeded)
                        stockErrors.Add($"{variant.Name} of {variant.Item?.ItemName ?? "Unknown"} (need: {totalNeeded}, available: {variant.Stock})");
                }

                if (stockErrors.Count > 0)
                    throw new SaleValidationException($"Not enough stock for: {string.Join("; ", stockErrors)}");
            }

            foreach (var item in sale.Items)
            {
                var dbItem = await _db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(i => i.Id == item.ItemId);
                if (dbItem == null)
                    throw new SaleValidationException($"Item {item.ItemId} not found.");

                ValidateSerialNumbersForSale(dbItem, item);

                ItemVariant? variant = null;
                var effectiveVariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null;

                if (effectiveVariantId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                {
                    variant = dbItem.Variants.FirstOrDefault(v => v.Id == effectiveVariantId.Value);
                    if (variant == null)
                        throw new SaleValidationException($"Variant {effectiveVariantId} not found for item {dbItem.ItemName}.");
                }

                // Validate sold serials against inventory pool and remove them
                if (item.SerialNumbers != null && item.SerialNumbers.Count > 0)
                    ConsumeSerialNumbersFromInventory(dbItem, variant, item.SerialNumbers);

                // Stock validation and deduction (skip for Service items)
                var multiplier = item.Multiplier ?? 1m;
                if (dbItem.ItemClass != Domain.Enums.ItemClass.Service)
                {
                    if (variant != null)
                    {
                        if (dbItem.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            var stockToDeduct = item.Quantity * multiplier;
                            if (!allowNegativeStock && dbItem.Stock < stockToDeduct)
                                throw new SaleValidationException($"Not enough stock for {variant.Name} of {dbItem.ItemName}. Available: {dbItem.Stock} {dbItem.BaseUnit ?? dbItem.Unit}");
                            dbItem.Stock -= stockToDeduct;
                        }
                        else if (dbItem.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            if (!allowNegativeStock && variant.Stock < item.Quantity)
                                throw new SaleValidationException($"Not enough stock for {variant.Name} of {dbItem.ItemName}. Available: {variant.Stock}");
                            variant.Stock -= item.Quantity;
                        }
                    }
                    else
                    {
                        if (!allowNegativeStock && dbItem.Stock < item.Quantity)
                            throw new SaleValidationException($"Not enough stock for item {dbItem.ItemName}.");
                        dbItem.Stock -= item.Quantity;
                    }
                }

                // ── Recipe-based raw material stock deduction ──
                // Only deduct if an exact recipe exists for this item+variant combo
                if (dbItem.ItemClass == Domain.Enums.ItemClass.General)
                {
                    var recipeVariantId = item.VariantId.HasValue && item.VariantId.Value > 0
                        ? (int?)item.VariantId.Value
                        : null;

                    var recipe = await _db.Recipes
                        .Include(r => r.RecipeItems)
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(r => r.ItemId == dbItem.Id && r.VariantId == recipeVariantId);

                    if (recipe != null)
                    {
                        foreach (var ri in recipe.RecipeItems)
                        {
                            var rawItem = await _db.Items
                                .FilterByTenant(_tenantService)
                                .FirstOrDefaultAsync(i => i.Id == ri.RawItemId);
                            if (rawItem != null)
                            {
                                var rawQtyToDeduct = ri.Quantity * item.Quantity;
                                if (!allowNegativeStock && rawItem.Stock < rawQtyToDeduct)
                                    throw new SaleValidationException($"Not enough stock for raw material {rawItem.ItemName} (needed: {rawQtyToDeduct}, available: {rawItem.Stock}).");
                                rawItem.Stock -= rawQtyToDeduct;

                                // Log consumption for movement history
                                _db.RecipeConsumptionLogs.Add(new RecipeConsumptionLog
                                {
                                    RawItemId = ri.RawItemId,
                                    SoldItemId = dbItem.Id,
                                    SoldVariantId = recipeVariantId,
                                    QuantityDeducted = rawQtyToDeduct,
                                    Unit = ri.Unit,
                                    BillNo = existingHeader.BillNo,
                                    SalesHeaderId = existingHeader.Id,
                                    ConsumedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                                    StoreId = _tenantService.GetCurrentStoreId(),
                                    BranchId = _tenantService.GetCurrentBranchId()
                                });
                            }
                        }
                    }
                }

                var effectiveRate = item.Rate;
                // Only derive from variant/master pricing when the frontend didn't send an explicit price.
                if (item.Rate <= 0m)
                {
                    if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Feature)
                        effectiveRate = variant.SaleRate ?? variant.Price ?? item.Rate;
                    else if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Qty)
                        effectiveRate = variant.SaleRate ?? variant.Price ?? (dbItem.SalesRate > 0 ? dbItem.SalesRate * multiplier : item.Rate);
                }
                // A positive rate sent by the frontend is always honored so POS users can change the price at sale time.

                var grossAmount = effectiveRate * item.Quantity;
                // Use GstType from request if provided (frontend may convert exclusive to inclusive),
                // otherwise fall back to item master SalesInclusive flag.
                var gstType = !string.IsNullOrEmpty(item.GstType) 
                    ? item.GstType 
                    : (dbItem.SalesInclusive ? "Inclusive" : "Exclusive");

                // Tax percent - Request tax takes highest priority, then variant, then item master
                decimal taxPercent;
                if (item.Tax > 0m)
                {
                    // Frontend sent an explicit tax rate - always trust it
                    taxPercent = item.Tax;
                }
                else if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Feature)
                {
                    // No tax from request - use variant tax if available, else item master
                    taxPercent = (variant.Tax.HasValue && variant.Tax.Value > 0) ? variant.Tax.Value : dbItem.Tax;
                }
                else
                {
                    // No variant - use item master tax
                    taxPercent = dbItem.Tax;
                }

                decimal baseAmount;
                if (gstType?.Equals("Inclusive", StringComparison.OrdinalIgnoreCase) == true)
                    baseAmount = grossAmount / (1 + taxPercent / 100m);
                else
                    baseAmount = grossAmount;

                var discountPercent = Math.Max(0m, item.DiscountPercent ?? 0m);
                var discountAmount = baseAmount * (discountPercent / 100m);
                var taxableAmount = baseAmount - discountAmount;
                var lineTax = RoundCurrency(taxableAmount * taxPercent / 100m);
                var lineTotal = RoundCurrency(taxableAmount + lineTax);

                computedSubtotal += RoundCurrency(taxableAmount);
                computedTax += lineTax;
                computedTotal += lineTotal;

                var fifoCost = await CalculateFifoCostAndDeductAsync(
                    item.ItemId, item.Quantity,
                    storeId, branchId, effectiveVariantId);

                salesItems.Add(new BillingManagementSystem.Domain.Models.SalesItem
                {
                    SalesHeaderId = saleId,
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Rate = effectiveRate,
                    SalesRate = effectiveRate, // User-edited rate on invoice update
                    DiscountPercent = discountPercent,
                    TaxPercent = taxPercent,
                    Tax = lineTax,
                    Amount = lineTotal,
                    CostRate = fifoCost,
                    GstType = gstType ?? "Exclusive",
                    VariantId = effectiveVariantId,
                    Multiplier = multiplier,
                    VariantName = variant?.Name,
                    SerialNumbersJson = SerializeSerialNumbers(item.SerialNumbers),
                    StaffId = item.StaffId
                });
            }

            computedSubtotal = RoundCurrency(computedSubtotal);
            computedTax = RoundCurrency(computedTax);
            computedTotal = RoundCurrency(computedTotal);

            // Apply Invoice Discount
            decimal invoiceDiscountPercent = sale.InvoiceDiscountPercent ?? 0m;
            decimal invoiceDiscountAmount = 0m;
            if (invoiceDiscountPercent > 0m)
            {
                invoiceDiscountAmount = RoundCurrency(computedTotal * (invoiceDiscountPercent / 100m));
                computedTotal = RoundCurrency(computedTotal - invoiceDiscountAmount);
            }

            // Apply Invoice Items Discount (applied to subtotal only)
            decimal invoiceItemsDiscountPercent = sale.InvoiceItemsDiscountPercent ?? 0m;
            if (invoiceItemsDiscountPercent > 0m)
            {
                var itemsDiscountAmount = RoundCurrency(computedSubtotal * (invoiceItemsDiscountPercent / 100m));
                invoiceDiscountAmount = RoundCurrency(invoiceDiscountAmount + itemsDiscountAmount);
                computedTotal = RoundCurrency(computedTotal - itemsDiscountAmount);
            }

            // Service charge is added after the discounts (it is not discounted) and is part of Total.
            // When the client omits it, the saved service charge is kept.
            decimal serviceCharge = sale.ServiceCharge.HasValue
                ? RoundCurrency(Math.Max(0m, sale.ServiceCharge.Value))
                : existingHeader.ServiceCharge;
            computedTotal = RoundCurrency(computedTotal + serviceCharge);

            // Validate split payment total
            if (IsSplitPayment(sale.PaymentMethod))
            {
                var totalPaid = sale.PaymentDetails!.Sum(p => p.Amount);
                if (Math.Abs(totalPaid - computedTotal) > 0.01m)
                    throw new PaymentValidationException($"Total payment amount ({totalPaid}) must equal sale total ({computedTotal})");

                // Validate credit limit for split payment credit portion
                var splitCreditPayment = sale.PaymentDetails!.FirstOrDefault(p =>
                    p.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase));
                if (splitCreditPayment != null && splitCreditPayment.Amount > 0 && !sale.VendorId.HasValue)
                {
                    if (!sale.CustomerId.HasValue)
                        throw new PaymentValidationException("CustomerId or VendorId is required when split payment includes Credit");
                    var splitCustomer = await _db.Customers.FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value)
                        ?? throw new PaymentValidationException($"Customer with ID {sale.CustomerId.Value} not found");
                    if (splitCustomer.CreditLimit > 0)
                    {
                        decimal splitOutstanding = 0;
                        if (splitCustomer.LedgerId.HasValue)
                        {
                            splitOutstanding = await _db.JournalEntryDetails
                                .Include(jed => jed.JournalEntry)
                                .Where(jed => jed.LedgerId == splitCustomer.LedgerId && jed.JournalEntry!.StoreId == storeId)
                                .SumAsync(jed => jed.DebitAmount - jed.CreditAmount);
                        }
                        var splitAvailableCredit = splitCustomer.CreditLimit - splitOutstanding;
                        if (splitCreditPayment.Amount > splitAvailableCredit)
                            throw new PaymentValidationException(
                                $"Insufficient credit for split payment. Available Credit: {splitAvailableCredit:F2}, Credit Amount: {splitCreditPayment.Amount:F2}. " +
                                $"Credit Limit: {splitCustomer.CreditLimit:F2}, Outstanding: {splitOutstanding:F2}");
                    }
                }
            }

            // Validate Commercial Card balance
            if (sale.PaymentMethod.Equals("Commercial Card", StringComparison.OrdinalIgnoreCase))
            {
                if (!sale.CustomerId.HasValue)
                    throw new PaymentValidationException("CustomerId is required for Commercial Card payment");
                var commCardCustomer = await _db.Customers.FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value)
                    ?? throw new PaymentValidationException($"Customer with ID {sale.CustomerId.Value} not found");
                if (commCardCustomer.Balance < computedTotal)
                    throw new PaymentValidationException($"Insufficient balance. Customer balance: {commCardCustomer.Balance:F2}, Required: {computedTotal:F2}");
            }

            // Validate Credit sale limit
            if (sale.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase) && !sale.VendorId.HasValue)
            {
                if (!sale.CustomerId.HasValue)
                    throw new PaymentValidationException("CustomerId or VendorId is required for Credit sales");
                var creditCustomer = await _db.Customers.FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value)
                    ?? throw new PaymentValidationException($"Customer with ID {sale.CustomerId.Value} not found");
                if (creditCustomer.CreditLimit > 0)
                {
                    decimal creditOutstanding = 0;
                    if (creditCustomer.LedgerId.HasValue)
                    {
                        creditOutstanding = await _db.JournalEntryDetails
                            .Include(jed => jed.JournalEntry)
                            .Where(jed => jed.LedgerId == creditCustomer.LedgerId && jed.JournalEntry!.StoreId == storeId)
                            .SumAsync(jed => jed.DebitAmount - jed.CreditAmount);
                    }
                    var creditAvailable = creditCustomer.CreditLimit - creditOutstanding;
                    if (computedTotal > creditAvailable)
                        throw new PaymentValidationException(
                            $"Insufficient credit. Available Credit: {creditAvailable:F2}, Sale Amount: {computedTotal:F2}. " +
                            $"Credit Limit: {creditCustomer.CreditLimit:F2}, Outstanding: {creditOutstanding:F2}");
                }
            }

            // Tax breakdown
            decimal cgstAmt = 0m, sgstAmt = 0m, igstAmt = 0m;
            var taxType = sale.TaxType ?? "IGST";
            if (computedTax > 0m)
            {
                if (taxType.Equals("GST", StringComparison.OrdinalIgnoreCase))
                {
                    cgstAmt = Math.Round(computedTax / 2m, 2);
                    sgstAmt = computedTax - cgstAmt;
                }
                else
                    igstAmt = computedTax;
            }

            // Determine payment status
            var paymentStatus = Domain.Enums.PaymentStatus.NotApplicable;
            decimal paidAmount = 0, balanceAmount = 0;

            if (sale.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase))
            {
                paymentStatus = Domain.Enums.PaymentStatus.Unpaid;
                balanceAmount = computedTotal;
            }
            else if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails != null)
            {
                var creditPayment = sale.PaymentDetails.FirstOrDefault(p =>
                    p.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase));
                if (creditPayment != null && creditPayment.Amount > 0)
                {
                    paymentStatus = Domain.Enums.PaymentStatus.Partial;
                    paidAmount = computedTotal - creditPayment.Amount;
                    balanceAmount = creditPayment.Amount;
                }
                else
                {
                    paymentStatus = Domain.Enums.PaymentStatus.Paid;
                    paidAmount = computedTotal;
                }
            }
            else
            {
                paymentStatus = Domain.Enums.PaymentStatus.Paid;
                paidAmount = computedTotal;
            }

            // Cash balance
            decimal cashGiven = sale.CashGiven;
            decimal balanceGiven = 0;
            if (cashGiven > 0 && cashGiven >= computedTotal)
                balanceGiven = RoundCurrency(cashGiven - computedTotal);

            // ===== STEP 8: Update SalesHeader =====
            // Capture old values (before overwrite) to build a change summary for the activity log.
            var oldPaymentMethod = existingHeader.PaymentMethod;
            var oldBillDate = existingHeader.BillDates ?? existingHeader.InvoiceDate;
            var oldInvoiceDiscountPercent = existingHeader.InvoiceDiscountPercent;

            existingHeader.CustomerId = sale.CustomerId == 0 ? null : sale.CustomerId;
            existingHeader.VendorId = sale.VendorId;
            existingHeader.PaymentMethod = sale.PaymentMethod;
            existingHeader.Subtotal = computedSubtotal;
            existingHeader.Tax = computedTax;
            existingHeader.Total = computedTotal;
            existingHeader.Discount = invoiceDiscountAmount;
            existingHeader.InvoiceDiscountPercent = invoiceDiscountPercent;
            existingHeader.InvoiceItemsDiscountPercent = sale.InvoiceItemsDiscountPercent ?? 0m;
            existingHeader.TaxType = taxType;
            existingHeader.CgstAmount = cgstAmt;
            existingHeader.SgstAmount = sgstAmt;
            existingHeader.IgstAmount = igstAmt;
            if (sale.IceProductionRack != null)
                existingHeader.IceProductionRack = sale.IceProductionRack.Count > 0
                    ? string.Join(",", sale.IceProductionRack)
                    : null;
            var normalizedBillDate = DateTimeHelper.ToLocal(sale.BillDates, _tenantService.GetCountryCode());
            existingHeader.InvoiceDate = normalizedBillDate;
            existingHeader.BillDates = normalizedBillDate;
            existingHeader.PaymentStatus = paymentStatus;
            existingHeader.PaidAmount = paidAmount;
            existingHeader.BalanceAmount = balanceAmount;
            existingHeader.CashGiven = cashGiven;
            existingHeader.BalanceGiven = balanceGiven;
            existingHeader.StaffId = sale.StaffId;
            existingHeader.TransportMode = sale.TransportMode;
            existingHeader.VehicleNumber = sale.VehicleNumber;
            existingHeader.DeliveryLocation = sale.DeliveryLocation;
            existingHeader.DeliveryDate = sale.DeliveryDate;
            existingHeader.ServiceCharge = serviceCharge;
            existingHeader.UpdatedByUserId = _tenantService.GetCurrentUserId();
            existingHeader.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            existingHeader.SalesItems = salesItems;

            await _db.SaveChangesAsync();

            // If this invoice originated from a Service Register entry,
            // mirror invoice item changes back into that entry.
            await SyncServiceRegisterEntryFromInvoiceAsync(existingHeader, salesItems, computedSubtotal, computedTotal);

            // Save new payment details for split payments
            if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails != null)
            {
                foreach (var payment in sale.PaymentDetails)
                {
                    _db.PaymentDetails.Add(new BillingManagementSystem.Domain.Models.PaymentDetail
                    {
                        SalesHeaderId = existingHeader.Id,
                        PaymentMethod = payment.PaymentMethod,
                        Amount = payment.Amount
                    });
                }
                await _db.SaveChangesAsync();
            }

            // Create new journal entry
            await CreateSaleJournalEntryAsync(existingHeader, branchId);

            // Update customer total purchases
            if (sale.CustomerId.HasValue)
            {
                var customer = await _db.Customers
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value);
                if (customer != null)
                {
                    customer.TotalPurchases += computedTotal;
                    _db.Customers.Update(customer);
                    await _db.SaveChangesAsync();
                }
            }

            // Sync PaymentStatus to linked KotHeaders (so delivery listing updates correctly)
            var linkedKots = await _db.KotHeaders
                .Where(k => k.SalesHeaderId == existingHeader.Id)
                .ToListAsync();
            foreach (var kot in linkedKots)
            {
                kot.PaymentStatus = paymentStatus;
                kot.PaymentMethod = sale.PaymentMethod;
                kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }
            if (linkedKots.Count > 0)
                await _db.SaveChangesAsync();

            var changeSummary = BuildSaleChangeSummary(
                oldPaymentMethod, sale.PaymentMethod,
                oldBillDate, normalizedBillDate,
                oldInvoiceDiscountPercent, invoiceDiscountPercent,
                oldTotal, computedTotal);
            StashActivityChanges(changeSummary, oldTotal, computedTotal);

            return new PosSaleResultDto
            {
                Success = true,
                Message = "Sale updated successfully",
                SaleId = existingHeader.Id,
                BillNo = existingHeader.BillNo ?? "",
                Total = computedTotal,
                CashGiven = cashGiven,
                BalanceGiven = balanceGiven
            };
        }

        private async Task SyncServiceRegisterEntryFromInvoiceAsync(
            BillingManagementSystem.Domain.Models.SalesHeader invoiceHeader,
            List<BillingManagementSystem.Domain.Models.SalesItem> updatedSalesItems,
            decimal computedSubtotal,
            decimal computedTotal)
        {
            if (string.IsNullOrWhiteSpace(invoiceHeader.BillNo))
                return;

            var serviceEntry = await _db.ServiceRegisterEntries
                .Include(e => e.Items)
                .FirstOrDefaultAsync(e => e.StoreId == invoiceHeader.StoreId && e.InvoiceBillNo == invoiceHeader.BillNo);

            if (serviceEntry == null)
                return;

            var itemIds = updatedSalesItems
                .Where(i => i.ItemId.HasValue)
                .Select(i => i.ItemId!.Value)
                .Distinct()
                .ToList();

            var itemNameMap = itemIds.Count == 0
                ? new Dictionary<int, string>()
                : await _db.Items
                    .Where(i => itemIds.Contains(i.Id))
                    .Select(i => new { i.Id, i.ItemName })
                    .ToDictionaryAsync(x => x.Id, x => x.ItemName);

            serviceEntry.Items = updatedSalesItems.Select(i => new ServiceRegisterEntryItem
            {
                ItemId = i.ItemId ?? 0,
                ItemName = i.ItemId.HasValue && itemNameMap.TryGetValue(i.ItemId.Value, out var itemName)
                    ? itemName
                    : (i.CustomItemName ?? string.Empty),
                Quantity = i.Quantity,
                Rate = i.Rate,
                Amount = i.Amount,
                Tax = i.TaxPercent,
                SerialNumbersJson = i.SerialNumbersJson
            }).ToList();

            serviceEntry.ItemsTotalAmount = computedSubtotal;
            serviceEntry.TotalAmount = computedTotal;

            await _db.SaveChangesAsync();
        }

        private async Task<PosSaleResultDto> ProcessSaleInternalAsync(SaleDto sale)
        {
            if (sale.Items == null || sale.Items.Count == 0)
                throw new SaleValidationException("At least one item is required.");

            await NormalizeSalePartyAsync(sale);

            // Default BillDates to current IST time if not provided (DateTime default = 0001-01-01)
            if (sale.BillDates == default)
                sale.BillDates = DateTimeHelper.Now(_tenantService.GetCountryCode());
            else
                sale.BillDates = DateTimeHelper.ToLocal(sale.BillDates, _tenantService.GetCountryCode());

            foreach (var item in sale.Items)
            {
                if (item.Quantity <= 0)
                    throw new SaleValidationException($"Invalid Quantity for item {item.ItemId}. Must be greater than 0.");

                // Prevent unreasonably large quantities (max 999,999.999)
                if (item.Quantity > 999999.999m)
                    throw new SaleValidationException($"Invalid Quantity for item {item.ItemId}. Maximum allowed is 999,999.999.");

                if (item.Rate < 0m)
                    throw new SaleValidationException($"Invalid Rate for item {item.ItemId}. Must be 0 or greater.");

                if (item.DiscountPercent.HasValue && (item.DiscountPercent.Value < 0m || item.DiscountPercent.Value > 100m))
                    throw new SaleValidationException($"Invalid DiscountPercent for item {item.ItemId}. Must be between 0 and 100.");

                    // In request payload, Tax represents tax percentage (0..100).
                    if (item.Tax < 0m || item.Tax > 100m)
                        throw new SaleValidationException($"Invalid Tax (percent) for item {item.ItemId}. Must be between 0 and 100.");
                }

                // Validate invoice discount percentage
                if (sale.InvoiceDiscountPercent.HasValue && (sale.InvoiceDiscountPercent.Value < 0m || sale.InvoiceDiscountPercent.Value > 100m))
                    throw new SaleValidationException("Invalid InvoiceDiscountPercent. Must be between 0 and 100.");

                if (sale.InvoiceItemsDiscountPercent.HasValue && (sale.InvoiceItemsDiscountPercent.Value < 0m || sale.InvoiceItemsDiscountPercent.Value > 100m))
                    throw new SaleValidationException("Invalid InvoiceItemsDiscountPercent. Must be between 0 and 100.");

                // Validate split payment if PaymentMethod is "Other" or "Split Payment"
                if (IsSplitPayment(sale.PaymentMethod) && 
                    (sale.PaymentDetails == null || sale.PaymentDetails.Count == 0))
                {
                    throw new PaymentValidationException("PaymentDetails are required when PaymentMethod is 'Split Payment' or 'Other'");
                }

                // Determine BranchId:
                // 1. If provided in request (admin selecting branch), use it
                // 2. Otherwise use current user's branch (branch users)
                // 3. If neither exists, throw error
                int? branchId = sale.BranchId ?? _tenantService.GetCurrentBranchId();
                if (!branchId.HasValue)
                    throw new SaleValidationException("BranchId is required. Please specify which branch this sale belongs to.");

                var branchExists = branchId.Value > 0 && await _db.Branches
                    .FilterByTenant(_tenantService)
                    .AnyAsync(b => b.Id == branchId.Value);
                if (!branchExists)
                    throw new SaleValidationException("The sale branch is unavailable for this store. Refresh the branch list and select the correct branch.");

                // Auto-generate BillNo using the resolved branchId for correct InvoiceSettings lookup
                var saleType = string.IsNullOrEmpty(sale.SaleType) ? "sale" : sale.SaleType.ToLower();
                string billNo = await GenerateBillNoWithRetryAsync(branchId, saleType);

                // Get GeneralSettings to check if negative stock entry is allowed
                var storeId = _tenantService.GetCurrentStoreId();
                var generalSettings = await _db.GeneralSettings
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId.Value);
                bool allowNegativeStock = generalSettings?.NegativeStockEntry ?? true;

                decimal computedSubtotal = 0m;
                decimal computedTax = 0m;
                decimal computedTotal = 0m;
                var salesItems = new List<BillingManagementSystem.Domain.Models.SalesItem>();
                var recipeConsumptionLogs = new List<RecipeConsumptionLog>();

                // Pre-validate stock for ALL items before processing (collect all errors at once)
                if (!allowNegativeStock)
                {
                    var stockErrors = new List<string>();
                    // Aggregate quantities per item/variant to handle duplicates in cart
                    var itemQuantities = new Dictionary<int, decimal>(); // itemId -> total qty needed
                    var variantQuantities = new Dictionary<int, decimal>(); // variantId -> total qty needed

                    foreach (var item in sale.Items)
                    {
                        var dbItem = await _db.Items
                            .Include(i => i.Variants)
                            .FilterByTenant(_tenantService)
                            .AsNoTracking()
                            .FirstOrDefaultAsync(i => i.Id == item.ItemId);
                        if (dbItem == null) continue;
                        if (dbItem.ItemClass == Domain.Enums.ItemClass.Service) continue;

                        var effVariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null;
                        ItemVariant? variant = null;
                        if (effVariantId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                            variant = dbItem.Variants.FirstOrDefault(v => v.Id == effVariantId.Value);

                        var mul = item.Multiplier ?? 1m;
                        if (variant != null)
                        {
                            if (dbItem.VariantType == Domain.Enums.VariantType.Qty)
                            {
                                var needed = item.Quantity * mul;
                                if (!itemQuantities.ContainsKey(dbItem.Id))
                                    itemQuantities[dbItem.Id] = 0;
                                itemQuantities[dbItem.Id] += needed;
                            }
                            else if (dbItem.VariantType == Domain.Enums.VariantType.Feature)
                            {
                                if (!variantQuantities.ContainsKey(variant.Id))
                                    variantQuantities[variant.Id] = 0;
                                variantQuantities[variant.Id] += item.Quantity;
                            }
                        }
                        else
                        {
                            if (!itemQuantities.ContainsKey(dbItem.Id))
                                itemQuantities[dbItem.Id] = 0;
                            itemQuantities[dbItem.Id] += item.Quantity;
                        }
                    }

                    // Check aggregated quantities against stock
                    foreach (var (itemId, totalNeeded) in itemQuantities)
                    {
                        var dbItem = await _db.Items.AsNoTracking().FirstOrDefaultAsync(i => i.Id == itemId);
                        if (dbItem != null && dbItem.Stock < totalNeeded)
                            stockErrors.Add($"{dbItem.ItemName} (need: {totalNeeded}, available: {dbItem.Stock})");
                    }
                    foreach (var (variantId, totalNeeded) in variantQuantities)
                    {
                        var variant = await _db.ItemVariants.Include(v => v.Item).AsNoTracking().FirstOrDefaultAsync(v => v.Id == variantId);
                        if (variant != null && variant.Stock < totalNeeded)
                            stockErrors.Add($"{variant.Name} of {variant.Item?.ItemName ?? "Unknown"} (need: {totalNeeded}, available: {variant.Stock})");
                    }

                    if (stockErrors.Count > 0)
                        throw new SaleValidationException($"Not enough stock for: {string.Join("; ", stockErrors)}");
                }

                foreach (var item in sale.Items)
                {
                    var dbItem = await _db.Items
                        .Include(i => i.Variants)
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(i => i.Id == item.ItemId);
                    if (dbItem == null)
                        throw new SaleValidationException($"Item {item.ItemId} not found.");

                    ValidateSerialNumbersForSale(dbItem, item);

                    // Handle stock deduction based on variant type
                    ItemVariant? variant = null;
                    // VariantId = 0 means base unit (no specific variant), treat as null
                    var effectiveVariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null;
                    
                    if (effectiveVariantId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                    {
                        variant = dbItem.Variants.FirstOrDefault(v => v.Id == effectiveVariantId.Value);
                        if (variant == null)
                            throw new SaleValidationException($"Variant {effectiveVariantId} not found for item {dbItem.ItemName}.");
                    }

                    // Validate sold serials against inventory pool and remove them
                    if (item.SerialNumbers != null && item.SerialNumbers.Count > 0)
                        ConsumeSerialNumbersFromInventory(dbItem, variant, item.SerialNumbers);

                    // Stock validation and deduction (skip for Service items)
                    var multiplier = item.Multiplier ?? 1m;
                    if (dbItem.ItemClass != Domain.Enums.ItemClass.Service)
                    {
                        if (variant != null)
                        {
                            if (dbItem.VariantType == Domain.Enums.VariantType.Qty)
                            {
                                var stockToDeduct = item.Quantity * multiplier;
                                if (!allowNegativeStock && dbItem.Stock < stockToDeduct)
                                    throw new SaleValidationException($"Not enough stock for {variant.Name} of {dbItem.ItemName}. Available: {dbItem.Stock} {dbItem.BaseUnit ?? dbItem.Unit}");
                                dbItem.Stock -= stockToDeduct;
                            }
                            else if (dbItem.VariantType == Domain.Enums.VariantType.Feature)
                            {
                                if (!allowNegativeStock && variant.Stock < item.Quantity)
                                    throw new SaleValidationException($"Not enough stock for {variant.Name} of {dbItem.ItemName}. Available: {variant.Stock}");
                                variant.Stock -= item.Quantity;
                            }
                        }
                        else
                        {
                            if (!allowNegativeStock && dbItem.Stock < item.Quantity)
                                throw new SaleValidationException($"Not enough stock for item {dbItem.ItemName}.");
                            dbItem.Stock -= item.Quantity;
                        }
                    }

                    // ── Recipe-based raw material stock deduction ──
                    // Only deduct if an exact recipe exists for this item+variant combo
                    if (dbItem.ItemClass == Domain.Enums.ItemClass.General)
                    {
                        var recipeVariantId = item.VariantId.HasValue && item.VariantId.Value > 0
                            ? (int?)item.VariantId.Value
                            : null;

                        var recipe = await _db.Recipes
                            .Include(r => r.RecipeItems)
                            .FilterByTenant(_tenantService)
                            .FirstOrDefaultAsync(r => r.ItemId == dbItem.Id && r.VariantId == recipeVariantId);

                        if (recipe != null)
                        {
                            foreach (var ri in recipe.RecipeItems)
                            {
                                var rawItem = await _db.Items
                                    .FilterByTenant(_tenantService)
                                    .FirstOrDefaultAsync(i => i.Id == ri.RawItemId);
                                if (rawItem != null)
                                {
                                    var rawQtyToDeduct = ri.Quantity * item.Quantity;
                                    if (!allowNegativeStock && rawItem.Stock < rawQtyToDeduct)
                                        throw new SaleValidationException($"Not enough stock for raw material {rawItem.ItemName} (needed: {rawQtyToDeduct}, available: {rawItem.Stock}).");
                                    rawItem.Stock -= rawQtyToDeduct;

                                    // Collect consumption log (will be saved after salesHeader is created)
                                    recipeConsumptionLogs.Add(new RecipeConsumptionLog
                                    {
                                        RawItemId = ri.RawItemId,
                                        SoldItemId = dbItem.Id,
                                        SoldVariantId = recipeVariantId,
                                        QuantityDeducted = rawQtyToDeduct,
                                        Unit = ri.Unit,
                                        ConsumedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                                        StoreId = storeId,
                                        BranchId = branchId
                                    });
                                }
                            }
                        }
                    }

                    // Determine effective rate: honor an explicit frontend price; otherwise derive from variant pricing.
                    var effectiveRate = item.Rate;
                    if (item.Rate <= 0m)
                    {
                        if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            // Feature variant: Use variant-level pricing (SaleRate > Price > item.Rate)
                            effectiveRate = variant.SaleRate ?? variant.Price ?? item.Rate;
                        }
                        else if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            // Qty variant: Use variant's SaleRate/Price, or parent SalesRate × multiplier
                            effectiveRate = variant.SaleRate ?? variant.Price ?? (dbItem.SalesRate > 0 ? dbItem.SalesRate * multiplier : item.Rate);
                        }
                    }
                    // A positive rate sent by the frontend is always honored so POS users can change the price at sale time.

                    // Step 1: Gross Amount
                    var grossAmount = effectiveRate * item.Quantity;

                    // Use GstType from request if provided (frontend may convert exclusive to inclusive),
                    // otherwise fall back to item master SalesInclusive flag.
                    var gstType = !string.IsNullOrEmpty(item.GstType) 
                        ? item.GstType 
                        : (dbItem.SalesInclusive ? "Inclusive" : "Exclusive");

                    // Tax percent - Request tax takes highest priority, then variant, then item master
                    decimal taxPercent;
                    if (item.Tax > 0m)
                    {
                        // Frontend sent an explicit tax rate - always trust it
                        taxPercent = item.Tax;
                    }
                    else if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        // No tax from request - use variant tax if available, else item master
                        taxPercent = (variant.Tax.HasValue && variant.Tax.Value > 0) ? variant.Tax.Value : dbItem.Tax;
                    }
                    else
                    {
                        // No variant - use item master tax
                        taxPercent = dbItem.Tax;
                    }

                    // Step 2: Base Amount (Taxable Value Before Discount)
                    decimal baseAmount;
                    if (gstType?.Equals("Inclusive", StringComparison.OrdinalIgnoreCase) == true)
                    {
                        baseAmount = grossAmount / (1 + taxPercent / 100m);
                    }
                    else
                    {
                        baseAmount = grossAmount;
                    }

                    // Step 3: Discount Amount
                    var discountPercent = Math.Max(0m, item.DiscountPercent ?? 0m);
                    var discountAmount = baseAmount * (discountPercent / 100m);

                    // Step 4: Taxable Amount (After Discount)
                    var taxableAmount = baseAmount - discountAmount;

                    // Step 5: Tax Amount
                    var lineTax = RoundCurrency(taxableAmount * taxPercent / 100m);

                    // Step 6: Line Total
                    var lineTotal = RoundCurrency(taxableAmount + lineTax);

                    computedSubtotal += RoundCurrency(taxableAmount);
                    computedTax += lineTax;
                    computedTotal += lineTotal;

                    // Calculate FIFO cost by deducting from oldest batches first
                    var fifoCost = await CalculateFifoCostAndDeductAsync(
                        item.ItemId, 
                        item.Quantity, 
                        _tenantService.GetCurrentStoreId(), 
                        dbItem.BranchId,
                        effectiveVariantId);

                    salesItems.Add(new BillingManagementSystem.Domain.Models.SalesItem
                    {
                        ItemId = item.ItemId,
                        Quantity = item.Quantity,
                        Rate = effectiveRate, // Use the effective rate (variant pricing for Feature variants)
                        SalesRate = effectiveRate != dbItem.SalesRate ? effectiveRate : dbItem.SalesRate,
                        DiscountPercent = discountPercent,
                        TaxPercent = taxPercent,
                        Tax = lineTax,
                        Amount = lineTotal,
                        CostRate = fifoCost, // FIFO weighted cost for this sale
                        GstType = gstType ?? "Exclusive", // Preserve GST type for historical accuracy
                        VariantId = effectiveVariantId, // Store null if base variant (0) was selected
                        Multiplier = multiplier,
                        // Variant name fetched from DB
                        VariantName = variant?.Name,
                        SerialNumbersJson = SerializeSerialNumbers(item.SerialNumbers),
                        StaffId = item.StaffId
                    });
                }

                computedSubtotal = RoundCurrency(computedSubtotal);
                computedTax = RoundCurrency(computedTax);
                computedTotal = RoundCurrency(computedTotal);

                // Apply Invoice Discount (percentage applied to total after all item calculations)
                decimal invoiceDiscountPercent = sale.InvoiceDiscountPercent ?? 0m;
                decimal cashDiscountAmount = 0m;
                decimal invoiceDiscountAmount = 0m;
                if (invoiceDiscountPercent > 0m)
                {
                    // Invoice discount is applied to the total (subtotal + tax)
                    cashDiscountAmount = RoundCurrency(computedTotal * (invoiceDiscountPercent / 100m));
                    invoiceDiscountAmount = cashDiscountAmount;
                    computedTotal = RoundCurrency(computedTotal - cashDiscountAmount);
                }

                // Apply Invoice Items Discount (applied to subtotal only)
                decimal invoiceItemsDiscountPercent = sale.InvoiceItemsDiscountPercent ?? 0m;
                if (invoiceItemsDiscountPercent > 0m)
                {
                    var itemsDiscountAmount = RoundCurrency(computedSubtotal * (invoiceItemsDiscountPercent / 100m));
                    invoiceDiscountAmount = RoundCurrency(invoiceDiscountAmount + itemsDiscountAmount);
                    computedTotal = RoundCurrency(computedTotal - itemsDiscountAmount);
                }

                // Service charge is added after the discounts (it is not discounted) and is part of Total
                decimal serviceCharge = RoundCurrency(Math.Max(0m, sale.ServiceCharge ?? 0m));
                computedTotal = RoundCurrency(computedTotal + serviceCharge);

                // Post-calc validations that depend on totals (for split payments)
                if (IsSplitPayment(sale.PaymentMethod))
                {
                    var totalPaid = sale.PaymentDetails!.Sum(p => p.Amount);
                    var expectedTotal = computedTotal;
                    if (Math.Abs(totalPaid - expectedTotal) > 0.01m) // Allow small rounding difference
                        throw new PaymentValidationException($"Total payment amount ({totalPaid}) must equal sale total ({expectedTotal})");

                    // Validate credit limit if split payment includes Credit
                    var creditPayment = sale.PaymentDetails!.FirstOrDefault(p => 
                        p.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase));
                    
                    // Vendor sales: credit portion is posted to the vendor ledger (no customer credit-limit check)
                    if (creditPayment != null && creditPayment.Amount > 0 && !sale.VendorId.HasValue)
                    {
                        if (!sale.CustomerId.HasValue)
                            throw new PaymentValidationException("CustomerId or VendorId is required when split payment includes Credit");

                        var customer = await _db.Customers
                            .FilterByTenant(_tenantService)
                            .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value);
                        if (customer == null)
                            throw new PaymentValidationException($"Customer with ID {sale.CustomerId.Value} not found");

                        // Ensure customer has a ledger
                        if (!customer.LedgerId.HasValue)
                        {
                            var customerGroup = await _db.AccountGroups
                                .FirstOrDefaultAsync(ag => ag.GroupName == "Customer" && ag.StoreId == null);

                            if (customerGroup != null)
                            {
                                var customerLedgerCode = await GenerateLedgerCodeAsync(storeId);
                                var newLedger = new BillingManagementSystem.Domain.Models.Ledger
                                {
                                    LedgerCode = customerLedgerCode,
                                    StoreId = storeId,
                                    BranchId = branchId,
                                    Title = customer.Name,
                                    AccountGroupId = customerGroup.Id
                                };
                                _db.Ledgers.Add(newLedger);
                                await _db.SaveChangesAsync();

                                customer.LedgerId = newLedger.Id;
                                _db.Customers.Update(customer);
                                await _db.SaveChangesAsync();
                            }
                        }

                        // Calculate current outstanding balance from ledger
                        decimal currentOutstanding = 0;
                        if (customer.LedgerId.HasValue)
                        {
                            currentOutstanding = await _db.JournalEntryDetails
                                .Include(jed => jed.JournalEntry)
                                .Where(jed => jed.LedgerId == customer.LedgerId && jed.JournalEntry!.StoreId == storeId)
                                .SumAsync(jed => jed.DebitAmount - jed.CreditAmount);
                        }

                        // Add opening balance if not already recorded in ledger
                        if (customer.OpeningBalance > 0)
                        {
                            var hasOpeningBalanceEntry = await _db.JournalEntries
                                .Where(je => je.ReferenceType == "OpeningBalance" && je.StoreId == _tenantService.GetCurrentStoreId())
                                .Join(_db.JournalEntryDetails, je => je.Id, jed => jed.JournalEntryId, (je, jed) => jed)
                                .AnyAsync(jed => jed.LedgerId == customer.LedgerId);
                            
                            if (!hasOpeningBalanceEntry)
                            {
                                currentOutstanding += customer.OpeningBalance;
                            }
                        }

                        // Check credit limit for the credit portion only
                        if (customer.CreditLimit > 0)
                        {
                            var availableCredit = customer.CreditLimit - currentOutstanding;
                            if (creditPayment.Amount > availableCredit)
                                throw new PaymentValidationException(
                                    $"Insufficient credit for split payment. Available Credit: {availableCredit:F2}, Credit Amount: {creditPayment.Amount:F2}. " +
                                    $"Credit Limit: {customer.CreditLimit:F2}, Outstanding: {currentOutstanding:F2}");
                        }
                    }
                }

                if (sale.PaymentMethod.Equals("Commercial Card", StringComparison.OrdinalIgnoreCase))
                {
                    if (!sale.CustomerId.HasValue)
                        throw new PaymentValidationException("CustomerId is required for Commercial Card payment");

                    var customer = await _db.Customers
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value);
                    if (customer == null)
                        throw new PaymentValidationException($"Customer with ID {sale.CustomerId.Value} not found");

                    var expectedTotal = computedTotal;
                    if (customer.Balance < expectedTotal)
                        throw new PaymentValidationException($"Insufficient balance. Customer balance: {customer.Balance:F2}, Required: {expectedTotal:F2}");
                }

                // Credit validation for Credit sales (vendor sales are posted to the vendor ledger, no customer credit-limit check)
                if (sale.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase) && !sale.VendorId.HasValue)
                {
                    if (!sale.CustomerId.HasValue)
                        throw new PaymentValidationException("CustomerId or VendorId is required for Credit sales");

                    var customer = await _db.Customers
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value);
                    if (customer == null)
                        throw new PaymentValidationException($"Customer with ID {sale.CustomerId.Value} not found");

                    // Ensure customer has a ledger BEFORE checking balance
                    if (!customer.LedgerId.HasValue)
                    {
                        var customerGroup = await _db.AccountGroups
                            .FirstOrDefaultAsync(ag => ag.GroupName == "Customer" && ag.StoreId == null);

                        if (customerGroup != null)
                        {
                            var customerLedgerCode = await GenerateLedgerCodeAsync(storeId);
                            var newLedger = new BillingManagementSystem.Domain.Models.Ledger
                            {
                                LedgerCode = customerLedgerCode,
                                StoreId = storeId,
                                BranchId = branchId,
                                Title = customer.Name,
                                AccountGroupId = customerGroup.Id
                            };
                            _db.Ledgers.Add(newLedger);
                            await _db.SaveChangesAsync();

                            customer.LedgerId = newLedger.Id;
                            _db.Customers.Update(customer);
                            await _db.SaveChangesAsync();
                        }
                    }

                    // Calculate current outstanding balance from ledger
                    decimal currentOutstanding = 0;
                    if (customer.LedgerId.HasValue)
                    {
                        currentOutstanding = await _db.JournalEntryDetails
                            .Include(jed => jed.JournalEntry)
                            .Where(jed => jed.LedgerId == customer.LedgerId && jed.JournalEntry!.StoreId == storeId)
                            .SumAsync(jed => jed.DebitAmount - jed.CreditAmount);
                    }

                    // Add opening balance if not already recorded in ledger
                    if (customer.OpeningBalance > 0)
                    {
                        // Check if opening balance journal entry exists
                        var hasOpeningBalanceEntry = await _db.JournalEntries
                            .Where(je => je.ReferenceType == "OpeningBalance" && je.StoreId == _tenantService.GetCurrentStoreId())
                            .Join(_db.JournalEntryDetails, je => je.Id, jed => jed.JournalEntryId, (je, jed) => jed)
                            .AnyAsync(jed => jed.LedgerId == customer.LedgerId);
                        
                        if (!hasOpeningBalanceEntry)
                        {
                            currentOutstanding += customer.OpeningBalance;
                        }
                    }

                    var newTotalOutstanding = currentOutstanding + computedTotal;

                    // Check credit limit (if CreditLimit > 0, enforce it)
                    if (customer.CreditLimit > 0)
                    {
                        var availableCredit = customer.CreditLimit - currentOutstanding;
                        if (computedTotal > availableCredit)
                            throw new PaymentValidationException(
                                $"Insufficient credit. Available Credit: {availableCredit:F2}, Sale Amount: {computedTotal:F2}. " +
                                $"Credit Limit: {customer.CreditLimit:F2}, Outstanding: {currentOutstanding:F2}");
                    }
                }

                // Calculate tax breakdown
                decimal cgstAmt = 0m;
                decimal sgstAmt = 0m;
                decimal igstAmt = 0m;
                var taxType = sale.TaxType ?? "IGST";
                
                if (computedTax > 0m)
                {
                    if (taxType.Equals("GST", StringComparison.OrdinalIgnoreCase))
                    {
                        cgstAmt = Math.Round(computedTax / 2m, 2);
                        sgstAmt = computedTax - cgstAmt;
                    }
                    else
                    {
                        igstAmt = computedTax;
                    }
                }

                // Determine payment status based on payment method
                var paymentStatus = Domain.Enums.PaymentStatus.NotApplicable;
                decimal paidAmount = 0;
                decimal balanceAmount = 0;
                
                if (sale.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase))
                {
                    paymentStatus = Domain.Enums.PaymentStatus.Unpaid;
                    balanceAmount = computedTotal;
                }
                else if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails != null)
                {
                    // For split payments, check if there's a credit portion
                    var creditPayment = sale.PaymentDetails.FirstOrDefault(p => 
                        p.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase));
                    
                    if (creditPayment != null && creditPayment.Amount > 0)
                    {
                        paymentStatus = Domain.Enums.PaymentStatus.Partial;
                        paidAmount = computedTotal - creditPayment.Amount; // Cash/Card/UPI portions
                        balanceAmount = creditPayment.Amount; // Credit portion is the balance
                    }
                    else
                    {
                        paymentStatus = Domain.Enums.PaymentStatus.Paid;
                        paidAmount = computedTotal;
                    }
                }
                else
                {
                    paymentStatus = Domain.Enums.PaymentStatus.Paid;
                    paidAmount = computedTotal;
                }

                // Calculate balance given (for cash transactions)
                decimal cashGiven = sale.CashGiven;
                decimal balanceGiven = 0;
                if (cashGiven > 0 && cashGiven >= computedTotal)
                {
                    balanceGiven = RoundCurrency(cashGiven - computedTotal);
                }

                // Create SalesHeader
                var salesHeader = new BillingManagementSystem.Domain.Models.SalesHeader
                {
                    CustomerId = sale.CustomerId == 0 ? null : sale.CustomerId,
                    VendorId = sale.VendorId,
                    PaymentMethod = sale.PaymentMethod,
                    Subtotal = computedSubtotal,
                    Tax = computedTax,
                    Total = computedTotal,
                    Discount = invoiceDiscountAmount,
                    CashDiscount = cashDiscountAmount,
                    InvoiceDiscountPercent = invoiceDiscountPercent,
                    InvoiceItemsDiscountPercent = sale.InvoiceItemsDiscountPercent ?? 0m,
                    TaxType = taxType,
                    CgstAmount = cgstAmt,
                    SgstAmount = sgstAmt,
                    IgstAmount = igstAmt,
                    InvoiceNumber = billNo,
                    InvoiceDate = sale.BillDates,
                    BillNo = billNo,
                    BillDates = sale.BillDates,
                    PaymentStatus = paymentStatus,
                    PaidAmount = paidAmount,
                    BalanceAmount = balanceAmount,
                    CashGiven = cashGiven,
                    BalanceGiven = balanceGiven,
                    StoreId = _tenantService.GetCurrentStoreId(),
                    BranchId = branchId,
                    SaleType = saleType,
                    StaffId = sale.StaffId,
                    TransportMode = sale.TransportMode,
                    VehicleNumber = sale.VehicleNumber,
                    DeliveryLocation = sale.DeliveryLocation,
                    DeliveryDate = sale.DeliveryDate,
                    ServiceCharge = serviceCharge,
                    IceProductionRack = sale.IceProductionRack != null && sale.IceProductionRack.Count > 0
                        ? string.Join(",", sale.IceProductionRack)
                        : null,
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    UpdatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    SalesItems = salesItems
                };

                _db.SalesHeaders.Add(salesHeader);
                await _db.SaveChangesAsync();

                // Save recipe consumption logs with the salesHeader reference
                if (recipeConsumptionLogs.Count > 0)
                {
                    foreach (var log in recipeConsumptionLogs)
                    {
                        log.BillNo = billNo;
                        log.SalesHeaderId = salesHeader.Id;
                    }
                    _db.RecipeConsumptionLogs.AddRange(recipeConsumptionLogs);
                    await _db.SaveChangesAsync();
                }

                // If this sale was converted from a quotation, mark the quotation as converted
                if (sale.QuotationId.HasValue)
                {
                    var quotation = await _db.QuotationHeaders
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(q => q.QuotationId == sale.QuotationId.Value)
                        ?? throw new InvalidOperationException($"Quotation with ID {sale.QuotationId.Value} not found.");

                    if (quotation.IsConvertedToSale)
                        throw new InvalidOperationException(
                            $"Quotation {quotation.QuotationNo} has already been converted to Sale ID {quotation.ConvertedSaleId}.");

                    quotation.IsConvertedToSale = true;
                    quotation.ConvertedSaleId = salesHeader.Id;
                    quotation.ConvertedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                    _db.QuotationHeaders.Update(quotation);
                    await _db.SaveChangesAsync();
                }

                // Save payment details for split payments BEFORE creating journal entry
                if (IsSplitPayment(sale.PaymentMethod) && sale.PaymentDetails != null)
                {
                    foreach (var payment in sale.PaymentDetails)
                    {
                        var paymentDetail = new BillingManagementSystem.Domain.Models.PaymentDetail
                        {
                            SalesHeaderId = salesHeader.Id,
                            PaymentMethod = payment.PaymentMethod,
                            Amount = payment.Amount
                        };
                        _db.PaymentDetails.Add(paymentDetail);
                    }
                    await _db.SaveChangesAsync();
                }

                // Create journal entry for the sale (after payment details are saved)
                await CreateSaleJournalEntryAsync(salesHeader, branchId);

                // Update customer total purchases for ALL sales (regardless of payment method)
                if (sale.CustomerId.HasValue)
                {
                    var customer = await _db.Customers
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value);
                    if (customer != null)
                    {
                        customer.TotalPurchases += computedTotal; // Track all purchases
                        _db.Customers.Update(customer);
                        await _db.SaveChangesAsync();
                    }
                }

                StashActivityChanges($"Added new sale -{salesHeader.BillNo}", computedTotal, computedTotal);

                return new PosSaleResultDto
                {
                    Success = true,
                    Message = "Sale processed",
                    SaleId = salesHeader.Id,
                    BillNo = salesHeader.BillNo,
                    Total = computedTotal,
                    CashGiven = cashGiven,
                    BalanceGiven = balanceGiven
                };
        }

        private static decimal RoundCurrency(decimal value) => Math.Round(value, 2, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Normalizes the sale party (0 → null) and validates that a sale is made to
        /// either a customer or a vendor, never both. For vendor sales, verifies the vendor exists.
        /// </summary>
        private async Task NormalizeSalePartyAsync(SaleDto sale)
        {
            if (sale.CustomerId == 0) sale.CustomerId = null;
            if (sale.VendorId == 0) sale.VendorId = null;

            if (sale.CustomerId.HasValue && sale.VendorId.HasValue)
                throw new SaleValidationException("A sale can be made to either a customer or a vendor, not both. Send only one of CustomerId or VendorId.");

            if (sale.VendorId.HasValue)
            {
                var vendorExists = await _db.Vendors
                    .FilterByTenant(_tenantService)
                    .AnyAsync(v => v.Id == sale.VendorId.Value);
                if (!vendorExists)
                    throw new SaleValidationException($"Vendor with ID {sale.VendorId.Value} not found.");

                if (sale.PaymentMethod.Equals("Commercial Card", StringComparison.OrdinalIgnoreCase))
                    throw new PaymentValidationException("Commercial Card payment is only available for customer sales.");
            }
        }

        /// <summary>
        /// Returns the vendor's ledger id, creating the ledger (under the supplier group) if the vendor has none.
        /// Used so a vendor sale on credit is debited to the vendor's account (reduces what we owe them).
        /// </summary>
        private async Task<int?> GetOrCreateVendorLedgerIdAsync(int vendorId, int? storeId, int? branchId)
        {
            var vendor = await _db.Vendors
                .FilterByTenant(_tenantService)
                .FirstOrDefaultAsync(v => v.Id == vendorId);
            if (vendor == null) return null;
            if (vendor.LedgerId.HasValue) return vendor.LedgerId;

            var supplierGroup = await _db.AccountGroups
                .FirstOrDefaultAsync(ag =>
                    (ag.GroupName == "Supplier" || ag.GroupName == "Suppliers" ||
                     ag.GroupName == "Vendor" || ag.GroupName == "Sundry Creditors" ||
                     ag.GroupName == "Sundry Creditor" || ag.GroupName == "Creditors" ||
                     ag.GroupName == "Accounts Payable") &&
                    (ag.StoreId == null || ag.StoreId == storeId));

            if (supplierGroup == null)
            {
                supplierGroup = new AccountGroup
                {
                    GroupCode = "SUPPLIER",
                    GroupName = "Sundry Creditors",
                    BaseGroupId = 0,
                    Category = Domain.Enums.AccountGroupCategory.Liability,
                    StoreId = storeId,
                    CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                _db.AccountGroups.Add(supplierGroup);
                await _db.SaveChangesAsync();
            }

            var ledger = new BillingManagementSystem.Domain.Models.Ledger
            {
                LedgerCode = await GenerateLedgerCodeAsync(storeId),
                StoreId = storeId,
                BranchId = branchId,
                Title = vendor.VendorName,
                AccountGroupId = supplierGroup.Id
            };
            _db.Ledgers.Add(ledger);
            await _db.SaveChangesAsync();

            vendor.LedgerId = ledger.Id;
            await _db.SaveChangesAsync();
            return ledger.Id;
        }

        // Builds a human-readable summary of changes made to a sale during an update.
        private static string BuildSaleChangeSummary(
            string? oldPaymentMethod, string? newPaymentMethod,
            DateTime? oldBillDate, DateTime? newBillDate,
            decimal oldDiscountPercent, decimal newDiscountPercent,
            decimal oldTotal, decimal newTotal)
        {
            var changes = new List<string>();

            if (!string.Equals(oldPaymentMethod ?? "", newPaymentMethod ?? "", StringComparison.OrdinalIgnoreCase))
                changes.Add($"payment method changed {oldPaymentMethod ?? "N/A"} to {newPaymentMethod ?? "N/A"}");

            if (oldBillDate?.Date != newBillDate?.Date)
                changes.Add($"Bill Date changed {oldBillDate:dd-MM-yyyy} to {newBillDate:dd-MM-yyyy}");

            if (oldDiscountPercent != newDiscountPercent)
            {
                if (oldDiscountPercent == 0m)
                    changes.Add($"invoice discount added {newDiscountPercent:0.##}%");
                else if (newDiscountPercent == 0m)
                    changes.Add($"invoice discount removed (was {oldDiscountPercent:0.##}%)");
                else
                    changes.Add($"invoice discount changed {oldDiscountPercent:0.##}% to {newDiscountPercent:0.##}%");
            }

            if (oldTotal != newTotal)
                changes.Add($"invoice amount changed {oldTotal:0.##} to {newTotal:0.##}");

            return changes.Count == 0 ? "No field changes" : string.Join(", ", changes);
        }

        private static decimal CalculateDiscountAmount(decimal lineBase, decimal? discountPercent)
        {
            var amount = (discountPercent ?? 0m) > 0m
                ? (lineBase * discountPercent!.Value / 100m)
                : 0m;

            if (amount < 0m) amount = 0m;
            if (amount > lineBase) amount = lineBase;
            return RoundCurrency(amount);
        }

        // ─── Generate Invoice From Service Register Entry ─────────────────────────

        /// <summary>
        /// Returns the invoice previously generated for a service register entry.
        /// Returns (Found=false) if the entry doesn't exist,
        /// (Found=true, InvoiceGenerated=false) if no invoice yet,
        /// or (Found=true, InvoiceGenerated=true, Invoice=...) with the full invoice detail.
        /// </summary>
        public async Task<(bool Found, bool InvoiceGenerated, SaleDetailsDto? Invoice)> GetInvoiceForServiceEntryAsync(int entryId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var entry = await _db.ServiceRegisterEntries
                .AsNoTracking()
                .FirstOrDefaultAsync(e => e.Id == entryId && e.StoreId == storeId);

            if (entry == null)
                return (Found: false, InvoiceGenerated: false, Invoice: null);

            if (!entry.InvoiceGenerated || string.IsNullOrEmpty(entry.InvoiceBillNo))
                return (Found: true, InvoiceGenerated: false, Invoice: null);

            var invoice = await GetSaleByBillNoAsync(entry.InvoiceBillNo);
            return (Found: true, InvoiceGenerated: true, Invoice: invoice);
        }

        /// <summary>
        /// Generates the next bill number for a service register invoice.
        /// Takes Math.Max(InvoiceSettings.LastNumber, max from SalesHeaders DB) + 1
        /// so it is always ahead of existing invoices regardless of whether
        /// InvoiceSettings.LastNumber was ever kept in sync.
        /// Persists the new LastNumber inside the caller's transaction so a
        /// failed insert rolls back the counter automatically.
        /// Falls back to store-level InvoiceSettings, then defaults prefix to "SRV".
        /// </summary>
        private async Task<string> GenerateServiceRegisterBillNoAsync(int branchId, int? storeId)
        {
            // Try branch-specific settings first, then store-level fallback
            var invoiceSettings = storeId != null
                ? await _db.InvoiceSettings.FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId)
                  ?? await _db.InvoiceSettings.FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == null)
                : null;

            var prefix = string.IsNullOrEmpty(invoiceSettings?.Prefix) ? "SRV" : invoiceSettings.Prefix;

            // Use the configured last number as a floor, then check the actual DB max
            // to handle cases where InvoiceSettings.LastNumber is behind real data
            var configuredLastNumber = invoiceSettings?.LastNumber ?? 0;
            var maxFromDb = await GetMaxBillNumberFromDbAsync(prefix, storeId);
            var nextNumber = Math.Max(configuredLastNumber, maxFromDb) + 1;

            var billNo = $"{prefix}{nextNumber}";

            // Persist the incremented counter (inside the caller's transaction,
            // so a failed SalesHeaders insert rolls this back automatically)
            if (invoiceSettings != null)
            {
                invoiceSettings.LastNumber = nextNumber;
                invoiceSettings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                await _db.SaveChangesAsync();
            }

            return billNo;
        }

        public async Task<SaleDetailsDto?> GenerateInvoiceFromEntryAsync(int entryId, GenerateInvoiceFromEntryDto dto)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();

                // Load entry with items
                var entry = await _db.ServiceRegisterEntries
                    .Include(e => e.Items)
                    .FirstOrDefaultAsync(e => e.Id == entryId && e.StoreId == storeId);

                if (entry == null)
                    throw new ArgumentException("Service register entry not found.");

                if (entry.InvoiceGenerated)
                    throw new InvalidOperationException("Invoice has already been generated for this entry.");

                var branchId = dto.BranchId;
                var billDate = dto.BillDate ?? DateTimeHelper.Now(_tenantService.GetCountryCode());
                var taxTypeReq = string.IsNullOrEmpty(dto.TaxType) ? "Inclusive" : dto.TaxType;
                var isNoTax = taxTypeReq.Equals("NoTax", StringComparison.OrdinalIgnoreCase);
                var gstType = isNoTax ? "Exclusive" : taxTypeReq; // per-item GstType

                // Generate bill number from branch InvoiceSettings, increment and persist the counter
                string billNo = await GenerateServiceRegisterBillNoAsync(branchId, storeId);

                decimal computedSubtotal = 0m;
                decimal computedTax = 0m;
                decimal computedTotal = 0m;
                var salesItems = new List<SalesItem>();

                // Optional per-item serial numbers from request body.
                // If omitted, serial handling remains unchanged (null).
                var requestItemMap = (dto.Items ?? new List<GenerateInvoiceItemDto>())
                    .GroupBy(i => i.ItemId)
                    .ToDictionary(g => g.Key, g => g.First().SerialNumbers);
                var validatedSerialMap = new Dictionary<int, List<string>>();

                foreach (var entryItem in entry.Items)
                {
                    List<string>? validatedSerials = null;
                    if (requestItemMap.TryGetValue(entryItem.ItemId, out var requestedSerials) && requestedSerials != null)
                    {
                        var dbItemForSerial = await _db.Items
                            .Include(i => i.Variants)
                            .FilterByTenant(_tenantService)
                            .FirstOrDefaultAsync(i => i.Id == entryItem.ItemId);

                        if (dbItemForSerial == null)
                            throw new SaleValidationException($"Item {entryItem.ItemId} not found.");

                        var serialValidationItem = new SaleItemDto
                        {
                            ItemId = entryItem.ItemId,
                            Quantity = entryItem.Quantity,
                            Rate = entryItem.Rate,
                            SerialNumbers = requestedSerials
                        };

                        ValidateSerialNumbersForSale(dbItemForSerial, serialValidationItem);
                        validatedSerials = serialValidationItem.SerialNumbers;
                        if (validatedSerials != null && validatedSerials.Count > 0)
                            validatedSerialMap[entryItem.ItemId] = validatedSerials;
                    }

                    // Use tax percent stored on the entry item; fall back to 0 if NoTax
                    decimal taxPercent = isNoTax ? 0m : entryItem.Tax;

                    var grossAmount = entryItem.Rate * entryItem.Quantity;

                    decimal baseAmount = gstType.Equals("Inclusive", StringComparison.OrdinalIgnoreCase)
                        ? grossAmount / (1 + taxPercent / 100m)
                        : grossAmount;

                    var lineTax = RoundCurrency(baseAmount * taxPercent / 100m);
                    var lineTotal = RoundCurrency(baseAmount + lineTax);

                    computedSubtotal += RoundCurrency(baseAmount);
                    computedTax += lineTax;
                    computedTotal += lineTotal;

                    salesItems.Add(new SalesItem
                    {
                        ItemId = entryItem.ItemId > 0 ? entryItem.ItemId : (int?)null,
                        CustomItemName = entryItem.ItemId > 0 ? null : entryItem.ItemName,
                        Quantity = entryItem.Quantity,
                        Rate = entryItem.Rate,
                        DiscountPercent = 0m,
                        TaxPercent = taxPercent,
                        Tax = lineTax,
                        Amount = lineTotal,
                        CostRate = 0m,
                        GstType = gstType,
                        SerialNumbersJson = SerializeSerialNumbers(validatedSerials)
                    });
                }

                computedSubtotal = RoundCurrency(computedSubtotal);
                computedTax = RoundCurrency(computedTax);
                computedTotal = RoundCurrency(computedTotal);

                // Tax breakdown follows the store's tax regime (GST → CGST+SGST split, VAT → single amount)
                var storeRegime = await _db.Stores
                    .Where(s => s.Id == storeId)
                    .Select(s => s.TaxRegime)
                    .FirstOrDefaultAsync();
                var regimeTaxType = string.Equals(storeRegime, "VAT", StringComparison.OrdinalIgnoreCase) ? "VAT" : "GST";

                decimal cgstAmt = 0m, sgstAmt = 0m, vatAmt = 0m;
                if (computedTax > 0m)
                {
                    if (regimeTaxType == "VAT")
                        vatAmt = computedTax;
                    else
                    {
                        cgstAmt = Math.Round(computedTax / 2m, 2);
                        sgstAmt = computedTax - cgstAmt;
                    }
                }

                // Payment status
                var paymentStatus = Domain.Enums.PaymentStatus.NotApplicable;
                decimal paidAmount = 0m, balanceAmount = 0m;

                if (dto.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase))
                {
                    paymentStatus = Domain.Enums.PaymentStatus.Unpaid;
                    balanceAmount = computedTotal;
                }
                else if (IsSplitPayment(dto.PaymentMethod) && dto.PaymentDetails != null)
                {
                    var creditPart = dto.PaymentDetails.FirstOrDefault(p =>
                        p.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase));
                    if (creditPart != null && creditPart.Amount > 0)
                    {
                        paymentStatus = Domain.Enums.PaymentStatus.Partial;
                        paidAmount = computedTotal - creditPart.Amount;
                        balanceAmount = creditPart.Amount;
                    }
                    else
                    {
                        paymentStatus = Domain.Enums.PaymentStatus.Paid;
                        paidAmount = computedTotal;
                    }
                }
                else
                {
                    paymentStatus = Domain.Enums.PaymentStatus.Paid;
                    paidAmount = computedTotal;
                }

                // Create SalesHeader
                var salesHeader = new SalesHeader
                {
                    CustomerId = (dto.CustomerId == null || dto.CustomerId == 0) ? null : dto.CustomerId,
                    PaymentMethod = dto.PaymentMethod,
                    Subtotal = computedSubtotal,
                    Tax = computedTax,
                    Total = computedTotal,
                    TaxType = regimeTaxType,
                    CgstAmount = cgstAmt,
                    SgstAmount = sgstAmt,
                    IgstAmount = vatAmt,
                    InvoiceNumber = billNo,
                    InvoiceDate = billDate,
                    BillNo = billNo,
                    BillDates = billDate,
                    PaymentStatus = paymentStatus,
                    PaidAmount = paidAmount,
                    BalanceAmount = balanceAmount,
                    StoreId = storeId,
                    BranchId = branchId,
                    SaleType = "sale",
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    UpdatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    SalesItems = salesItems
                };

                _db.SalesHeaders.Add(salesHeader);
                await _db.SaveChangesAsync();

                // After invoice creation, mark requested serial numbers as sold
                // using the same inventory pool logic used by POS sale.
                foreach (var serialEntry in validatedSerialMap)
                {
                    var dbItemForSerial = await _db.Items
                        .Include(i => i.Variants)
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(i => i.Id == serialEntry.Key);

                    if (dbItemForSerial == null)
                        throw new SaleValidationException($"Item {serialEntry.Key} not found.");

                    ConsumeSerialNumbersFromInventory(dbItemForSerial, null, serialEntry.Value);
                }

                if (validatedSerialMap.Count > 0)
                    await _db.SaveChangesAsync();

                // Save split payment details
                if (IsSplitPayment(dto.PaymentMethod) && dto.PaymentDetails != null)
                {
                    foreach (var payment in dto.PaymentDetails)
                    {
                        _db.PaymentDetails.Add(new PaymentDetail
                        {
                            SalesHeaderId = salesHeader.Id,
                            PaymentMethod = payment.PaymentMethod,
                            Amount = payment.Amount
                        });
                    }
                    await _db.SaveChangesAsync();
                }

                // Mark entry as invoice generated
                entry.InvoiceGenerated = true;
                entry.InvoiceBillNo = billNo;
                await _db.SaveChangesAsync();

                await transaction.CommitAsync();

                // Return the full invoice response (same shape as GET /api/Pos/sale/{billNo})
                return await GetSaleByBillNoAsync(billNo);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        /// <summary>
        /// Generates a unique BillNo with retry logic for race condition handling.
        /// Uses database MAX() for better performance and handles concurrent inserts.
        /// </summary>
        private async Task<string> GenerateBillNoWithRetryAsync(int? saleBranchId = null, string saleType = "sale")
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = saleBranchId ?? _tenantService.GetCurrentBranchId();

            // Get invoice settings for prefix and lastNumber
            // First try branch-specific settings, then fall back to store-level settings
            var invoiceSettings = storeId != null
                ? await _db.InvoiceSettings.FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId)
                  ?? await _db.InvoiceSettings.FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == null)
                : null;

            string prefix;
            int configuredLastNumber;

            if (saleType == "localsale")
            {
                prefix = invoiceSettings?.LocalSalesInvoicePrefix ?? "";
                configuredLastNumber = invoiceSettings?.LocalSalesInvoiceLastNumber ?? 0;
            }
            else
            {
                prefix = string.IsNullOrEmpty(invoiceSettings?.Prefix) ? "INV" : invoiceSettings.Prefix;
                configuredLastNumber = invoiceSettings?.LastNumber ?? 0;
            }

            // Use database to find max number efficiently
            var maxFromDb = await GetMaxBillNumberFromDbAsync(prefix, storeId);
            
            // Start from whichever is higher: configured lastNumber or max from database
            var startNumber = Math.Max(configuredLastNumber, maxFromDb);
            
            return $"{prefix}{startNumber + 1}";
        }

        /// <summary>
        /// Gets the maximum bill number from database for the given prefix.
        /// More efficient than loading all bill numbers into memory.
        /// </summary>
        private async Task<int> GetMaxBillNumberFromDbAsync(string prefix, int? storeId)
        {
            var billNos = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Where(s => s.BillNo != null && s.BillNo.StartsWith(prefix) && s.StoreId == storeId)
                .Select(s => s.BillNo!)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var billNo in billNos)
            {
                if (TryExtractNumberFromBillNo(billNo, prefix, out int number) && number > maxNumber)
                {
                    maxNumber = number;
                }
            }
            return maxNumber;
        }

        private static bool TryExtractNumberFromBillNo(string? billNo, string prefix, out int number)
        {
            number = 0;
            if (string.IsNullOrWhiteSpace(billNo)) return false;
            if (!billNo.StartsWith(prefix)) return false;

            var remaining = billNo.Substring(prefix.Length);
            return int.TryParse(remaining, out number);
        }

        private async Task CreateSaleJournalEntryAsync(BillingManagementSystem.Domain.Models.SalesHeader salesHeader, int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            // Ensure required account groups exist (auto-create if missing)
            await EnsureRequiredAccountGroupsExistAsync();

            // Get Sales ledger for current store and branch
            var salesLedger = await _db.Ledgers
                .Where(l => l.Title == "Sales" && l.AccountGroup != null && l.AccountGroup.GroupName == SALES_ACCOUNT_GROUP && l.AccountGroup.StoreId == null && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            if (salesLedger == null)
            {
                // Sales ledger doesn't exist, create it
                var salesAccountGroup = await _db.AccountGroups
                    .FirstOrDefaultAsync(ag => ag.GroupName == SALES_ACCOUNT_GROUP && ag.StoreId == null);

                if (salesAccountGroup != null)
                {
                    // Create ledger for the specific branch
                    var ledgerCode = await GenerateLedgerCodeAsync(storeId);
                    salesLedger = new BillingManagementSystem.Domain.Models.Ledger
                    {
                        LedgerCode = ledgerCode,
                        StoreId = storeId,
                        BranchId = branchId,
                        Title = "Sales",
                        AccountGroupId = salesAccountGroup.Id
                    };
                    _db.Ledgers.Add(salesLedger);
                    await _db.SaveChangesAsync();
                }
                else
                {
                    // Sales account group doesn't exist even after auto-create attempt, skip journal entry creation
                    return;
                }
            }

            // Get/ensure tax ledgers based on tax type (GST → CGST+SGST, IGST → IGST, VAT → VAT)
            BillingManagementSystem.Domain.Models.Ledger? cgstLedger = null;
            BillingManagementSystem.Domain.Models.Ledger? sgstLedger = null;
            BillingManagementSystem.Domain.Models.Ledger? igstLedger = null;
            
            var taxAmount = salesHeader.Tax ?? 0m;
            var isGST = (salesHeader.TaxType ?? "").Equals("GST", StringComparison.OrdinalIgnoreCase);
            var isVAT = (salesHeader.TaxType ?? "").Equals("VAT", StringComparison.OrdinalIgnoreCase);
            var singleTaxLedgerTitle = isVAT ? "VAT Collected" : "IGST Collected";
            
            if (taxAmount > 0m)
            {
                var taxAccountGroup = await _db.AccountGroups
                    .FirstOrDefaultAsync(ag => ag.GroupName == TAX_COLLECTED_ACCOUNT_GROUP && ag.StoreId == null);

                if (taxAccountGroup != null)
                {
                    if (isGST)
                    {
                        // Get or create CGST Collected ledger for current store and branch
                        cgstLedger = await _db.Ledgers
                            .Where(l => l.AccountGroup != null && l.AccountGroup.GroupName == TAX_COLLECTED_ACCOUNT_GROUP && l.Title == "CGST Collected" && l.AccountGroup.StoreId == null && l.StoreId == storeId && l.BranchId == branchId)
                            .FirstOrDefaultAsync();

                        if (cgstLedger == null)
                        {
                            // Create ledger for the specific branch
                            var cgstLedgerCode = await GenerateLedgerCodeAsync(storeId);
                            cgstLedger = new BillingManagementSystem.Domain.Models.Ledger
                            {
                                LedgerCode = cgstLedgerCode,
                                StoreId = storeId,
                                BranchId = branchId,
                                Title = "CGST Collected",
                                AccountGroupId = taxAccountGroup.Id
                            };
                            _db.Ledgers.Add(cgstLedger);
                            await _db.SaveChangesAsync();
                        }

                        // Get or create SGST Collected ledger for current store and branch
                        sgstLedger = await _db.Ledgers
                            .Where(l => l.AccountGroup != null && l.AccountGroup.GroupName == TAX_COLLECTED_ACCOUNT_GROUP && l.Title == "SGST Collected" && l.AccountGroup.StoreId == null && l.StoreId == storeId && l.BranchId == branchId)
                            .FirstOrDefaultAsync();

                        if (sgstLedger == null)
                        {
                            // Create ledger for the specific branch
                            var sgstLedgerCode = await GenerateLedgerCodeAsync(storeId);
                            sgstLedger = new BillingManagementSystem.Domain.Models.Ledger
                            {
                                LedgerCode = sgstLedgerCode,
                                StoreId = storeId,
                                BranchId = branchId,
                                Title = "SGST Collected",
                                AccountGroupId = taxAccountGroup.Id
                            };
                            _db.Ledgers.Add(sgstLedger);
                            await _db.SaveChangesAsync();
                        }
                    }
                    else
                    {
                        // Get or create IGST/VAT Collected ledger for current store and branch
                        igstLedger = await _db.Ledgers
                            .Where(l => l.AccountGroup != null && l.AccountGroup.GroupName == TAX_COLLECTED_ACCOUNT_GROUP && l.Title == singleTaxLedgerTitle && l.AccountGroup.StoreId == null && l.StoreId == storeId && l.BranchId == branchId)
                            .FirstOrDefaultAsync();

                        if (igstLedger == null)
                        {
                            // Create ledger for the specific branch
                            var igstLedgerCode = await GenerateLedgerCodeAsync(storeId);
                            igstLedger = new BillingManagementSystem.Domain.Models.Ledger
                            {
                                LedgerCode = igstLedgerCode,
                                StoreId = storeId,
                                BranchId = branchId,
                                Title = singleTaxLedgerTitle,
                                AccountGroupId = taxAccountGroup.Id
                            };
                            _db.Ledgers.Add(igstLedger);
                            await _db.SaveChangesAsync();
                        }
                    }
                }
            }

            // Generate voucher number
            var voucherNo = await GenerateVoucherNoAsync(storeId, branchId);

            var journalEntry = new BillingManagementSystem.Domain.Models.JournalEntry
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = salesHeader.BillDates ?? DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Description = $"Sale {salesHeader.BillNo}",
                ReferenceType = "Sales",
                ReferenceId = salesHeader.Id,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            // Debit entry - Party ledger (customer or vendor) OR payment method ledgers (walk-in)
            int? partyLedgerId = null;
            if (salesHeader.VendorId.HasValue)
            {
                // Vendor sale: credit portion is debited to the vendor's ledger (reduces our payable to them)
                partyLedgerId = await GetOrCreateVendorLedgerIdAsync(salesHeader.VendorId.Value, storeId, branchId);
            }
            else if (salesHeader.CustomerId.HasValue)
            {
                // Get customer's ledger
                var customer = await _db.Customers
                    .Include(c => c.Ledger)
                    .FirstOrDefaultAsync(c => c.Id == salesHeader.CustomerId.Value);
                
                partyLedgerId = customer?.LedgerId;

                // If customer doesn't have a ledger and payment is Credit, create one
                if (!partyLedgerId.HasValue && customer != null && 
                    (salesHeader.PaymentMethod ?? "").Equals("Credit", StringComparison.OrdinalIgnoreCase))
                {
                    // Find the Customer account group
                    var customerGroup = await _db.AccountGroups
                        .FirstOrDefaultAsync(ag => ag.GroupName == "Customer" && ag.StoreId == null);

                    if (customerGroup != null)
                    {
                        // Create ledger for the specific branch
                        var customerLedgerCode = await GenerateLedgerCodeAsync(storeId);
                        var newLedger = new BillingManagementSystem.Domain.Models.Ledger
                        {
                            LedgerCode = customerLedgerCode,
                            StoreId = storeId,
                            BranchId = branchId,
                            Title = customer.Name,
                            AccountGroupId = customerGroup.Id
                        };
                        _db.Ledgers.Add(newLedger);
                        await _db.SaveChangesAsync();

                        // Link ledger to customer
                        customer.LedgerId = newLedger.Id;
                        _db.Customers.Update(customer);
                        await _db.SaveChangesAsync();

                        partyLedgerId = newLedger.Id;
                    }
                }
            }

            var totalAmount = salesHeader.Total ?? 0m;
            var taxAmountTotal = Math.Max(0m, salesHeader.Tax ?? 0m);
            var invoiceDiscountAmount = salesHeader.Discount; // Invoice-level discount
            
            // Calculate subtotal: if we have discount, add it back to get the pre-discount subtotal
            var subtotalAmount = salesHeader.Subtotal ?? 0m;
            if (subtotalAmount < 0m)
                subtotalAmount = 0m;

            // Service charge is included in Total; it is credited to its own income ledger, not to Sales
            var serviceChargeAmount = Math.Max(0m, salesHeader.ServiceCharge);

            var hasTax = taxAmountTotal > 0m && (cgstLedger != null || sgstLedger != null || igstLedger != null);
            var salesCreditAmount = hasTax ? subtotalAmount : (totalAmount - serviceChargeAmount + invoiceDiscountAmount);

            // Get or create Service Charge ledger if the sale has a service charge
            BillingManagementSystem.Domain.Models.Ledger? serviceChargeLedger = null;
            if (serviceChargeAmount > 0m)
            {
                var indirectIncomeGroup = await _db.AccountGroups
                    .FirstOrDefaultAsync(ag => ag.GroupName == INDIRECT_INCOME_GROUP && ag.StoreId == null);

                if (indirectIncomeGroup != null)
                {
                    serviceChargeLedger = await _db.Ledgers
                        .Where(l => l.Title == "Service Charge" && l.AccountGroup != null &&
                               l.AccountGroup.GroupName == INDIRECT_INCOME_GROUP &&
                               l.AccountGroup.StoreId == null && l.StoreId == storeId && l.BranchId == branchId)
                        .FirstOrDefaultAsync();

                    if (serviceChargeLedger == null)
                    {
                        var serviceChargeLedgerCode = await GenerateLedgerCodeAsync(storeId);
                        serviceChargeLedger = new BillingManagementSystem.Domain.Models.Ledger
                        {
                            LedgerCode = serviceChargeLedgerCode,
                            StoreId = storeId,
                            BranchId = branchId,
                            Title = "Service Charge",
                            AccountGroupId = indirectIncomeGroup.Id
                        };
                        _db.Ledgers.Add(serviceChargeLedger);
                        await _db.SaveChangesAsync();
                    }
                }

                // No ledger available: credit the service charge to Sales so the entry still balances
                if (serviceChargeLedger == null)
                    salesCreditAmount += serviceChargeAmount;
            }

            // Get or create Discount Allowed ledger if there's invoice discount
            BillingManagementSystem.Domain.Models.Ledger? discountAllowedLedger = null;
            if (invoiceDiscountAmount > 0m)
            {
                var indirectExpensesGroup = await _db.AccountGroups
                    .FirstOrDefaultAsync(ag => ag.GroupName == INDIRECT_EXPENSES_GROUP && ag.StoreId == null);

                if (indirectExpensesGroup != null)
                {
                    discountAllowedLedger = await _db.Ledgers
                        .Where(l => l.Title == "Discount Allowed" && l.AccountGroup != null && 
                               l.AccountGroup.GroupName == INDIRECT_EXPENSES_GROUP && 
                               l.AccountGroup.StoreId == null && l.StoreId == storeId && l.BranchId == branchId)
                        .FirstOrDefaultAsync();

                    if (discountAllowedLedger == null)
                    {
                        var discountLedgerCode = await GenerateLedgerCodeAsync(storeId);
                        discountAllowedLedger = new BillingManagementSystem.Domain.Models.Ledger
                        {
                            LedgerCode = discountLedgerCode,
                            StoreId = storeId,
                            BranchId = branchId,
                            Title = "Discount Allowed",
                            AccountGroupId = indirectExpensesGroup.Id
                        };
                        _db.Ledgers.Add(discountAllowedLedger);
                        await _db.SaveChangesAsync();
                    }
                }
            }
            
            // Get tax amounts from SalesHeader
            decimal cgstAmount = salesHeader.CgstAmount ?? 0m;
            decimal sgstAmount = salesHeader.SgstAmount ?? 0m;
            decimal igstAmount = salesHeader.IgstAmount ?? 0m;

            // Check for split payment details
            var splitPaymentDetails = await _db.PaymentDetails
                .Where(pd => pd.SalesHeaderId == salesHeader.Id)
                .ToListAsync();

            // Add debit details for payment methods
            if (splitPaymentDetails.Any())
            {
                // Split payment - create debit entry for each payment method
                foreach (var payment in splitPaymentDetails)
                {
                    if (payment.PaymentMethod.Equals("Credit", StringComparison.OrdinalIgnoreCase))
                    {
                        // Credit portion goes to customer ledger
                        if (partyLedgerId.HasValue)
                        {
                            journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                            {
                                LedgerId = partyLedgerId.Value,
                                DebitAmount = payment.Amount,
                                CreditAmount = 0,
                                Narration = "By Credit"
                            });
                        }
                        else
                        {
                            // This shouldn't happen as validation should have caught it, but log warning
                            // For safety, treat as Cash if no customer ledger
                            var cashLedger = await GetOrCreatePaymentLedgerAsync("Cash", storeId, branchId);
                            if (cashLedger != null)
                            {
                                journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                                {
                                    LedgerId = cashLedger.Id,
                                    DebitAmount = payment.Amount,
                                    CreditAmount = 0,
                                    Narration = "By Cash (Credit fallback - no customer)"
                                });
                            }
                        }
                    }
                    else
                    {
                        // Other payment methods (Cash, Card, UPI) go to respective ledgers
                        var paymentLedger = await GetOrCreatePaymentLedgerAsync(payment.PaymentMethod, storeId, branchId);
                        if (paymentLedger != null)
                        {
                            journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                            {
                                LedgerId = paymentLedger.Id,
                                DebitAmount = payment.Amount,
                                CreditAmount = 0,
                                Narration = $"By {payment.PaymentMethod}"
                            });
                        }
                    }
                }
            }
            else if (partyLedgerId.HasValue)
            {
                // Customer sale with single payment method
                if ((salesHeader.PaymentMethod ?? "").Equals("Credit", StringComparison.OrdinalIgnoreCase))
                {
                    // Credit sale - debit customer ledger
                    journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                    {
                        LedgerId = partyLedgerId.Value,
                        DebitAmount = totalAmount,
                        CreditAmount = 0,
                        Narration = "By Credit"
                    });
                }
                else
                {
                    // Paid sale (Cash/Card/UPI) - debit payment ledger
                    var paymentMethod = salesHeader.PaymentMethod ?? "Cash";
                    var paymentLedger = await GetOrCreatePaymentLedgerAsync(paymentMethod, storeId, branchId);
                    if (paymentLedger != null)
                    {
                        journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                        {
                            LedgerId = paymentLedger.Id,
                            DebitAmount = totalAmount,
                            CreditAmount = 0,
                            Narration = $"By {paymentMethod}"
                        });
                    }
                }
            }
            else
            {
                // Walk-in sale (no customer) - single payment method
                var paymentMethod = salesHeader.PaymentMethod ?? "Cash";
                var paymentLedger = await GetOrCreatePaymentLedgerAsync(paymentMethod, storeId, branchId);
                if (paymentLedger != null)
                {
                    journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                    {
                        LedgerId = paymentLedger.Id,
                        DebitAmount = totalAmount,
                        CreditAmount = 0,
                        Narration = $"By {paymentMethod}"
                    });
                }
            }

            // Add debit entry for Invoice Discount (if any)
            if (invoiceDiscountAmount > 0m && discountAllowedLedger != null)
            {
                journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                {
                    LedgerId = discountAllowedLedger.Id,
                    DebitAmount = invoiceDiscountAmount,
                    CreditAmount = 0,
                    Narration = $"Invoice Discount {salesHeader.InvoiceDiscountPercent}%"
                });
            }

            // Add credit detail (Sales)
            journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
            {
                LedgerId = salesLedger.Id,
                DebitAmount = 0,
                CreditAmount = salesCreditAmount,
                Narration = $"Sale {salesHeader.BillNo}"
            });

            // Add credit detail (Service Charge)
            if (serviceChargeAmount > 0m && serviceChargeLedger != null)
            {
                journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                {
                    LedgerId = serviceChargeLedger.Id,
                    DebitAmount = 0,
                    CreditAmount = serviceChargeAmount,
                    Narration = $"Service Charge {salesHeader.BillNo}"
                });
            }

            // Add credit entries for tax ledgers (CGST/SGST or IGST)
            // Determine payment method for narration
            var paymentMethodNarration = "By Cash"; // Default
            if (partyLedgerId.HasValue)
            {
                paymentMethodNarration = !string.IsNullOrEmpty(salesHeader.PaymentMethod) ? $"By {salesHeader.PaymentMethod}" : $"Sale {salesHeader.BillNo}";
            }
            else
            {
                var paymentDetails = await _db.PaymentDetails
                    .Where(pd => pd.SalesHeaderId == salesHeader.Id)
                    .ToListAsync();
                
                if (paymentDetails.Any())
                {
                    // For split payments, use first payment method or "By Multiple Methods"
                    paymentMethodNarration = paymentDetails.Count > 1 ? "By Multiple Methods" : $"By {paymentDetails.First().PaymentMethod}";
                }
                else
                {
                    paymentMethodNarration = $"By {salesHeader.PaymentMethod ?? "Cash"}";
                }
            }

            if (cgstAmount > 0m && cgstLedger != null)
            {
                journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                {
                    LedgerId = cgstLedger.Id,
                    DebitAmount = 0,
                    CreditAmount = cgstAmount,
                    Narration = paymentMethodNarration
                });
            }

            if (sgstAmount > 0m && sgstLedger != null)
            {
                journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                {
                    LedgerId = sgstLedger.Id,
                    DebitAmount = 0,
                    CreditAmount = sgstAmount,
                    Narration = paymentMethodNarration
                });
            }

            if (igstAmount > 0m && igstLedger != null)
            {
                journalEntry.Details.Add(new BillingManagementSystem.Domain.Models.JournalEntryDetail
                {
                    LedgerId = igstLedger.Id,
                    DebitAmount = 0,
                    CreditAmount = igstAmount,
                    Narration = paymentMethodNarration
                });
            }

            _db.JournalEntries.Add(journalEntry);
            await _db.SaveChangesAsync();
        }

        private async Task<string> GenerateVoucherNoAsync(int? storeId, int? branchId)
        {
            var lastEntry = await _db.JournalEntries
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

            return $"JV-{nextNumber:D6}";
        }

        private async Task<BillingManagementSystem.Domain.Models.Ledger?> GetOrCreatePaymentLedgerAsync(string paymentMethod, int? storeId, int? branchId)
        {
            // Map payment method to ledger title and account group
            string ledgerTitle;
            string accountGroupName;

            switch (paymentMethod.ToUpper())
            {
                case "CASH":
                    ledgerTitle = "Cash";
                    accountGroupName = CASH_ACCOUNT_GROUP;
                    break;
                case "CARD":
                    ledgerTitle = "Card";
                    accountGroupName = BANK_ACCOUNT_GROUP;
                    break;
                case "UPI":
                    ledgerTitle = "UPI";
                    accountGroupName = BANK_ACCOUNT_GROUP;
                    break;
                case "CREDIT":
                    ledgerTitle = "Credit Sales";
                    accountGroupName = CURRENT_ASSET_GROUP;
                    break;
                default:
                    ledgerTitle = paymentMethod;
                    accountGroupName = CURRENT_ASSET_GROUP;
                    break;
            }

            // Try to find existing ledger for current store and branch
            var ledger = await _db.Ledgers
                .Where(l => l.Title == ledgerTitle && l.AccountGroup != null && l.AccountGroup.StoreId == null && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            if (ledger != null)
                return ledger;

            // Create new ledger
            var accountGroup = await _db.AccountGroups
                .FirstOrDefaultAsync(ag => ag.GroupName == accountGroupName && ag.StoreId == null);

            if (accountGroup == null)
                return null;

            var ledgerCode = await GenerateLedgerCodeAsync(storeId);

            // Create ledger for the specific branch
            ledger = new BillingManagementSystem.Domain.Models.Ledger
            {
                StoreId = storeId,
                BranchId = branchId,
                Title = ledgerTitle,
                AccountGroupId = accountGroup.Id,
                LedgerCode = ledgerCode
            };

            _db.Ledgers.Add(ledger);
            await _db.SaveChangesAsync();

            return ledger;
        }

        /// <summary>
        /// Ensures all required account groups exist for POS operations.
        /// Auto-creates them if missing.
        /// </summary>
        private async Task EnsureRequiredAccountGroupsExistAsync()
        {
            // (Code, Name, BaseGroupId, Category: 0=Asset, 1=Liability, 2=Income, 3=Expense)
            var requiredGroups = new List<(string Code, string Name, int BaseGroupId, BillingManagementSystem.Domain.Enums.AccountGroupCategory Category)>
            {
                // Income groups
                ("GRP010", "Direct INCOME", 5, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Income),
                ("GRP011", "Sales", 5, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Income),
                
                // Liability groups
                ("GRP005", "Current Liability", 3, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Liability),
                ("GRP013", "Tax Collected", 3, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Liability),
                
                // Asset groups
                ("GRP002", "Current Asset", 2, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Asset),
                ("GRP003", "Bank", 2, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Asset),
                ("GRP004", "Cash", 2, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Asset),
                ("GRP004A", "Cash-in-Hand", 2, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Asset),
                
                // Customer group (Asset/Receivable)
                ("GRP014", "Customer", 2, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Asset),
                
                // Expense groups (for discount allowed)
                ("GRP015", "Indirect Expenses", 4, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Expense),

                // Income group (for service charge collected on sales)
                ("GRP016", INDIRECT_INCOME_GROUP, 8, BillingManagementSystem.Domain.Enums.AccountGroupCategory.Income),
            };

            foreach (var (code, name, baseGroupId, category) in requiredGroups)
            {
                var exists = await _db.AccountGroups
                    .AnyAsync(ag => ag.GroupName == name && ag.StoreId == null);

                if (!exists)
                {
                    var accountGroup = new BillingManagementSystem.Domain.Models.AccountGroup
                    {
                        GroupCode = code,
                        GroupName = name,
                        BaseGroupId = baseGroupId,
                        Category = category,
                        StoreId = null,
                        CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _db.AccountGroups.Add(accountGroup);
                }
            }

            await _db.SaveChangesAsync();
        }

        /// <summary>
        /// Generates a unique LedgerCode for a given store.
        /// </summary>
        private async Task<string> GenerateLedgerCodeAsync(int? storeId)
        {
            var allCodes = await _db.Ledgers
                .Where(l => l.StoreId == storeId && l.LedgerCode != null && l.LedgerCode.StartsWith("LEDG"))
                .Select(l => l.LedgerCode)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var code in allCodes)
            {
                if (code != null && code.Length > 4 && int.TryParse(code.Substring(4), out int num) && num > maxNumber)
                    maxNumber = num;
            }

            return $"LEDG{maxNumber + 1:D4}";
        }

        /// <summary>
        /// Calculates FIFO cost and deducts quantity from oldest batches first.
        /// Returns the weighted average cost rate for the sold quantity.
        /// </summary>
        private async Task<decimal> CalculateFifoCostAndDeductAsync(int itemId, decimal quantity, int? storeId, int? branchId, int? variantId = null)
        {
            // Get available batches ordered by received date (oldest first = FIFO)
            // Filter by VariantId for variant items
            var batches = await _db.InventoryBatches
                .Where(b => b.ItemId == itemId 
                    && b.StoreId == storeId 
                    && (branchId == null || b.BranchId == branchId)
                    && b.VariantId == variantId  // Match variant (null for simple items)
                    && b.RemainingQuantity > 0)
                .OrderBy(b => b.ReceivedDate)
                .ThenBy(b => b.Id)
                .ToListAsync();

            if (!batches.Any())
            {
                // No batches found - fallback to item's current purchase rate
                var item = await _db.Items.FindAsync(itemId);
                return item?.PurchaseRate ?? 0;
            }

            // Pre-load additional charges for batches that have a PurchaseItemId
            var purchaseItemIds = batches
                .Where(b => b.PurchaseItemId.HasValue && b.PurchaseItemId.Value > 0)
                .Select(b => b.PurchaseItemId!.Value)
                .Distinct()
                .ToList();

            var additionalChargesPerBatch = new Dictionary<int, decimal>();
            if (purchaseItemIds.Count > 0)
            {
                var purchaseCharges = await _db.Set<Domain.Models.PurchaseItem>()
                    .Where(pi => purchaseItemIds.Contains(pi.PurchaseItemId))
                    .Select(pi => new { pi.PurchaseItemId, pi.PurchaseHeader.OtherCharges, pi.PurchaseHeader.FreightCharges, TotalQty = pi.PurchaseHeader.PurchaseItems.Sum(x => x.Quantity) })
                    .ToListAsync();

                foreach (var pc in purchaseCharges)
                {
                    var totalCharges = pc.OtherCharges + pc.FreightCharges;
                    var perUnit = pc.TotalQty > 0 ? Math.Round(totalCharges / pc.TotalQty, 2) : 0m;
                    additionalChargesPerBatch[pc.PurchaseItemId] = perUnit;
                }
            }

            decimal totalCost = 0;
            decimal remainingQty = quantity;

            foreach (var batch in batches)
            {
                if (remainingQty <= 0)
                    break;

                // Take from this batch
                var qtyFromBatch = Math.Min(remainingQty, batch.RemainingQuantity);
                var batchCostRate = batch.CostRate;

                // Add proportional additional charges from purchase
                if (batch.PurchaseItemId.HasValue && batch.PurchaseItemId.Value > 0 && additionalChargesPerBatch.TryGetValue(batch.PurchaseItemId.Value, out var chargesPerUnit))
                {
                    batchCostRate += chargesPerUnit;
                }

                totalCost += qtyFromBatch * batchCostRate;
                batch.RemainingQuantity -= qtyFromBatch;
                batch.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                remainingQty -= qtyFromBatch;
            }

            // If we couldn't fulfill from batches (should not happen if stock check passed)
            // Use the last batch's cost rate for remaining
            if (remainingQty > 0 && batches.Any())
            {
                var lastBatch = batches.Last();
                var lastCostRate = lastBatch.CostRate;
                if (lastBatch.PurchaseItemId.HasValue && lastBatch.PurchaseItemId.Value > 0 && additionalChargesPerBatch.TryGetValue(lastBatch.PurchaseItemId.Value, out var lastCharges))
                    lastCostRate += lastCharges;
                totalCost += remainingQty * lastCostRate;
            }

            // Return weighted average cost per unit
            return quantity > 0 ? Math.Round(totalCost / quantity, 2) : 0;
        }

        /// <summary>
        /// Restores quantity to inventory batches when a sale is returned.
        /// Uses LIFO for returns (returns go back to most recent batch).
        /// </summary>
        private async Task RestoreFifoBatchesAsync(int itemId, decimal quantity, int? storeId, int? branchId, decimal costRate, int? variantId = null)
        {
            // Try to find the most recent batch with matching cost rate and variant
            var matchingBatch = await _db.InventoryBatches
                .Where(b => b.ItemId == itemId 
                    && b.StoreId == storeId 
                    && (branchId == null || b.BranchId == branchId)
                    && b.VariantId == variantId  // Match variant
                    && b.CostRate == costRate)
                .OrderByDescending(b => b.ReceivedDate)
                .FirstOrDefaultAsync();

            if (matchingBatch != null)
            {
                // Restore to existing batch
                matchingBatch.RemainingQuantity += quantity;
                matchingBatch.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }
            else
            {
                // Create a new batch for the returned items
                var newBatch = new BillingManagementSystem.Domain.Models.InventoryBatch
                {
                    StoreId = storeId,
                    BranchId = branchId,
                    ItemId = itemId,
                    VariantId = variantId,  // Include variant
                    BatchNo = $"RET-{DateTimeHelper.Now(_tenantService.GetCountryCode()):yyyyMMdd}",
                    CostRate = costRate,
                    OriginalQuantity = quantity,
                    RemainingQuantity = quantity,
                    ReceivedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                _db.InventoryBatches.Add(newBatch);
            }
        }

        /// <summary>
        /// Converts a decimal amount to words (Indian Rupees format)
        /// </summary>
        private static string ConvertAmountToWords(decimal amount)
        {
            if (amount == 0) return "Zero Rupees Only";

            var rupees = (long)Math.Floor(amount);
            var paise = (int)Math.Round((amount - rupees) * 100);

            var result = "";
            if (rupees > 0)
            {
                result = ConvertNumberToWords(rupees) + " Rupees";
            }
            if (paise > 0)
            {
                if (rupees > 0) result += " and ";
                result += ConvertNumberToWords(paise) + " Paise";
            }
            result += " Only";

            return result;
        }

        private static string ConvertNumberToWords(long number)
        {
            if (number == 0) return "Zero";

            string[] ones = { "", "One", "Two", "Three", "Four", "Five", "Six", "Seven", "Eight", "Nine", "Ten",
                              "Eleven", "Twelve", "Thirteen", "Fourteen", "Fifteen", "Sixteen", "Seventeen", "Eighteen", "Nineteen" };
            string[] tens = { "", "", "Twenty", "Thirty", "Forty", "Fifty", "Sixty", "Seventy", "Eighty", "Ninety" };

            if (number < 20)
                return ones[number];

            if (number < 100)
                return tens[number / 10] + (number % 10 > 0 ? " " + ones[number % 10] : "");

            if (number < 1000)
                return ones[number / 100] + " Hundred" + (number % 100 > 0 ? " " + ConvertNumberToWords(number % 100) : "");

            if (number < 100000)
                return ConvertNumberToWords(number / 1000) + " Thousand" + (number % 1000 > 0 ? " " + ConvertNumberToWords(number % 1000) : "");

            if (number < 10000000)
                return ConvertNumberToWords(number / 100000) + " Lakh" + (number % 100000 > 0 ? " " + ConvertNumberToWords(number % 100000) : "");

            return ConvertNumberToWords(number / 10000000) + " Crore" + (number % 10000000 > 0 ? " " + ConvertNumberToWords(number % 10000000) : "");
        }

        #region Held Cart Operations

        public async Task<HoldCartResultDto> HoldCartAsync(HoldCartDto dto, string userId)
        {
            try
            {
                if (dto.Items == null || dto.Items.Count == 0)
                    return new HoldCartResultDto { Success = false, Message = "At least one item is required to hold a cart." };

                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return new HoldCartResultDto { Success = false, Message = "Store context not found." };

                int? branchId = dto.BranchId;
                if (!branchId.HasValue)
                {
                    branchId = _tenantService.GetCurrentBranchId();
                }

                // Validate items exist
                foreach (var item in dto.Items)
                {
                    var dbItem = await _db.Items
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(i => i.Id == item.ItemId);

                    if (dbItem == null)
                        return new HoldCartResultDto { Success = false, Message = $"Item with ID {item.ItemId} not found." };

                    if (item.VariantId.HasValue && item.VariantId.Value > 0)
                    {
                        var variant = await _db.ItemVariants
                            .FirstOrDefaultAsync(v => v.Id == item.VariantId.Value && v.ItemId == item.ItemId);
                        if (variant == null)
                            return new HoldCartResultDto { Success = false, Message = $"Variant {item.VariantId} not found for item {dbItem.ItemName}." };
                    }
                }

                // Create held cart
                var heldCart = new HeldCart
                {
                    StoreId = storeId.Value,
                    BranchId = branchId,
                    CustomerId = dto.CustomerId.HasValue && dto.CustomerId.Value > 0 ? dto.CustomerId : null,
                    Reference = dto.Reference,
                    Notes = dto.Notes,
                    PaymentMethod = dto.PaymentMethod,
                    HeldByUserId = userId,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    ExpiresAt = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(30), // Default 30 day expiry
                    Items = dto.Items.Select(item => new HeldCartItem
                    {
                        ItemId = item.ItemId,
                        VariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null,
                        Quantity = item.Quantity,
                        Rate = item.Rate,
                        DiscountPercent = item.DiscountPercent,
                        Tax = item.Tax,
                        Amount = item.Amount,
                        GstType = item.GstType,
                        Multiplier = item.Multiplier ?? 1m
                    }).ToList()
                };

                _db.HeldCarts.Add(heldCart);
                await _db.SaveChangesAsync();

                return new HoldCartResultDto
                {
                    Success = true,
                    Message = "Cart held successfully.",
                    HeldCartId = heldCart.Id
                };
            }
            catch (Exception)
            {
                // Log exception here if logger is available
                return new HoldCartResultDto
                {
                    Success = false,
                    Message = "Failed to hold cart. Please try again."
                };
            }
        }

        public async Task<HoldCartResultDto> UpdateHeldCartAsync(int id, HoldCartDto dto, string userId)
        {
            try
            {
                if (dto.Items == null || dto.Items.Count == 0)
                    return new HoldCartResultDto { Success = false, Message = "At least one item is required to update a held cart." };

                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return new HoldCartResultDto { Success = false, Message = "Store context not found." };

                var heldCart = await _db.HeldCarts
                    .Include(hc => hc.Items)
                    .Where(hc => hc.Id == id && hc.StoreId == storeId.Value)
                    .FirstOrDefaultAsync();

                if (heldCart == null)
                    return new HoldCartResultDto { Success = false, Message = "Held cart not found." };

                // Check for expired cart
                if (heldCart.ExpiresAt.HasValue && heldCart.ExpiresAt < DateTimeHelper.Now(_tenantService.GetCountryCode()))
                    return new HoldCartResultDto { Success = false, Message = "This held cart has expired and cannot be updated." };

                // Validate items exist
                foreach (var item in dto.Items)
                {
                    var dbItem = await _db.Items
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(i => i.Id == item.ItemId);

                    if (dbItem == null)
                        return new HoldCartResultDto { Success = false, Message = $"Item with ID {item.ItemId} not found." };

                    if (item.VariantId.HasValue && item.VariantId.Value > 0)
                    {
                        var variant = await _db.ItemVariants
                            .FirstOrDefaultAsync(v => v.Id == item.VariantId.Value && v.ItemId == item.ItemId);
                        if (variant == null)
                            return new HoldCartResultDto { Success = false, Message = $"Variant {item.VariantId} not found for item {dbItem.ItemName}." };
                    }
                }

                // Update held cart properties
                heldCart.CustomerId = dto.CustomerId.HasValue && dto.CustomerId.Value > 0 ? dto.CustomerId : null;
                heldCart.Reference = dto.Reference;
                heldCart.Notes = dto.Notes;
                heldCart.PaymentMethod = dto.PaymentMethod;
                heldCart.HeldByUserId = userId;
                heldCart.ExpiresAt = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(30); // Reset expiry on update

                if (dto.BranchId.HasValue)
                    heldCart.BranchId = dto.BranchId;

                // Remove existing items and add new ones
                if (heldCart.Items != null)
                    _db.RemoveRange(heldCart.Items);

                heldCart.Items = dto.Items.Select(item => new Domain.Models.HeldCartItem
                {
                    HeldCartId = heldCart.Id,
                    ItemId = item.ItemId,
                    VariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    DiscountPercent = item.DiscountPercent,
                    Tax = item.Tax,
                    Amount = item.Amount,
                    GstType = item.GstType,
                    Multiplier = item.Multiplier ?? 1m
                }).ToList();

                await _db.SaveChangesAsync();

                return new HoldCartResultDto
                {
                    Success = true,
                    Message = "Held cart updated successfully.",
                    HeldCartId = heldCart.Id
                };
            }
            catch (Exception)
            {
                return new HoldCartResultDto
                {
                    Success = false,
                    Message = "Failed to update held cart. Please try again."
                };
            }
        }

        public async Task<IEnumerable<HeldCartDto>> GetHeldCartsAsync(int? branchId = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Enumerable.Empty<HeldCartDto>();

            IQueryable<HeldCart> query = _db.HeldCarts
                .Include(hc => hc.Customer)
                .Include(hc => hc.HeldByUser)
                .Include(hc => hc.Items!)
                    .ThenInclude(i => i.Item)
                .Include(hc => hc.Items!)
                    .ThenInclude(i => i.Variant)
                .Where(hc => hc.StoreId == storeId.Value);

            // Apply branch filter
            if (branchId.HasValue && branchId.Value > 0)
            {
                query = query.Where(hc => hc.BranchId == branchId.Value);
            }
            else
            {
                var userBranchId = _tenantService.GetCurrentBranchId();
                if (userBranchId.HasValue)
                {
                    query = query.Where(hc => hc.BranchId == userBranchId.Value);
                }
            }

            // Apply date filter
            if (fromDate.HasValue)
            {
                var from = fromDate.Value.Date;
                query = query.Where(hc => hc.CreatedAt >= from);
            }

            if (toDate.HasValue)
            {
                var to = toDate.Value.Date.AddDays(1);
                query = query.Where(hc => hc.CreatedAt < to);
            }

            // Only return non-expired carts
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            query = query.Where(hc => !hc.ExpiresAt.HasValue || hc.ExpiresAt > now);

            var branches = await _db.Branches
                .Where(b => b.StoreId == storeId.Value)
                .ToDictionaryAsync(b => b.Id, b => b.BranchName ?? string.Empty);

            var heldCarts = await query
                .OrderByDescending(hc => hc.CreatedAt)
                .ToListAsync();

            return heldCarts.Select(hc => new HeldCartDto
            {
                Id = hc.Id,
                CustomerId = hc.CustomerId,
                CustomerName = hc.Customer?.Name,
                CustomerPhone = hc.Customer?.MobileNumber,
                BranchId = hc.BranchId,
                BranchName = hc.BranchId.HasValue && branches.ContainsKey(hc.BranchId.Value) ? branches[hc.BranchId.Value] : null,
                Reference = hc.Reference,
                Notes = hc.Notes,
                PaymentMethod = hc.PaymentMethod,
                HeldByUserId = hc.HeldByUserId,
                HeldByUserName = hc.HeldByUser?.FullName,
                CreatedAt = hc.CreatedAt,
                ExpiresAt = hc.ExpiresAt,
                TotalAmount = hc.Items?.Sum(i => i.Amount) ?? 0,
                ItemCount = hc.Items?.Count ?? 0,
                Items = hc.Items?.Select(i => new HeldCartItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName,
                    ItemCode = i.Item?.ItemCode,
                    VariantId = i.VariantId,
                    VariantName = i.Variant?.Name,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    Multiplier = i.Multiplier,
                    CurrentStock = GetCurrentStock(i.Item, i.Variant, i.Multiplier)
                }).ToList() ?? new List<HeldCartItemDto>()
            });
        }

        public async Task<HeldCartDto?> GetHeldCartByIdAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return null;

            var heldCart = await _db.HeldCarts
                .Include(hc => hc.Customer)
                .Include(hc => hc.HeldByUser)
                .Include(hc => hc.Items!)
                    .ThenInclude(i => i.Item)
                .Include(hc => hc.Items!)
                    .ThenInclude(i => i.Variant)
                .Where(hc => hc.Id == id && hc.StoreId == storeId.Value)
                .FirstOrDefaultAsync();

            if (heldCart == null)
                return null;

            var branches = await _db.Branches
                .Where(b => b.StoreId == storeId.Value)
                .ToDictionaryAsync(b => b.Id, b => b.BranchName ?? string.Empty);

            return new HeldCartDto
            {
                Id = heldCart.Id,
                CustomerId = heldCart.CustomerId,
                CustomerName = heldCart.Customer?.Name,
                CustomerPhone = heldCart.Customer?.MobileNumber,
                BranchId = heldCart.BranchId,
                BranchName = heldCart.BranchId.HasValue && branches.ContainsKey(heldCart.BranchId.Value) ? branches[heldCart.BranchId.Value] : null,
                Reference = heldCart.Reference,
                Notes = heldCart.Notes,
                PaymentMethod = heldCart.PaymentMethod,
                HeldByUserId = heldCart.HeldByUserId,
                HeldByUserName = heldCart.HeldByUser?.FullName,
                CreatedAt = heldCart.CreatedAt,
                ExpiresAt = heldCart.ExpiresAt,
                TotalAmount = heldCart.Items?.Sum(i => i.Amount) ?? 0,
                ItemCount = heldCart.Items?.Count ?? 0,
                Items = heldCart.Items?.Select(i => new HeldCartItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName,
                    ItemCode = i.Item?.ItemCode,
                    VariantId = i.VariantId,
                    VariantName = i.Variant?.Name,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    Multiplier = i.Multiplier,
                    CurrentStock = GetCurrentStock(i.Item, i.Variant, i.Multiplier),
                    IsAvailable = i.Item != null
                }).ToList() ?? new List<HeldCartItemDto>()
            };
        }

        private decimal GetCurrentStock(Item? item, ItemVariant? variant, decimal multiplier)
        {
            if (item == null) return 0;

            if (variant != null)
            {
                if (item.VariantType == Domain.Enums.VariantType.Qty && multiplier > 0)
                {
                    // Qty variant uses parent stock divided by multiplier
                    return Math.Floor(item.Stock / multiplier);
                }
                else if (item.VariantType == Domain.Enums.VariantType.Feature)
                {
                    return variant.Stock;
                }
            }

            return item.Stock;
        }

        public async Task<HoldCartResultDto> RestoreHeldCartAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new HoldCartResultDto { Success = false, Message = "Store context not found." };

            var heldCart = await _db.HeldCarts
                .Include(hc => hc.Customer)
                .Include(hc => hc.Items!)
                    .ThenInclude(i => i.Item)
                .Include(hc => hc.Items!)
                    .ThenInclude(i => i.Variant)
                .Where(hc => hc.Id == id && hc.StoreId == storeId.Value)
                .FirstOrDefaultAsync();

            if (heldCart == null)
                return new HoldCartResultDto { Success = false, Message = "Held cart not found." };

            // Check for expired cart
            if (heldCart.ExpiresAt.HasValue && heldCart.ExpiresAt < DateTimeHelper.Now(_tenantService.GetCountryCode()))
                return new HoldCartResultDto { Success = false, Message = "This held cart has expired." };

            var branches = await _db.Branches
                .Where(b => b.StoreId == storeId.Value)
                .ToDictionaryAsync(b => b.Id, b => b.BranchName ?? string.Empty);

            // Build the response with current item availability info
            var cartDto = new HeldCartDto
            {
                Id = heldCart.Id,
                CustomerId = heldCart.CustomerId,
                CustomerName = heldCart.Customer?.Name,
                CustomerPhone = heldCart.Customer?.MobileNumber,
                BranchId = heldCart.BranchId,
                BranchName = heldCart.BranchId.HasValue && branches.ContainsKey(heldCart.BranchId.Value) ? branches[heldCart.BranchId.Value] : null,
                Reference = heldCart.Reference,
                Notes = heldCart.Notes,
                PaymentMethod = heldCart.PaymentMethod,
                HeldByUserId = heldCart.HeldByUserId,
                CreatedAt = heldCart.CreatedAt,
                ExpiresAt = heldCart.ExpiresAt,
                TotalAmount = heldCart.Items?.Sum(i => i.Amount) ?? 0,
                ItemCount = heldCart.Items?.Count ?? 0,
                Items = heldCart.Items?.Select(i => new HeldCartItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName,
                    ItemCode = i.Item?.ItemCode,
                    VariantId = i.VariantId,
                    VariantName = i.Variant?.Name,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    Multiplier = i.Multiplier,
                    CurrentStock = GetCurrentStock(i.Item, i.Variant, i.Multiplier),
                    IsAvailable = i.Item != null
                }).ToList() ?? new List<HeldCartItemDto>()
            };

            // Delete the held cart after restoring - use transaction for consistency
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                _db.HeldCarts.Remove(heldCart);
                await _db.SaveChangesAsync();
                await transaction.CommitAsync();

                return new HoldCartResultDto
                {
                    Success = true,
                    Message = "Cart restored successfully.",
                    HeldCart = cartDto
                };
            }
            catch
            {
                await transaction.RollbackAsync();
                return new HoldCartResultDto
                {
                    Success = false,
                    Message = "Failed to restore cart. Please try again."
                };
            }
        }

        public async Task<HoldCartResultDto> DeleteHeldCartAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new HoldCartResultDto { Success = false, Message = "Store context not found." };

            var heldCart = await _db.HeldCarts
                .Where(hc => hc.Id == id && hc.StoreId == storeId.Value)
                .FirstOrDefaultAsync();

            if (heldCart == null)
                return new HoldCartResultDto { Success = false, Message = "Held cart not found." };

            _db.HeldCarts.Remove(heldCart);
            await _db.SaveChangesAsync();

            return new HoldCartResultDto
            {
                Success = true,
                Message = "Held cart deleted successfully."
            };
        }

        #endregion

        #region Serial Number Tracking

        public async Task<SerialNumberTrackingResponse> TrackSerialNumberAsync(string serialNumber, int? branchId = null)
        {
            if (string.IsNullOrWhiteSpace(serialNumber))
                return new SerialNumberTrackingResponse { Success = false, Message = "Serial number is required." };

            var storeId = _tenantService.GetCurrentStoreId();
            var searchTerm = serialNumber.Trim();
            // Escape for JSON contains: search for the serial in the JSON array
            var jsonSearch = $"\"{searchTerm}\"";

            var results = new List<SerialNumberTrackingDto>();

            // 1. Search in PurchaseItems
            var purchaseMatches = await _db.PurchaseItems
                .Include(pi => pi.PurchaseHeader)
                    .ThenInclude(ph => ph!.Vendor)
                .Include(pi => pi.Item)
                .Where(pi => pi.PurchaseHeader != null
                    && pi.PurchaseHeader.StoreId == storeId
                    && (!branchId.HasValue || pi.PurchaseHeader.BranchId == branchId)
                    && pi.SerialNumbersJson != null
                    && pi.SerialNumbersJson.Contains(jsonSearch))
                .Select(pi => new
                {
                    pi.SerialNumbersJson,
                    ItemName = pi.Item != null ? pi.Item.ItemName : "Unknown",
                    PartyName = pi.PurchaseHeader!.Vendor != null ? pi.PurchaseHeader.Vendor.VendorName : "Unknown Vendor",
                    InvoiceNo = pi.PurchaseHeader.InvoiceNumber,
                    PurchaseDate = pi.PurchaseHeader.InvoiceDate,
                    Amount = pi.Rate
                })
                .AsNoTracking()
                .ToListAsync();

            foreach (var pm in purchaseMatches)
            {
                // Verify the serial actually exists in the JSON array (exact match)
                var serials = DeserializeSerialNumbers(pm.SerialNumbersJson) ?? new List<string>();
                if (serials.Contains(searchTerm, StringComparer.OrdinalIgnoreCase))
                {
                    results.Add(new SerialNumberTrackingDto
                    {
                        SerialNumber = searchTerm,
                        ItemName = pm.ItemName,
                        PartyName = pm.PartyName,
                        OrderType = "Purchase",
                        InvoiceNo = pm.InvoiceNo ?? "",
                        DateOfPurchase = pm.PurchaseDate.ToString("yyyy-MM-dd HH:mm:ss"),
                        DateOfSale = null,
                        DateOfPurchaseReturn = null,
                        DateOfSaleReturn = null,
                        Amount = pm.Amount
                    });
                }
            }

            // 2. Search in SalesItems
            var saleMatches = await _db.SalesItems
                .Include(si => si.SalesHeader)
                .Include(si => si.Item)
                .Where(si => si.SalesHeader != null
                    && si.SalesHeader.StoreId == storeId
                    && (!branchId.HasValue || si.SalesHeader.BranchId == branchId)
                    && si.SerialNumbersJson != null
                    && si.SerialNumbersJson.Contains(jsonSearch))
                .Select(si => new
                {
                    si.SerialNumbersJson,
                    ItemName = si.Item != null ? si.Item.ItemName : (si.CustomItemName ?? "Unknown"),
                    CustomerId = si.SalesHeader!.CustomerId,
                    BillNo = si.SalesHeader.BillNo,
                    SaleType = si.SalesHeader.SaleType,
                    SaleDate = si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate,
                    PurchaseDate = (DateTime?)null, // Will be resolved below
                    Amount = si.Rate
                })
                .AsNoTracking()
                .ToListAsync();

            foreach (var sm in saleMatches)
            {
                var serials = DeserializeSerialNumbers(sm.SerialNumbersJson) ?? new List<string>();
                if (serials.Contains(searchTerm, StringComparer.OrdinalIgnoreCase))
                {
                    // Resolve customer name
                    string partyName = "Walk-in";
                    if (sm.CustomerId.HasValue)
                    {
                        var customer = await _db.Customers
                            .AsNoTracking()
                            .Where(c => c.Id == sm.CustomerId.Value)
                            .Select(c => c.Name)
                            .FirstOrDefaultAsync();
                        if (!string.IsNullOrEmpty(customer))
                            partyName = customer;
                    }

                    var orderType = string.Equals(sm.SaleType, "localsale", StringComparison.OrdinalIgnoreCase)
                        ? "Local Sale"
                        : "Sale";

                    results.Add(new SerialNumberTrackingDto
                    {
                        SerialNumber = searchTerm,
                        ItemName = sm.ItemName,
                        PartyName = partyName,
                        OrderType = orderType,
                        InvoiceNo = sm.BillNo ?? "",
                        DateOfPurchase = null,
                        DateOfSale = sm.SaleDate?.ToString("yyyy-MM-dd HH:mm:ss"),
                        DateOfPurchaseReturn = null,
                        DateOfSaleReturn = null,
                        Amount = sm.Amount
                    });
                }
            }

            // 3. Search in PurchaseReturnItems
            var purchaseReturnMatches = await _db.PurchaseReturnItems
                .Include(pri => pri.PurchaseReturn)
                    .ThenInclude(pr => pr!.Vendor)
                .Include(pri => pri.Item)
                .Where(pri => pri.PurchaseReturn != null
                    && pri.PurchaseReturn.StoreId == storeId
                    && (!branchId.HasValue || pri.PurchaseReturn.BranchId == branchId)
                    && pri.SerialNumbersJson != null
                    && pri.SerialNumbersJson.Contains(jsonSearch))
                .Select(pri => new
                {
                    pri.SerialNumbersJson,
                    ItemName = pri.Item != null ? pri.Item.ItemName : "Unknown",
                    PartyName = pri.PurchaseReturn!.Vendor != null ? pri.PurchaseReturn.Vendor.VendorName : "Unknown Vendor",
                    ReturnNumber = pri.PurchaseReturn.ReturnNumber,
                    ReturnDate = pri.PurchaseReturn.ReturnDate,
                    Amount = pri.Rate
                })
                .AsNoTracking()
                .ToListAsync();

            foreach (var prm in purchaseReturnMatches)
            {
                var serials = DeserializeSerialNumbers(prm.SerialNumbersJson) ?? new List<string>();
                if (serials.Contains(searchTerm, StringComparer.OrdinalIgnoreCase))
                {
                    results.Add(new SerialNumberTrackingDto
                    {
                        SerialNumber = searchTerm,
                        ItemName = prm.ItemName,
                        PartyName = prm.PartyName,
                        OrderType = "Purchase Return",
                        InvoiceNo = prm.ReturnNumber ?? "",
                        DateOfPurchase = null,
                        DateOfSale = null,
                        DateOfPurchaseReturn = prm.ReturnDate.ToString("yyyy-MM-dd HH:mm:ss"),
                        DateOfSaleReturn = null,
                        Amount = prm.Amount
                    });
                }
            }

            // 4. Search in SalesReturnItems
            var salesReturnMatches = await _db.SalesReturnItems
                .Include(sri => sri.SalesReturnHeader)
                    .ThenInclude(srh => srh!.Customer)
                .Include(sri => sri.Item)
                .Where(sri => sri.SalesReturnHeader != null
                    && sri.SalesReturnHeader.StoreId == storeId
                    && (!branchId.HasValue || sri.SalesReturnHeader.BranchId == branchId)
                    && sri.SerialNumbersJson != null
                    && sri.SerialNumbersJson.Contains(jsonSearch))
                .Select(sri => new
                {
                    sri.SerialNumbersJson,
                    ItemName = sri.Item != null ? sri.Item.ItemName : "Unknown",
                    CustomerId = sri.SalesReturnHeader!.CustomerId,
                    ReturnNumber = sri.SalesReturnHeader.ReturnNumber,
                    ReturnDate = sri.SalesReturnHeader.ReturnDate,
                    Amount = sri.Rate
                })
                .AsNoTracking()
                .ToListAsync();

            foreach (var srm in salesReturnMatches)
            {
                var serials = DeserializeSerialNumbers(srm.SerialNumbersJson) ?? new List<string>();
                if (serials.Contains(searchTerm, StringComparer.OrdinalIgnoreCase))
                {
                    string partyName = "Walk-in";
                    if (srm.CustomerId.HasValue)
                    {
                        var customer = await _db.Customers
                            .AsNoTracking()
                            .Where(c => c.Id == srm.CustomerId.Value)
                            .Select(c => c.Name)
                            .FirstOrDefaultAsync();
                        if (!string.IsNullOrEmpty(customer))
                            partyName = customer;
                    }

                    results.Add(new SerialNumberTrackingDto
                    {
                        SerialNumber = searchTerm,
                        ItemName = srm.ItemName,
                        PartyName = partyName,
                        OrderType = "Sales Return",
                        InvoiceNo = srm.ReturnNumber ?? "",
                        DateOfPurchase = null,
                        DateOfSale = null,
                        DateOfPurchaseReturn = null,
                        DateOfSaleReturn = srm.ReturnDate.ToString("yyyy-MM-dd HH:mm:ss"),
                        Amount = srm.Amount
                    });
                }
            }

            if (results.Count == 0)
                return new SerialNumberTrackingResponse { Success = true, Message = "No records found for this serial number.", Data = results };

            // Sort results by date (chronological order)
            var sortedResults = results.OrderBy(r =>
            {
                var dateStr = r.DateOfPurchase ?? r.DateOfSale ?? r.DateOfPurchaseReturn ?? r.DateOfSaleReturn;
                return dateStr != null ? DateTime.Parse(dateStr) : DateTime.MaxValue;
            }).ToList();

            return new SerialNumberTrackingResponse { Success = true, Data = sortedResults };
        }

        #endregion

        #region Bulk Delete Invoices

        public async Task<BulkDeleteInvoiceResultDto> BulkDeleteInvoicesAsync(BulkDeleteInvoiceDto dto)
        {
            var result = new BulkDeleteInvoiceResultDto();
            var storeId = _tenantService.GetCurrentStoreId();
            var fromDate = dto.FromDate.Date;
            var toDate = dto.ToDate.Date.AddDays(1); // Include the entire toDate day

            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                // Delete Sales (sale + localsale)
                if (dto.DeleteInvoiceType == DeleteInvoiceType.All || 
                    dto.DeleteInvoiceType == DeleteInvoiceType.Sale || 
                    dto.DeleteInvoiceType == DeleteInvoiceType.LocalSale)
                {
                    var salesQuery = _db.SalesHeaders
                        .Include(s => s.SalesItems)
                        .Include(s => s.PaymentDetails)
                        .Where(s => s.StoreId == storeId 
                            && s.BranchId == dto.BranchId
                            && s.BillDates >= fromDate 
                            && s.BillDates < toDate);

                    // Filter by SaleType
                    if (dto.DeleteInvoiceType == DeleteInvoiceType.Sale)
                        salesQuery = salesQuery.Where(s => s.SaleType == null || s.SaleType == "sale");
                    else if (dto.DeleteInvoiceType == DeleteInvoiceType.LocalSale)
                        salesQuery = salesQuery.Where(s => s.SaleType == "localsale");

                    var sales = await salesQuery.ToListAsync();

                    foreach (var sale in sales)
                    {
                        // Skip sales with returns
                        var hasReturns = await _db.SalesReturnHeaders.AnyAsync(sr => sr.InvoiceId == sale.Id);
                        if (hasReturns || sale.Status == Domain.Enums.InvoiceStatus.FullyReturned 
                            || sale.Status == Domain.Enums.InvoiceStatus.PartiallyReturned)
                        {
                            result.Skipped.Add($"{sale.BillNo} (has returns)");
                            continue;
                        }

                        // 0. Reset KotHeader references and cancel KOT
                        var relatedKots = await _db.KotHeaders
                            .Where(k => k.SalesHeaderId == sale.Id)
                            .ToListAsync();
                        foreach (var kot in relatedKots)
                        {
                            kot.SalesHeaderId = null;
                            kot.Status = Domain.Enums.KotStatus.Cancelled;
                            kot.GenerateBillStatus = false;
                            kot.PaymentStatus = Domain.Enums.PaymentStatus.Unpaid;
                            kot.PaymentMethod = null;
                            kot.BillDates = null;
                        }

                        // 0b. Nullify SalesReturn references (FK: InvoiceId)
                        var relatedReturns = await _db.SalesReturns
                            .Where(r => r.InvoiceId == sale.Id)
                            .ToListAsync();
                        foreach (var sr in relatedReturns)
                            sr.InvoiceId = null;

                        // 1. Reverse stock and FIFO batches
                        if (sale.SalesItems != null)
                        {
                            foreach (var item in sale.SalesItems)
                            {
                                await UpdateSaleInternalAsync_ReverseStock(item, sale.BranchId);
                            }
                        }

                        // 2. Remove journal entries
                        var journalEntries = await _db.JournalEntries
                            .Include(j => j.Details)
                            .Where(j => j.ReferenceType == "Sales" && j.ReferenceId == sale.Id && j.StoreId == storeId)
                            .ToListAsync();
                        foreach (var je in journalEntries)
                        {
                            _db.JournalEntryDetails.RemoveRange(je.Details);
                            _db.JournalEntries.Remove(je);
                        }

                        // 3. Reverse customer total purchases
                        if (sale.CustomerId.HasValue)
                        {
                            var customer = await _db.Customers
                                .FirstOrDefaultAsync(c => c.Id == sale.CustomerId.Value && c.StoreId == storeId);
                            if (customer != null)
                            {
                                customer.TotalPurchases -= sale.Total ?? 0m;
                                _db.Customers.Update(customer);
                            }
                        }

                        // 4. Remove payment details
                        if (sale.PaymentDetails != null && sale.PaymentDetails.Any())
                            _db.PaymentDetails.RemoveRange(sale.PaymentDetails);

                        // 5. Remove invoice payments
                        var invoicePayments = await _db.InvoicePayments
                            .Where(ip => ip.InvoiceId == sale.Id).ToListAsync();
                        if (invoicePayments.Any())
                            _db.InvoicePayments.RemoveRange(invoicePayments);

                        // 6. Revert quotation conversion
                        var linkedQuotation = await _db.QuotationHeaders
                            .FirstOrDefaultAsync(q => q.ConvertedSaleId == sale.Id && q.IsConvertedToSale && q.StoreId == storeId);
                        if (linkedQuotation != null)
                        {
                            linkedQuotation.IsConvertedToSale = false;
                            linkedQuotation.ConvertedSaleId = null;
                            linkedQuotation.ConvertedAt = null;
                        }

                        // 7. Remove sales items and header
                        if (sale.SalesItems != null)
                            _db.SalesItems.RemoveRange(sale.SalesItems);
                        _db.SalesHeaders.Remove(sale);

                        // Track counts
                        if (sale.SaleType == "localsale")
                            result.DeletedCounts.LocalSale++;
                        else
                            result.DeletedCounts.Sale++;

                        // PDF cleanup (non-critical)
                        try
                        {
                            if (!string.IsNullOrEmpty(sale.BillNo))
                                await _pdfService.DeletePdfAsync(sale.BillNo);
                        }
                        catch { }
                    }

                    await _db.SaveChangesAsync();
                }

                // Delete Purchases
                if (dto.DeleteInvoiceType == DeleteInvoiceType.All || 
                    dto.DeleteInvoiceType == DeleteInvoiceType.Purchase)
                {
                    var purchases = await _db.PurchaseHeaders
                        .Include(p => p.PurchaseItems)
                        .Where(p => p.StoreId == storeId 
                            && p.BranchId == dto.BranchId
                            && p.InvoiceDate >= fromDate 
                            && p.InvoiceDate < toDate)
                        .ToListAsync();

                    foreach (var purchase in purchases)
                    {
                        // Skip purchases with returns
                        var hasReturns = await _db.PurchaseReturns.AnyAsync(pr => pr.PurchaseId == purchase.PurchaseId);
                        if (hasReturns)
                        {
                            result.Skipped.Add($"{purchase.InvoiceNumber} (has returns)");
                            continue;
                        }

                        // 1. Remove journal entries
                        var journalEntries = await _db.JournalEntries
                            .Include(j => j.Details)
                            .Where(j => j.ReferenceType == "Purchase" && j.ReferenceId == purchase.PurchaseId && j.StoreId == storeId)
                            .ToListAsync();
                        foreach (var je in journalEntries)
                        {
                            _db.JournalEntryDetails.RemoveRange(je.Details);
                            _db.JournalEntries.Remove(je);
                        }

                        // 2. Reverse stock
                        foreach (var item in purchase.PurchaseItems)
                        {
                            var dbItem = await _db.Items
                                .Include(i => i.Variants)
                                .FirstOrDefaultAsync(i => i.Id == item.ItemId && i.StoreId == storeId);
                            if (dbItem == null) continue;

                            ItemVariant? variant = null;
                            if (item.VariantId.HasValue && item.VariantId.Value > 0 && dbItem.HasVariants && dbItem.Variants != null)
                                variant = dbItem.Variants.FirstOrDefault(v => v.Id == item.VariantId.Value);

                            if (variant != null)
                            {
                                if (dbItem.VariantType == Domain.Enums.VariantType.Qty)
                                    dbItem.Stock -= item.Quantity * item.Multiplier;
                                else if (dbItem.VariantType == Domain.Enums.VariantType.Feature)
                                    variant.Stock -= item.Quantity;
                            }
                            else
                            {
                                dbItem.Stock -= item.Quantity;
                            }
                        }

                        // 3. Remove inventory batches linked to purchase items
                        var purchaseItemIds = purchase.PurchaseItems.Select(pi => pi.PurchaseItemId).ToList();
                        var inventoryBatches = await _db.InventoryBatches
                            .Where(ib => ib.PurchaseItemId.HasValue && purchaseItemIds.Contains(ib.PurchaseItemId.Value))
                            .ToListAsync();
                        if (inventoryBatches.Any())
                            _db.InventoryBatches.RemoveRange(inventoryBatches);

                        // 4. Remove purchase items and header
                        _db.PurchaseItems.RemoveRange(purchase.PurchaseItems);
                        _db.PurchaseHeaders.Remove(purchase);

                        result.DeletedCounts.Purchase++;
                    }

                    await _db.SaveChangesAsync();
                }

                await transaction.CommitAsync();

                var totalDeleted = result.DeletedCounts.Sale + result.DeletedCounts.LocalSale + result.DeletedCounts.Purchase;
                result.Success = true;
                result.Message = totalDeleted > 0
                    ? $"Deleted {totalDeleted} invoice(s) successfully"
                    : "No invoices found in the specified date range";

                return result;
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                var innerMsg = ex.InnerException?.Message;
                return new BulkDeleteInvoiceResultDto
                {
                    Success = false,
                    Message = $"Failed to delete invoices: {ex.Message}{(innerMsg != null ? $" | Inner: {innerMsg}" : "")}"
                };
            }
        }

        #endregion
    }
}
