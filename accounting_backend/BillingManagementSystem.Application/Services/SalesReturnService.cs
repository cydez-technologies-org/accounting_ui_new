using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Application.Dtos.SalesReturn;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class SalesReturnService : ISalesReturnService
    {
        private readonly ISalesReturnRepository _repository;
        private readonly ICustomerRepository _customerRepository;
        private readonly IItemRepository _itemRepository;
        private readonly BillingManagementSystem.Infrastructure.ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        /// <summary>
        /// Check if payment method is a split payment ("Other" or "Split Payment")
        /// </summary>
        private static bool IsSplitPayment(string? paymentMethod)
        {
            if (string.IsNullOrEmpty(paymentMethod)) return false;
            return paymentMethod.Equals("Other", StringComparison.OrdinalIgnoreCase) ||
                   paymentMethod.Equals("Split Payment", StringComparison.OrdinalIgnoreCase);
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

        #endregion

        /// <summary>
        /// Check if sale has credit component (either Credit payment or Split Payment with credit portion)
        /// </summary>
        private async Task<bool> HasCreditComponentAsync(SalesHeader invoice)
        {
            if (invoice.PaymentMethod?.Equals("Credit", StringComparison.OrdinalIgnoreCase) == true)
                return true;
            
            if (IsSplitPayment(invoice.PaymentMethod))
            {
                var hasCreditPortion = await _db.PaymentDetails
                    .AnyAsync(pd => pd.SalesHeaderId == invoice.Id && 
                        pd.PaymentMethod.ToLower() == "credit");
                return hasCreditPortion;
            }
            
            return false;
        }

        public SalesReturnService(ISalesReturnRepository repository, ICustomerRepository customerRepository, IItemRepository itemRepository, BillingManagementSystem.Infrastructure.ApplicationDbContext db, ITenantService tenantService)
        {
            _repository = repository;
            _customerRepository = customerRepository;
            _itemRepository = itemRepository;
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<SalesReturnResponseDto>> GetAllAsync()
        {
            var headers = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Include(h => h.Items)
                .ThenInclude(i => i.Item)
                .Include(h => h.Items)
                .ThenInclude(i => i.Variant)
                .Include(h => h.Customer)
                .Include(h => h.Invoice)
                .Include(h => h.CreatedByUser)
                .Include(h => h.UpdatedByUser)
                .OrderByDescending(h => h.CreatedAt)
                .ToListAsync();

            // Get branch names
            var branchIds = headers.Where(h => h.BranchId.HasValue).Select(h => h.BranchId!.Value).Distinct().ToList();
            var branches = await _db.Branches
                .Where(b => branchIds.Contains(b.Id))
                .ToDictionaryAsync(b => b.Id, b => b.BranchName);

            var result = new List<SalesReturnResponseDto>();

            foreach (var header in headers)
            {
                var responseDto = new SalesReturnResponseDto
                {
                    Id = header.Id,
                    ReturnNumber = header.ReturnNumber,
                    ReturnDate = header.ReturnDate,
                    CustomerId = header.CustomerId,
                    CustomerName = header.Customer?.Name ?? string.Empty,
                    BillNo = header.Invoice?.BillNo ?? string.Empty,
                    BranchId = header.BranchId,
                    BranchName = header.BranchId.HasValue && branches.ContainsKey(header.BranchId.Value) ? branches[header.BranchId.Value] : null,
                    RefundMethod = header.RefundMethod,
                    TotalAmount = header.TotalAmount,
                    Items = header.Items.Select(item => new SalesReturnItemResponseDto
                    {
                        Id = item.Id,
                        ItemId = item.ItemId,
                        ItemName = item.Item?.ItemName ?? string.Empty,
                        VariantId = item.VariantId,
                        VariantName = item.Variant?.Name,
                        Multiplier = item.Multiplier,
                        Quantity = item.Quantity,
                        Rate = item.Rate,
                        Tax = item.Tax,
                        Amount = item.Amount,
                        Reason = item.Reason,
                        Remarks = item.Remarks,
                        SerialNumbers = DeserializeSerialNumbers(item.SerialNumbersJson)
                    }).ToList(),
                    CreatedAt = header.CreatedAt,
                    UpdatedAt = header.UpdatedAt,
                    CreatedByUserId = header.CreatedByUserId,
                    CreatedByUserName = header.CreatedByUser?.FullName,
                    CreatedByUserEmail = header.CreatedByUser?.Email,
                    UpdatedByUserId = header.UpdatedByUserId,
                    UpdatedByUserName = header.UpdatedByUser?.FullName,
                    UpdatedByUserEmail = header.UpdatedByUser?.Email
                };

                result.Add(responseDto);
            }

            return result;
        }

        public async Task<SalesReturnResponseDto?> GetByIdAsync(int id)
        {
            var header = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Include(h => h.Items)
                .ThenInclude(i => i.Item)
                .Include(h => h.Items)
                .ThenInclude(i => i.Variant)
                .Include(h => h.Customer)
                .Include(h => h.Invoice)
                .ThenInclude(inv => inv!.SalesItems)
                .Include(h => h.CreatedByUser)
                .Include(h => h.UpdatedByUser)
                .FirstOrDefaultAsync(h => h.Id == id);

            if (header == null)
                return null;

            // Get branch name
            string? branchName = null;
            if (header.BranchId.HasValue)
            {
                var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == header.BranchId.Value);
                branchName = branch?.BranchName;
            }

            // Get customer phone
            string? customerPhone = null;
            if (header.Customer != null)
            {
                customerPhone = header.Customer.MobileNumber;
            }

            // Build items with MRP, savings, HSN, regional name (like POS sale)
            var items = header.Items.Select(item =>
            {
                var baseMrp = item.Item?.MRP ?? 0;
                decimal mrp;
                if (item.Item?.VariantType == Domain.Enums.VariantType.Qty && item.Multiplier != 1)
                {
                    mrp = System.Math.Round(baseMrp * item.Multiplier, 2);
                }
                else if (item.Item?.VariantType == Domain.Enums.VariantType.Feature && item.Variant != null)
                {
                    mrp = item.Variant.MRP ?? baseMrp;
                }
                else
                {
                    mrp = baseMrp;
                }

                var savings = (mrp - item.Rate) * item.Quantity;
                if (savings < 0) savings = 0;

                // Get tax/discount percent from original invoice item if available
                decimal taxPercent = 0;
                decimal discountPercent = 0;
                if (header.Invoice != null)
                {
                    var invoiceItem = header.Invoice.SalesItems?.FirstOrDefault(si => si.ItemId == item.ItemId);
                    if (invoiceItem != null)
                    {
                        taxPercent = invoiceItem.TaxPercent;
                        discountPercent = invoiceItem.DiscountPercent;
                    }
                }

                return new SalesReturnItemResponseDto
                {
                    Id = item.Id,
                    ItemId = item.ItemId,
                    ItemName = item.Item?.ItemName ?? string.Empty,
                    RegionalName = item.Item?.RegionalName,
                    HSNCode = item.Item?.HSNCode,
                    VariantId = item.VariantId,
                    VariantName = item.Variant?.Name,
                    Multiplier = item.Multiplier,
                    Quantity = item.Quantity,
                    MRP = mrp,
                    Rate = item.Rate,
                    Savings = savings,
                    DiscountPercent = discountPercent,
                    TaxPercent = taxPercent,
                    Tax = item.Tax,
                    Amount = item.Amount,
                    Reason = item.Reason,
                    Remarks = item.Remarks,
                    SerialNumbers = DeserializeSerialNumbers(item.SerialNumbersJson)
                };
            }).ToList();

            // Get store details
            var storeId = _tenantService.GetCurrentStoreId();
            var store = storeId.HasValue
                ? await _db.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value)
                : null;

            // Get payment services for UPI ID
            var paymentServices = storeId.HasValue
                ? await _db.PaymentServices
                    .FirstOrDefaultAsync(ps => ps.StoreId == storeId.Value && ps.BranchId == header.BranchId)
                  ?? await _db.PaymentServices
                    .FirstOrDefaultAsync(ps => ps.StoreId == storeId.Value && ps.BranchId == null)
                : null;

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

            return new SalesReturnResponseDto
            {
                Id = header.Id,
                ReturnNumber = header.ReturnNumber,
                ReturnDate = header.ReturnDate,
                CustomerId = header.CustomerId,
                CustomerName = header.Customer?.Name ?? string.Empty,
                CustomerPhone = customerPhone,
                BillNo = header.Invoice?.BillNo ?? string.Empty,
                BranchId = header.BranchId,
                BranchName = branchName,
                RefundMethod = header.RefundMethod,
                Subtotal = header.TaxableAmount,
                Tax = header.CgstAmount + header.SgstAmount + header.IgstAmount,
                TotalAmount = header.TotalAmount,
                Discount = header.Discount,
                TaxType = header.TaxType,
                CgstAmount = header.CgstAmount,
                SgstAmount = header.SgstAmount,
                IgstAmount = header.TaxType?.Equals("VAT", System.StringComparison.OrdinalIgnoreCase) == true ? 0 : header.IgstAmount,
                VatAmount = header.TaxType?.Equals("VAT", System.StringComparison.OrdinalIgnoreCase) == true ? header.IgstAmount : 0,
                TotalInWords = ConvertAmountToWords(header.TotalAmount),
                Items = items,
                StoreDetails = storeDetails,
                BarcodeData = header.ReturnNumber,
                CreatedAt = header.CreatedAt,
                UpdatedAt = header.UpdatedAt,
                CreatedByUserId = header.CreatedByUserId,
                CreatedByUserName = header.CreatedByUser?.FullName,
                CreatedByUserEmail = header.CreatedByUser?.Email,
                UpdatedByUserId = header.UpdatedByUserId,
                UpdatedByUserName = header.UpdatedByUser?.FullName,
                UpdatedByUserEmail = header.UpdatedByUser?.Email
            };
        }

        public async Task<InvoiceDetailsDto?> GetInvoiceByBillNoAsync(string billNo)
        {
            var invoice = await _db.SalesHeaders
                .FilterByTenant(_tenantService)
                .Include(h => h.SalesItems)
                .ThenInclude(si => si.Item)
                .Include(h => h.SalesItems)
                .ThenInclude(si => si.Variant)
                .FirstOrDefaultAsync(h => h.BillNo == billNo);

            if (invoice == null)
                return null;

            var invoiceItems = new List<InvoiceItemDto>();

            foreach (var item in invoice.SalesItems)
            {
                // Calculate already returned quantity for this item from this invoice
                var alreadyReturned = await _db.SalesReturns
                    .Where(sr => sr.InvoiceId == invoice.Id && sr.ItemId == item.ItemId)
                    .SumAsync(sr => sr.Quantity);

                var availableForReturn = item.Quantity - alreadyReturned;

                invoiceItems.Add(new InvoiceItemDto
                {
                    ItemId = item.ItemId ?? 0,
                    ItemName = item.Item?.ItemName ?? item.CustomItemName ?? string.Empty,
                    VariantId = item.VariantId,
                    VariantName = item.VariantName ?? item.Variant?.Name,
                    Multiplier = item.Multiplier,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    Amount = item.Amount,
                    DiscountPercent = item.DiscountPercent,
                    TaxPercent = item.TaxPercent,
                    Tax = item.Tax,
                    AlreadyReturnedQuantity = alreadyReturned,
                    AvailableForReturn = availableForReturn
                });
            }

            var customerName = string.Empty;
            if (invoice.CustomerId.HasValue)
            {
                var customer = await _customerRepository.GetByIdAsync(invoice.CustomerId.Value);
                customerName = customer?.Name ?? string.Empty;
            }

            return new InvoiceDetailsDto
            {
                InvoiceId = invoice.Id,
                BillNo = invoice.BillNo ?? string.Empty,
                CustomerId = invoice.CustomerId,
                CustomerName = customerName,
                BillDates = invoice.BillDates ?? DateTime.Now,
                Subtotal = invoice.Subtotal ?? 0,
                Tax = invoice.Tax ?? 0,
                Total = invoice.Total ?? 0,
                PaymentMethod = invoice.PaymentMethod ?? string.Empty,
                Items = invoiceItems
            };
        }

        public async Task<SalesReturnResponseDto> CreateBulkAsync(CreateSalesReturnDto dto)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                // Validate invoice exists by BillNo and get customer from it
                var invoice = await _db.SalesHeaders
                    .FilterByTenant(_tenantService)
                    .Include(h => h.SalesItems)
                    .FirstOrDefaultAsync(h => h.BillNo == dto.BillNo);
                
                if (invoice == null)
                    throw new System.Exception($"Invoice with BillNo '{dto.BillNo}' not found");

            // CustomerId can be null for walk-in customers
            int? customerId = invoice.CustomerId;
            
            // Validate customer exists only if CustomerId is provided
            if (customerId.HasValue && customerId.Value > 0)
            {
                var customer = await _customerRepository.GetByIdAsync(customerId.Value);
                if (customer == null)
                    throw new System.Exception($"Customer with ID {customerId} not found");
            }

            // Auto-generate ReturnNumber (one for the entire return transaction)
            string returnNumber = await GenerateReturnNumberAsync();

            // Returns must happen at the same branch where the sale occurred
            // For old invoices without BranchId, use current user's branch
            int branchId = invoice.BranchId ?? _tenantService.GetCurrentBranchId() ?? throw new System.Exception("Unable to determine branch for return. Please ensure user has a branch assigned.");

            // Validate: CreditNote refund is only allowed for credit sales
            if (dto.RefundMethod == Domain.Enums.RefundMethod.CreditNote)
            {
                var isCreditSale = await HasCreditComponentAsync(invoice);
                if (!isCreditSale)
                    throw new System.Exception("Credit Note refund is only allowed for credit sales. Please choose a different refund method.");
            }

            // Create the return header
            var returnHeader = new SalesReturnHeader
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = branchId,
                ReturnNumber = returnNumber,
                ReturnDate = dto.ReturnDate,
                CustomerId = customerId,
                InvoiceId = invoice.Id,
                RefundMethod = dto.RefundMethod,
                TotalAmount = 0,
                TaxableAmount = 0,
                CgstAmount = 0,
                SgstAmount = 0,
                IgstAmount = 0,
                Discount = 0,
                RoundOff = 0,
                TaxType = invoice.TaxType,
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                UpdatedByUserId = _tenantService.GetCurrentUserId(),
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            decimal totalAmount = 0;
            decimal totalTaxableAmount = 0;
            decimal totalTax = 0;
            var returnItems = new List<SalesReturnItem>();
            var responseItems = new List<SalesReturnItemResponseDto>();

            foreach (var item in dto.Items)
            {
                if (item.Quantity <= 0)
                    throw new System.Exception($"Invalid return quantity for ItemId {item.ItemId}. Must be greater than 0.");

                // Prevent unreasonably large quantities
                if (item.Quantity > 999999.999m)
                    throw new System.Exception($"Invalid return quantity for ItemId {item.ItemId}. Maximum allowed is 999,999.999.");

                // Validate item exists at the return branch (where stock will be returned to)
                // Include variants for proper stock restoration
                var itemEntity = await _db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(i => i.Id == item.ItemId && i.BranchId == branchId);
                    
                if (itemEntity == null)
                    throw new System.Exception($"Item with ID {item.ItemId} not found at the return branch");

                // Validate item was in this specific invoice (match by variant too)
                var invoiceItem = invoice.SalesItems?.FirstOrDefault(si => si.ItemId == item.ItemId && si.VariantId == item.VariantId);
                if (invoiceItem == null)
                    throw new System.Exception($"Item '{itemEntity.ItemName}' was not in invoice {dto.BillNo}");

                if (invoiceItem.Quantity <= 0)
                    throw new System.Exception($"Invalid invoice quantity for item '{itemEntity.ItemName}' in invoice {dto.BillNo}.");

                // Calculate total already returned quantity for this item+variant from this invoice
                var alreadyReturned = await _db.SalesReturnItems
                    .Include(sri => sri.SalesReturnHeader)
                    .Where(sri => sri.SalesReturnHeader.InvoiceId == invoice.Id && sri.ItemId == item.ItemId && sri.VariantId == item.VariantId)
                    .SumAsync(sri => sri.Quantity);

                // Calculate available quantity for return from this invoice
                var purchasedQuantity = invoiceItem.Quantity;
                var availableForReturn = purchasedQuantity - alreadyReturned;

                if (item.Quantity > availableForReturn)
                    throw new System.Exception($"Cannot return {item.Quantity} of '{itemEntity.ItemName}'. Invoice has {purchasedQuantity}, already returned {alreadyReturned}. Available for return: {availableForReturn}");

                // Validate serial numbers if provided
                string? serialNumbersJson = null;
                if (item.SerialNumbers != null && item.SerialNumbers.Count > 0)
                {
                    // Serial numbers must exist in the original sale item
                    var soldSerials = DeserializeSerialNumbers(invoiceItem.SerialNumbersJson) ?? new List<string>();
                    if (soldSerials.Count == 0)
                        throw new System.Exception($"Item '{itemEntity.ItemName}' does not have serial numbers in this sale");

                    if (item.SerialNumbers.Count != (int)item.Quantity)
                        throw new System.Exception($"Number of serial numbers ({item.SerialNumbers.Count}) must match return quantity ({item.Quantity}) for item '{itemEntity.ItemName}'");

                    // Check serial numbers exist in the sale
                    var invalidSerials = item.SerialNumbers
                        .Where(sn => !soldSerials.Contains(sn, StringComparer.OrdinalIgnoreCase))
                        .ToList();
                    if (invalidSerials.Count > 0)
                        throw new System.Exception($"Serial number(s) not found in original sale: {string.Join(", ", invalidSerials)}");

                    // Check serial numbers haven't already been returned for this invoice
                    var alreadyReturnedSerials = await _db.SalesReturnItems
                        .Include(sri => sri.SalesReturnHeader)
                        .Where(sri => sri.SalesReturnHeader != null
                            && sri.SalesReturnHeader.InvoiceId == invoice.Id
                            && sri.ItemId == item.ItemId
                            && sri.VariantId == item.VariantId
                            && sri.SerialNumbersJson != null)
                        .Select(sri => sri.SerialNumbersJson)
                        .ToListAsync();

                    var returnedSerialsList = alreadyReturnedSerials
                        .SelectMany(json => DeserializeSerialNumbers(json) ?? new List<string>())
                        .ToList();

                    var duplicateSerials = item.SerialNumbers
                        .Where(sn => returnedSerialsList.Contains(sn, StringComparer.OrdinalIgnoreCase))
                        .ToList();
                    if (duplicateSerials.Count > 0)
                        throw new System.Exception($"Serial number(s) already returned: {string.Join(", ", duplicateSerials)}");

                    serialNumbersJson = SerializeSerialNumbers(item.SerialNumbers);
                }

                // Calculate return amounts based on the original invoice line, so discount + tax are respected.
                // (Do not trust client-provided Rate/Tax for refunds.)
                var unitTax = invoiceItem.Tax / invoiceItem.Quantity;
                var unitTotal = invoiceItem.Amount / invoiceItem.Quantity;
                var unitTaxable = invoiceItem.Rate; // Rate is the taxable amount per unit

                var returnTax = System.Math.Round(unitTax * item.Quantity, 2, System.MidpointRounding.AwayFromZero);
                var returnAmount = System.Math.Round(unitTotal * item.Quantity, 2, System.MidpointRounding.AwayFromZero);
                var returnTaxable = System.Math.Round(unitTaxable * item.Quantity, 2, System.MidpointRounding.AwayFromZero);
                
                totalAmount += returnAmount;
                totalTaxableAmount += returnTaxable;
                totalTax += returnTax;

                var costRate = invoiceItem.CostRate > 0 ? invoiceItem.CostRate : itemEntity.PurchaseRate;
                
                var returnItem = new SalesReturnItem
                {
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Rate = invoiceItem.Rate,
                    Tax = returnTax,
                    Amount = returnAmount,
                    CostRate = costRate, // Use original sale cost or current purchase rate
                    Reason = item.Reason,
                    Remarks = item.Remarks,
                    VariantId = invoiceItem.VariantId, // Copy variant info from original sale
                    Multiplier = invoiceItem.Multiplier,
                    SerialNumbersJson = serialNumbersJson
                };

                returnItems.Add(returnItem);

                // Increase stock for the returned item (handle variants)
                ItemVariant? variant = null;
                if (invoiceItem.VariantId.HasValue && itemEntity.HasVariants && itemEntity.Variants != null)
                {
                    variant = itemEntity.Variants.FirstOrDefault(v => v.Id == invoiceItem.VariantId.Value);
                }

                if (variant != null)
                {
                    if (itemEntity.VariantType == Domain.Enums.VariantType.Qty)
                    {
                        // Qty Variant: Restore to parent stock using multiplier
                        itemEntity.Stock += item.Quantity * invoiceItem.Multiplier;
                    }
                    else if (itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                    {
                        // Feature Variant: Restore to variant's own stock
                        variant.Stock += item.Quantity;
                    }
                }
                else
                {
                    // Simple item: Restore to item stock
                    itemEntity.Stock += item.Quantity;
                }
                await _itemRepository.UpdateAsync(itemEntity);

                // Restore serial numbers back to item's available list
                if (item.SerialNumbers != null && item.SerialNumbers.Count > 0)
                {
                    var itemSerials = DeserializeSerialNumbers(itemEntity.SerialNumbersJson) ?? new List<string>();
                    itemSerials.AddRange(item.SerialNumbers.Where(s => !itemSerials.Contains(s, StringComparer.OrdinalIgnoreCase)));
                    itemEntity.SerialNumbersJson = SerializeSerialNumbers(itemSerials);
                    await _itemRepository.UpdateAsync(itemEntity);
                }

                // Restore inventory batch for FIFO tracking
                await RestoreFifoBatchesAsync(item.ItemId, item.Quantity, _tenantService.GetCurrentStoreId(), branchId, costRate, invoiceItem.VariantId);

                responseItems.Add(new SalesReturnItemResponseDto
                {
                    Id = 0, // Will be set after save
                    ItemId = item.ItemId,
                    ItemName = itemEntity.ItemName,
                    VariantId = invoiceItem.VariantId,
                    VariantName = variant?.Name,
                    Multiplier = invoiceItem.Multiplier,
                    Quantity = item.Quantity,
                    Rate = invoiceItem.Rate,
                    Tax = returnTax,
                    Amount = returnAmount,
                    Reason = item.Reason,
                    Remarks = item.Remarks,
                    SerialNumbers = item.SerialNumbers
                });
            }

            returnHeader.TotalAmount = totalAmount;
            returnHeader.TaxableAmount = totalTaxableAmount;
            
            // Split tax based on TaxType (IGST/VAT → single amount; GST and legacy null → CGST+SGST)
            if (invoice.TaxType?.Equals("IGST", System.StringComparison.OrdinalIgnoreCase) == true
                || invoice.TaxType?.Equals("VAT", System.StringComparison.OrdinalIgnoreCase) == true)
            {
                // IGST or VAT: full amount in single bucket
                returnHeader.IgstAmount = totalTax;
                returnHeader.CgstAmount = 0;
                returnHeader.SgstAmount = 0;
            }
            else
            {
                // CGST + SGST (split equally)
                returnHeader.CgstAmount = System.Math.Round(totalTax / 2, 2, System.MidpointRounding.AwayFromZero);
                returnHeader.SgstAmount = totalTax - returnHeader.CgstAmount; // Avoid rounding errors
                returnHeader.IgstAmount = 0;
            }
            
            returnHeader.Items = returnItems;

            // Save to database
            _db.SalesReturnHeaders.Add(returnHeader);
            await _db.SaveChangesAsync();

            // Update invoice status based on returned items
            await UpdateInvoiceStatusAsync(invoice.Id);

            // Check if sale has credit component (Credit payment or Split Payment with credit portion)
            var hasCreditComponent = await HasCreditComponentAsync(invoice);

            // Create journal entry for sales return based on refund method
            if (hasCreditComponent && customerId.HasValue)
            {
                var customer = await _db.Customers
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(c => c.Id == customerId.Value);
                    
                if (dto.RefundMethod == Domain.Enums.RefundMethod.CreditNote)
                {
                    // CreditNote: Reduce customer outstanding balance
                    if (customer != null && customer.LedgerId.HasValue)
                    {
                        // Create journal entry for the return - reduces customer outstanding (with tax reversal)
                        await CreateSalesReturnJournalEntryAsync(
                            customer.LedgerId.Value, 
                            totalAmount, 
                            returnHeader.ReturnNumber, 
                            invoice.BillNo ?? "",
                            returnHeader.CgstAmount,
                            returnHeader.SgstAmount,
                            returnHeader.IgstAmount,
                            invoice.TaxType);
                        
                        // Update invoice balance if it was a credit sale
                        invoice.BalanceAmount = (invoice.BalanceAmount) - totalAmount;
                        if (invoice.BalanceAmount <= 0)
                        {
                            invoice.PaymentStatus = Domain.Enums.PaymentStatus.Paid;
                            invoice.BalanceAmount = 0;
                        }
                        await _db.SaveChangesAsync();
                    }
                    
                    if (customer != null)
                    {
                        customer.Balance += totalAmount;
                        // Adjust total purchases
                        customer.TotalPurchases -= totalAmount;
                        _db.Customers.Update(customer);
                        await _db.SaveChangesAsync();
                    }
                }
                else if (dto.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                {
                    // CashRefund: Give cash back to customer (different journal entry, with tax reversal)
                    await CreateCashRefundJournalEntryAsync(
                        totalAmount, 
                        returnHeader.ReturnNumber, 
                        invoice.BillNo ?? "", 
                        customer?.Name ?? "Customer",
                        returnHeader.CgstAmount,
                        returnHeader.SgstAmount,
                        returnHeader.IgstAmount,
                        invoice.TaxType);
                    
                    // For credit customers getting cash refund, do NOT reduce their outstanding
                    // The cash refund is separate from their credit balance
                    if (customer != null)
                    {
                        // Adjust total purchases only
                        customer.TotalPurchases -= totalAmount;
                        _db.Customers.Update(customer);
                        await _db.SaveChangesAsync();
                    }
                }
                else if (dto.RefundMethod == Domain.Enums.RefundMethod.BankTransfer)
                {
                    // BankTransfer: Transfer to customer's bank account (with tax reversal)
                    await CreateBankRefundJournalEntryAsync(
                        totalAmount, 
                        returnHeader.ReturnNumber, 
                        invoice.BillNo ?? "", 
                        customer?.Name ?? "Customer",
                        returnHeader.CgstAmount,
                        returnHeader.SgstAmount,
                        returnHeader.IgstAmount,
                        invoice.TaxType);
                    
                    if (customer != null)
                    {
                        customer.TotalPurchases -= totalAmount;
                        _db.Customers.Update(customer);
                        await _db.SaveChangesAsync();
                    }
                }
            }
            else if (!hasCreditComponent)
            {
                // Non-credit sales return (cash/card/upi sale being returned)
                if (dto.RefundMethod == Domain.Enums.RefundMethod.CashRefund)
                {
                    await CreateCashRefundJournalEntryAsync(
                        totalAmount, 
                        returnHeader.ReturnNumber, 
                        invoice.BillNo ?? "", 
                        "Walk-in Customer",
                        returnHeader.CgstAmount,
                        returnHeader.SgstAmount,
                        returnHeader.IgstAmount,
                        invoice.TaxType);
                }
                else if (dto.RefundMethod == Domain.Enums.RefundMethod.BankTransfer)
                {
                    await CreateBankRefundJournalEntryAsync(
                        totalAmount, 
                        returnHeader.ReturnNumber, 
                        invoice.BillNo ?? "", 
                        "Walk-in Customer",
                        returnHeader.CgstAmount,
                        returnHeader.SgstAmount,
                        returnHeader.IgstAmount,
                        invoice.TaxType);
                }
            }

            // Reload with user information
            var savedHeader = await _db.SalesReturnHeaders
                .Include(h => h.CreatedByUser)
                .Include(h => h.UpdatedByUser)
                .FirstOrDefaultAsync(h => h.Id == returnHeader.Id);

            await transaction.CommitAsync();

            // Update response with saved IDs
            for (int i = 0; i < responseItems.Count; i++)
            {
                responseItems[i].Id = returnHeader.Items.ElementAt(i).Id;
            }

            return new SalesReturnResponseDto
            {
                Id = returnHeader.Id,
                ReturnNumber = returnHeader.ReturnNumber,
                ReturnDate = returnHeader.ReturnDate,
                CustomerId = customerId,
                CustomerName = customerId.HasValue ? (await _customerRepository.GetByIdAsync(customerId.Value))?.Name ?? "Unknown Customer" : "Walk-in Customer",
                BillNo = dto.BillNo,
                BranchId = returnHeader.BranchId,
                RefundMethod = dto.RefundMethod,
                TotalAmount = totalAmount,
                Items = responseItems,
                CreatedAt = returnHeader.CreatedAt,
                UpdatedAt = returnHeader.UpdatedAt,
                CreatedByUserId = savedHeader?.CreatedByUserId,
                CreatedByUserName = savedHeader?.CreatedByUser?.FullName,
                CreatedByUserEmail = savedHeader?.CreatedByUser?.Email,
                UpdatedByUserId = savedHeader?.UpdatedByUserId,
                UpdatedByUserName = savedHeader?.UpdatedByUser?.FullName,
                UpdatedByUserEmail = savedHeader?.UpdatedByUser?.Email
            };
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<SalesReturnResponseDto> UpdateAsync(UpdateSalesReturnDto dto)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                // Get existing header with items
                var header = await _db.SalesReturnHeaders
                    .FilterByTenant(_tenantService)
                    .Include(h => h.Items)
                    .Include(h => h.Invoice)
                    .ThenInclude(i => i.SalesItems)
                    .FirstOrDefaultAsync(h => h.Id == dto.Id);

                if (header == null)
                    throw new Exception("Sales return not found");

                if (header.Invoice == null)
                    throw new Exception("Associated invoice not found");

                // Store old total amount for customer balance adjustment
                decimal oldTotalAmount = header.TotalAmount;

                // Revert stock for old items (remove stock from the branch where return was recorded)
                foreach (var oldItem in header.Items)
                {
                    var itemEntity = await _db.Items
                        .Include(i => i.Variants)
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(i => i.Id == oldItem.ItemId && i.BranchId == header.BranchId);
                        
                    if (itemEntity != null)
                    {
                        // Handle variant stock reversal
                        ItemVariant? variant = null;
                        if (oldItem.VariantId.HasValue && itemEntity.HasVariants && itemEntity.Variants != null)
                        {
                            variant = itemEntity.Variants.FirstOrDefault(v => v.Id == oldItem.VariantId.Value);
                        }

                        if (variant != null)
                        {
                            if (itemEntity.VariantType == Domain.Enums.VariantType.Qty)
                            {
                                itemEntity.Stock -= oldItem.Quantity * oldItem.Multiplier;
                            }
                            else if (itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                            {
                                variant.Stock -= oldItem.Quantity;
                            }
                        }
                        else
                        {
                            itemEntity.Stock -= oldItem.Quantity;
                        }
                        await _itemRepository.UpdateAsync(itemEntity);
                    }
                }

                // Remove old items
                _db.SalesReturnItems.RemoveRange(header.Items);

                // Update header
                header.ReturnDate = dto.ReturnDate;
                header.RefundMethod = dto.RefundMethod;
                header.UpdatedByUserId = _tenantService.GetCurrentUserId();
                header.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                // Validate and add new items
                decimal totalAmount = 0;
                var newItems = new List<SalesReturnItem>();

                foreach (var item in dto.Items)
                {
                    // Validate item is in the invoice (match by variant too)
                    var invoiceItem = header.Invoice?.SalesItems?.FirstOrDefault(si => si.ItemId == item.ItemId && si.VariantId == item.VariantId);
                    if (invoiceItem == null)
                        throw new Exception($"Item {item.ItemId} was not purchased in this invoice");

                    // Calculate already returned quantity (excluding current return since we removed items)
                    var alreadyReturned = await _db.SalesReturnItems
                        .Where(sri => sri.SalesReturnHeader.InvoiceId == header.InvoiceId 
                                   && sri.ItemId == item.ItemId
                                   && sri.VariantId == item.VariantId
                                   && sri.SalesReturnHeaderId != header.Id)
                        .SumAsync(sri => sri.Quantity);

                    var availableToReturn = invoiceItem.Quantity - alreadyReturned;

                    if (item.Quantity > availableToReturn)
                        throw new Exception($"Cannot return {item.Quantity} of item {item.ItemId}. Only {availableToReturn} available to return");

                    // Update stock at the branch where return is being recorded
                    var itemEntity = await _db.Items
                        .Include(i => i.Variants)
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(i => i.Id == item.ItemId && i.BranchId == header.BranchId);
                        
                    if (itemEntity == null)
                        throw new Exception($"Item {item.ItemId} not found at the return branch");

                    // Handle variant stock restoration
                    ItemVariant? variant = null;
                    if (invoiceItem.VariantId.HasValue && itemEntity.HasVariants && itemEntity.Variants != null)
                    {
                        variant = itemEntity.Variants.FirstOrDefault(v => v.Id == invoiceItem.VariantId.Value);
                    }

                    if (variant != null)
                    {
                        if (itemEntity.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            itemEntity.Stock += item.Quantity * invoiceItem.Multiplier;
                        }
                        else if (itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            variant.Stock += item.Quantity;
                        }
                    }
                    else
                    {
                        itemEntity.Stock += item.Quantity;
                    }
                    await _itemRepository.UpdateAsync(itemEntity);

                    // Add new return item
                    var returnItem = new SalesReturnItem
                    {
                        SalesReturnHeaderId = header.Id,
                        ItemId = item.ItemId,
                        Quantity = item.Quantity,
                        Rate = item.Rate,
                        Tax = item.Tax,
                        Amount = item.Amount,
                        CostRate = itemEntity.PurchaseRate, // Use current purchase rate for updated items
                        Reason = item.Reason,
                        Remarks = item.Remarks,
                        VariantId = invoiceItem.VariantId,
                        Multiplier = invoiceItem.Multiplier
                    };

                    newItems.Add(returnItem);
                    totalAmount += item.Amount;
                }

                header.TotalAmount = totalAmount;
                await _db.SalesReturnItems.AddRangeAsync(newItems);
                await _db.SaveChangesAsync();
                
                // Update invoice status based on returned items
                await UpdateInvoiceStatusAsync(header.InvoiceId!.Value);

                // Update customer balance if original sale had credit component (Credit or Split Payment with credit)
                var hasCreditComponent = await HasCreditComponentAsync(header.Invoice);
                if (hasCreditComponent && header.CustomerId.HasValue)
                {
                    var customer = await _db.Customers
                        .FilterByTenant(_tenantService)
                        .FirstOrDefaultAsync(c => c.Id == header.CustomerId.Value);
                        
                    if (customer != null)
                    {
                        // Revert old return adjustment
                        customer.Balance -= oldTotalAmount;
                        customer.TotalPurchases += oldTotalAmount;
                        
                        // Apply new return adjustment
                        customer.Balance += totalAmount;
                        customer.TotalPurchases -= totalAmount;
                        
                        _db.Customers.Update(customer);
                        await _db.SaveChangesAsync();
                    }
                }
                
                await transaction.CommitAsync();

                // Return updated response
                var updatedHeader = await _db.SalesReturnHeaders
                    .FilterByTenant(_tenantService)
                    .Include(h => h.Items)
                    .ThenInclude(i => i.Item)
                    .Include(h => h.Items)
                    .ThenInclude(i => i.Variant)
                    .Include(h => h.Customer)
                    .Include(h => h.Invoice)
                    .Include(h => h.CreatedByUser)
                    .Include(h => h.UpdatedByUser)
                    .FirstOrDefaultAsync(h => h.Id == header.Id);

                if (updatedHeader == null)
                    throw new Exception("Failed to retrieve updated sales return");

                return new SalesReturnResponseDto
                {
                    Id = updatedHeader.Id,
                    ReturnNumber = updatedHeader.ReturnNumber,
                    ReturnDate = updatedHeader.ReturnDate,
                    CustomerId = updatedHeader.CustomerId,
                    CustomerName = updatedHeader.Customer?.Name ?? string.Empty,
                    BillNo = updatedHeader.Invoice?.BillNo ?? string.Empty,
                    BranchId = updatedHeader.BranchId,
                    RefundMethod = updatedHeader.RefundMethod,
                    TotalAmount = updatedHeader.TotalAmount,
                    Items = updatedHeader.Items.Select(item => new SalesReturnItemResponseDto
                    {
                        Id = item.Id,
                        ItemId = item.ItemId,
                        ItemName = item.Item?.ItemName ?? string.Empty,
                        VariantId = item.VariantId,
                        VariantName = item.Variant?.Name,
                        Multiplier = item.Multiplier,
                        Quantity = item.Quantity,
                        Rate = item.Rate,
                        Tax = item.Tax,
                        Amount = item.Amount,
                        Reason = item.Reason,
                        Remarks = item.Remarks,
                        SerialNumbers = DeserializeSerialNumbers(item.SerialNumbersJson)
                    }).ToList(),
                    CreatedAt = updatedHeader.CreatedAt,
                    UpdatedAt = updatedHeader.UpdatedAt,
                    CreatedByUserId = updatedHeader.CreatedByUserId,
                    CreatedByUserName = updatedHeader.CreatedByUser?.FullName,
                    CreatedByUserEmail = updatedHeader.CreatedByUser?.Email,
                    UpdatedByUserId = updatedHeader.UpdatedByUserId,
                    UpdatedByUserName = updatedHeader.UpdatedByUser?.FullName,
                    UpdatedByUserEmail = updatedHeader.UpdatedByUser?.Email
                };
            }
            catch (Exception)
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task DeleteAsync(int id)
        {
            var header = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Include(h => h.Items)
                .FirstOrDefaultAsync(h => h.Id == id);

            if (header == null)
                throw new Exception("Sales return not found");

            // Revert stock for all items in the return
            foreach (var item in header.Items)
            {
                var itemEntity = await _db.Items
                    .Include(i => i.Variants)
                    .FilterByTenant(_tenantService)
                    .FirstOrDefaultAsync(i => i.Id == item.ItemId);
                    
                if (itemEntity != null)
                {
                    // Handle variant stock reversal
                    ItemVariant? variant = null;
                    if (item.VariantId.HasValue && itemEntity.HasVariants && itemEntity.Variants != null)
                    {
                        variant = itemEntity.Variants.FirstOrDefault(v => v.Id == item.VariantId.Value);
                    }

                    if (variant != null)
                    {
                        if (itemEntity.VariantType == Domain.Enums.VariantType.Qty)
                        {
                            itemEntity.Stock -= item.Quantity * item.Multiplier;
                        }
                        else if (itemEntity.VariantType == Domain.Enums.VariantType.Feature)
                        {
                            variant.Stock -= item.Quantity;
                        }
                    }
                    else
                    {
                        itemEntity.Stock -= item.Quantity;
                    }
                    await _itemRepository.UpdateAsync(itemEntity);

                    // Remove serial numbers from item (return is cancelled, item goes back to customer)
                    var returnedSerials = DeserializeSerialNumbers(item.SerialNumbersJson);
                    if (returnedSerials != null && returnedSerials.Count > 0)
                    {
                        var itemSerials = DeserializeSerialNumbers(itemEntity.SerialNumbersJson) ?? new List<string>();
                        itemSerials.RemoveAll(s => returnedSerials.Contains(s, StringComparer.OrdinalIgnoreCase));
                        itemEntity.SerialNumbersJson = itemSerials.Count > 0 ? SerializeSerialNumbers(itemSerials) : null;
                        await _itemRepository.UpdateAsync(itemEntity);
                    }
                }
            }

            // Delete the header (items will be cascade deleted)
            _db.SalesReturnHeaders.Remove(header);
            await _db.SaveChangesAsync();
        }

        private SalesReturnDto MapToDto(SalesReturn entity)
        {
            var customerName = entity.Customer?.Name ?? string.Empty;
            var itemName = entity.Item?.ItemName ?? string.Empty;
            return new SalesReturnDto
            {
                Id = entity.Id,
                ReturnNumber = entity.ReturnNumber,
                ReturnDate = entity.ReturnDate,
                CustomerId = entity.CustomerId,
                CustomerName = customerName,
                ItemId = entity.ItemId,
                ItemName = itemName,
                Quantity = entity.Quantity,
                Rate = entity.Rate,
                Tax = entity.Tax,
                RefundMethod = entity.RefundMethod,
                Reason = entity.Reason,
                Remarks = entity.Remarks,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt
            };
        }

        private async Task<string> GenerateReturnNumberAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            
            // Get all existing ReturnNumbers for this tenant that match the RET pattern
            var existingReturnNumbers = await _db.SalesReturnHeaders
                .FilterByTenant(_tenantService)
                .Where(r => r.ReturnNumber.StartsWith("RET"))
                .Select(r => r.ReturnNumber)
                .ToListAsync();
            
            // Extract the numeric parts and find the maximum
            int maxNumber = 0;
            foreach (var returnNumber in existingReturnNumbers)
            {
                // Extract number from "RET001", "RET002", etc.
                if (returnNumber.Length > 3 && int.TryParse(returnNumber.Substring(3), out int number))
                {
                    if (number > maxNumber)
                        maxNumber = number;
                }
            }
            
            // Generate the next ReturnNumber with verification loop
            var nextNumber = maxNumber + 1;
            string newReturnNumber;
            int attempts = 0;
            const int maxAttempts = 100;
            
            do
            {
                newReturnNumber = $"RET{nextNumber:D3}";
                
                // Verify this ReturnNumber doesn't already exist for this tenant
                var exists = await _db.SalesReturnHeaders
                    .FilterByTenant(_tenantService)
                    .AnyAsync(r => r.ReturnNumber == newReturnNumber);
                
                if (!exists)
                    break;
                
                nextNumber++;
                attempts++;
                
                if (attempts >= maxAttempts)
                    throw new Exception($"Unable to generate unique ReturnNumber after {maxAttempts} attempts. StoreId: {storeId}");
                
            } while (true);
            
            return newReturnNumber;
        }

        private async Task UpdateInvoiceStatusAsync(int invoiceId)
        {
            // Get the invoice with its items
            var invoice = await _db.SalesHeaders
                .Include(h => h.SalesItems)
                .FirstOrDefaultAsync(h => h.Id == invoiceId);

            if (invoice == null || invoice.SalesItems == null)
                return;

            // Get all returns for this invoice
            var returnedItems = await _db.SalesReturnItems
                .Include(sri => sri.SalesReturnHeader)
                .Where(sri => sri.SalesReturnHeader.InvoiceId == invoiceId)
                .ToListAsync();

            if (!returnedItems.Any())
            {
                invoice.Status = Domain.Enums.InvoiceStatus.Active;
            }
            else
            {
                // Check if all items are fully returned
                bool fullyReturned = true;

                foreach (var saleItem in invoice.SalesItems)
                {
                    var totalReturned = returnedItems
                        .Where(ri => ri.ItemId == saleItem.ItemId && ri.VariantId == saleItem.VariantId)
                        .Sum(ri => ri.Quantity);

                    if (totalReturned < saleItem.Quantity)
                    {
                        fullyReturned = false;
                        break;
                    }
                }

                invoice.Status = fullyReturned 
                    ? Domain.Enums.InvoiceStatus.FullyReturned 
                    : Domain.Enums.InvoiceStatus.PartiallyReturned;
            }

            await _db.SaveChangesAsync();
        }

        private async Task CreateSalesReturnJournalEntryAsync(int customerLedgerId, decimal amount, string returnNumber, string originalInvoiceNo, decimal cgstAmount, decimal sgstAmount, decimal igstAmount, string? taxType = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();
            
            // Get or create Sales Return ledger
            var salesReturnLedger = await GetOrCreateLedgerAsync("Sales Return", "Sales", storeId, branchId);

            // VAT uses the single-bucket (igst) amount but posts to "VAT Collected"
            var isVat = taxType?.Equals("VAT", System.StringComparison.OrdinalIgnoreCase) == true;
            var singleTaxLedgerTitle = isVat ? "VAT Collected" : "IGST Collected";
            var singleTaxLabel = isVat ? "VAT" : "IGST";

            // Get tax ledgers for reversal (filter by branch)
            var cgstLedger = await _db.Ledgers
                .Where(l => l.Title == "CGST Collected" && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();
            var sgstLedger = await _db.Ledgers
                .Where(l => l.Title == "SGST Collected" && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();
            var igstLedger = await _db.Ledgers
                .Where(l => l.Title == singleTaxLedgerTitle && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            // Generate voucher number
            var lastVoucher = await _db.JournalEntries
                .Where(je => je.StoreId == storeId && je.VoucherNo.StartsWith("SR-"))
                .OrderByDescending(je => je.VoucherNo)
                .Select(je => je.VoucherNo)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (!string.IsNullOrEmpty(lastVoucher) && lastVoucher.Length > 3)
            {
                int.TryParse(lastVoucher.Substring(3), out nextNumber);
                nextNumber++;
            }
            var voucherNo = $"SR-{nextNumber:D6}";

            // Calculate net amount (without tax)
            var totalTax = cgstAmount + sgstAmount + igstAmount;
            var netAmount = amount - totalTax;

            // Journal Entry: Debit Sales Return + Tax Ledgers, Credit Customer Ledger
            var journalEntry = new JournalEntry
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Description = $"Sales Return {returnNumber} against Invoice {originalInvoiceNo}",
                ReferenceType = "SalesReturn",
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Details = new List<JournalEntryDetail>(),
                CreatedByUserId = _tenantService.GetCurrentUserId()
            };

            // Debit Sales Return (contra revenue - net amount)
            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = salesReturnLedger.Id,
                DebitAmount = netAmount,
                CreditAmount = 0,
                Narration = $"Sales Return - {returnNumber}"
            });

            // Debit CGST Collected (tax reversal)
            if (cgstAmount > 0 && cgstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = cgstLedger.Id,
                    DebitAmount = cgstAmount,
                    CreditAmount = 0,
                    Narration = $"CGST Reversal - {returnNumber}"
                });
            }

            // Debit SGST Collected (tax reversal)
            if (sgstAmount > 0 && sgstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = sgstLedger.Id,
                    DebitAmount = sgstAmount,
                    CreditAmount = 0,
                    Narration = $"SGST Reversal - {returnNumber}"
                });
            }

            // Debit IGST/VAT Collected (tax reversal)
            if (igstAmount > 0 && igstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = igstLedger.Id,
                    DebitAmount = igstAmount,
                    CreditAmount = 0,
                    Narration = $"{singleTaxLabel} Reversal - {returnNumber}"
                });
            }

            // Credit Customer Ledger (reduce outstanding - total amount)
            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = customerLedgerId,
                DebitAmount = 0,
                CreditAmount = amount,
                Narration = $"Sales Return - {returnNumber}"
            });

            _db.JournalEntries.Add(journalEntry);
            await _db.SaveChangesAsync();
        }

        /// <summary>
        /// Create journal entry for cash refund: Debit Sales Return + Tax Ledgers, Credit Cash
        /// </summary>
        private async Task CreateCashRefundJournalEntryAsync(decimal amount, string returnNumber, string originalInvoiceNo, string customerName, decimal cgstAmount, decimal sgstAmount, decimal igstAmount, string? taxType = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();
            
            // Get or create Sales Return ledger
            var salesReturnLedger = await GetOrCreateLedgerAsync("Sales Return", "Sales", storeId, branchId);

            // Get or create Cash ledger
            var cashLedger = await GetOrCreateLedgerAsync("Cash", "Cash", storeId, branchId);

            // VAT uses the single-bucket (igst) amount but posts to "VAT Collected"
            var isVat = taxType?.Equals("VAT", System.StringComparison.OrdinalIgnoreCase) == true;
            var singleTaxLedgerTitle = isVat ? "VAT Collected" : "IGST Collected";
            var singleTaxLabel = isVat ? "VAT" : "IGST";

            // Get tax ledgers for reversal (filter by branch)
            var cgstLedger = await _db.Ledgers
                .Where(l => l.Title == "CGST Collected" && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();
            var sgstLedger = await _db.Ledgers
                .Where(l => l.Title == "SGST Collected" && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();
            var igstLedger = await _db.Ledgers
                .Where(l => l.Title == singleTaxLedgerTitle && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            // Generate voucher number
            var lastVoucher = await _db.JournalEntries
                .Where(je => je.StoreId == storeId && je.VoucherNo.StartsWith("CR-"))
                .OrderByDescending(je => je.VoucherNo)
                .Select(je => je.VoucherNo)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (!string.IsNullOrEmpty(lastVoucher) && lastVoucher.Length > 3)
            {
                int.TryParse(lastVoucher.Substring(3), out nextNumber);
                nextNumber++;
            }
            var voucherNo = $"CR-{nextNumber:D6}";

            // Calculate net amount (without tax)
            var totalTax = cgstAmount + sgstAmount + igstAmount;
            var netAmount = amount - totalTax;

            // Journal Entry: Debit Sales Return + Tax Ledgers, Credit Cash
            var journalEntry = new JournalEntry
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Description = $"Cash Refund for Sales Return {returnNumber} against Invoice {originalInvoiceNo} to {customerName}",
                ReferenceType = "CashRefund",
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Details = new List<JournalEntryDetail>(),
                CreatedByUserId = _tenantService.GetCurrentUserId()
            };

            // Debit Sales Return (contra revenue - net amount)
            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = salesReturnLedger.Id,
                DebitAmount = netAmount,
                CreditAmount = 0,
                Narration = $"Cash Refund - Sales Return {returnNumber}"
            });

            // Debit CGST Collected (tax reversal)
            if (cgstAmount > 0 && cgstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = cgstLedger.Id,
                    DebitAmount = cgstAmount,
                    CreditAmount = 0,
                    Narration = $"CGST Reversal - {returnNumber}"
                });
            }

            // Debit SGST Collected (tax reversal)
            if (sgstAmount > 0 && sgstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = sgstLedger.Id,
                    DebitAmount = sgstAmount,
                    CreditAmount = 0,
                    Narration = $"SGST Reversal - {returnNumber}"
                });
            }

            // Debit IGST/VAT Collected (tax reversal)
            if (igstAmount > 0 && igstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = igstLedger.Id,
                    DebitAmount = igstAmount,
                    CreditAmount = 0,
                    Narration = $"{singleTaxLabel} Reversal - {returnNumber}"
                });
            }

            // Credit Cash (money going out - total amount)
            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = cashLedger.Id,
                DebitAmount = 0,
                CreditAmount = amount,
                Narration = $"Cash Refund to {customerName} - {returnNumber}"
            });

            _db.JournalEntries.Add(journalEntry);
            await _db.SaveChangesAsync();
        }

        /// <summary>
        /// Create journal entry for bank transfer refund: Debit Sales Return + Tax Ledgers, Credit Bank
        /// </summary>
        private async Task CreateBankRefundJournalEntryAsync(decimal amount, string returnNumber, string originalInvoiceNo, string customerName, decimal cgstAmount, decimal sgstAmount, decimal igstAmount, string? taxType = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = _tenantService.GetCurrentBranchId();
            
            // Get or create Sales Return ledger
            var salesReturnLedger = await GetOrCreateLedgerAsync("Sales Return", "Sales", storeId, branchId);

            // Get or create Bank ledger
            var bankLedger = await GetOrCreateLedgerAsync("Bank", "Bank", storeId, branchId);

            // VAT uses the single-bucket (igst) amount but posts to "VAT Collected"
            var isVat = taxType?.Equals("VAT", System.StringComparison.OrdinalIgnoreCase) == true;
            var singleTaxLedgerTitle = isVat ? "VAT Collected" : "IGST Collected";
            var singleTaxLabel = isVat ? "VAT" : "IGST";

            // Get tax ledgers for reversal (filter by branch)
            var cgstLedger = await _db.Ledgers
                .Where(l => l.Title == "CGST Collected" && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();
            var sgstLedger = await _db.Ledgers
                .Where(l => l.Title == "SGST Collected" && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();
            var igstLedger = await _db.Ledgers
                .Where(l => l.Title == singleTaxLedgerTitle && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            // Generate voucher number
            var lastVoucher = await _db.JournalEntries
                .Where(je => je.StoreId == storeId && je.VoucherNo.StartsWith("BR-"))
                .OrderByDescending(je => je.VoucherNo)
                .Select(je => je.VoucherNo)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (!string.IsNullOrEmpty(lastVoucher) && lastVoucher.Length > 3)
            {
                int.TryParse(lastVoucher.Substring(3), out nextNumber);
                nextNumber++;
            }
            var voucherNo = $"BR-{nextNumber:D6}";

            // Calculate net amount (without tax)
            var totalTax = cgstAmount + sgstAmount + igstAmount;
            var netAmount = amount - totalTax;

            // Journal Entry: Debit Sales Return + Tax Ledgers, Credit Bank
            var journalEntry = new JournalEntry
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Description = $"Bank Transfer Refund for Sales Return {returnNumber} against Invoice {originalInvoiceNo} to {customerName}",
                ReferenceType = "BankRefund",
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Details = new List<JournalEntryDetail>(),
                CreatedByUserId = _tenantService.GetCurrentUserId()
            };

            // Debit Sales Return (contra revenue - net amount)
            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = salesReturnLedger.Id,
                DebitAmount = netAmount,
                CreditAmount = 0,
                Narration = $"Bank Refund - Sales Return {returnNumber}"
            });

            // Debit CGST Collected (tax reversal)
            if (cgstAmount > 0 && cgstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = cgstLedger.Id,
                    DebitAmount = cgstAmount,
                    CreditAmount = 0,
                    Narration = $"CGST Reversal - {returnNumber}"
                });
            }

            // Debit SGST Collected (tax reversal)
            if (sgstAmount > 0 && sgstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = sgstLedger.Id,
                    DebitAmount = sgstAmount,
                    CreditAmount = 0,
                    Narration = $"SGST Reversal - {returnNumber}"
                });
            }

            // Debit IGST/VAT Collected (tax reversal)
            if (igstAmount > 0 && igstLedger != null)
            {
                journalEntry.Details.Add(new JournalEntryDetail
                {
                    LedgerId = igstLedger.Id,
                    DebitAmount = igstAmount,
                    CreditAmount = 0,
                    Narration = $"{singleTaxLabel} Reversal - {returnNumber}"
                });
            }

            // Credit Bank (money transferred out - total amount)
            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = bankLedger.Id,
                DebitAmount = 0,
                CreditAmount = amount,
                Narration = $"Bank Transfer Refund to {customerName} - {returnNumber}"
            });

            _db.JournalEntries.Add(journalEntry);
            await _db.SaveChangesAsync();
        }

        /// <summary>
        /// Finds an existing ledger by title, store, and branch — or creates one if it doesn't exist.
        /// </summary>
        private async Task<Ledger> GetOrCreateLedgerAsync(string title, string accountGroupName, int? storeId, int? branchId)
        {
            var ledger = await _db.Ledgers
                .Where(l => l.Title == title && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            if (ledger != null)
                return ledger;

            var accountGroup = await _db.AccountGroups
                .FirstOrDefaultAsync(ag => ag.GroupName == accountGroupName && ag.StoreId == null);

            var ledgerCode = await GenerateLedgerCodeAsync(storeId);

            ledger = new Ledger
            {
                Title = title,
                AccountGroupId = accountGroup?.Id ?? 1,
                StoreId = storeId,
                BranchId = branchId,
                LedgerCode = ledgerCode
            };

            _db.Ledgers.Add(ledger);
            await _db.SaveChangesAsync();

            return ledger;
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
        /// Restores quantity to inventory batches when a sale is returned.
        /// Tries to find matching batch or creates new one.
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
                var newBatch = new InventoryBatch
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
            
            await _db.SaveChangesAsync();
        }

        private static string ConvertAmountToWords(decimal amount)
        {
            if (amount == 0) return "Zero Rupees Only";

            var rupees = (long)System.Math.Floor(amount);
            var paise = (int)System.Math.Round((amount - rupees) * 100);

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
    }
}
