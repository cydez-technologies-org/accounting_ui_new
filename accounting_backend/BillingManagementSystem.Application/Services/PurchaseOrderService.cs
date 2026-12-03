using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Purchase;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using System.Linq;
using System.Net;
using System.Collections.Generic;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
        public class PurchaseOrderService : IPurchaseOrderService
        {
            private readonly IPurchaseOrderRepository _purchaseOrderRepository;
            private readonly IVendorRepository _vendorRepository;
            private readonly IItemRepository _itemRepository;
            private readonly IBranchRepository _branchRepository;
            private readonly IEmailSender _emailSender;
            private readonly ITenantService _tenantService;
            private readonly IPurchaseService _purchaseService;

            public PurchaseOrderService(IPurchaseOrderRepository purchaseOrderRepository, IVendorRepository vendorRepository, IItemRepository itemRepository, IBranchRepository branchRepository, IEmailSender emailSender, ITenantService tenantService, IPurchaseService purchaseService)
            {
                _purchaseOrderRepository = purchaseOrderRepository;
                _vendorRepository = vendorRepository;
                _itemRepository = itemRepository;
                _branchRepository = branchRepository;
                _emailSender = emailSender;
                _tenantService = tenantService;
                _purchaseService = purchaseService;
            }

            public async Task<bool> SendToVendorAsync(int purchaseOrderId)
            {
                try
                {
                    var order = await _purchaseOrderRepository.GetByIdAsync(purchaseOrderId);
                    if (order == null)
                        return false;

                    var vendor = await _vendorRepository.GetByIdAsync(order.VendorId);
                    if (vendor == null || string.IsNullOrWhiteSpace(vendor.Email))
                        return false;

                    var subject = $"Purchase Order #{order.OrderNumber}";
                    var htmlBody = await GeneratePurchaseOrderEmailHtml(order, vendor);

                    return await _emailSender.SendEmailAsync(vendor.Email, subject, htmlBody);
                }
                catch
                {
                    return false;
                }
            }

            private async Task<string> GeneratePurchaseOrderEmailHtml(PurchaseOrderHeader order, Vendor vendor)
            {
                var itemsHtml = new System.Text.StringBuilder();
                foreach (var oi in order.PurchaseOrderItems)
                {
                    var itemName = oi.Item?.ItemName;
                    if (string.IsNullOrWhiteSpace(itemName))
                    {
                        var itemEntity = await _itemRepository.GetByIdAsync(oi.ItemId);
                        itemName = itemEntity?.ItemName ?? "Item";
                    }

                    itemsHtml.Append($"<tr>" +
                        $"<td style='padding: 8px; border: 1px solid #ddd;'>{WebUtility.HtmlEncode(itemName)}</td>" +
                        $"<td style='padding: 8px; border: 1px solid #ddd; text-align: center;'>{oi.Quantity}</td>" +
                        $"<td style='padding: 8px; border: 1px solid #ddd; text-align: right;'>{oi.Rate:N2}</td>" +
                        $"<td style='padding: 8px; border: 1px solid #ddd; text-align: center;'>{oi.TaxPercent:N0}%</td>" +
                        $"<td style='padding: 8px; border: 1px solid #ddd; text-align: right;'>{oi.TaxAmount:N2}</td>" +
                        $"<td style='padding: 8px; border: 1px solid #ddd; text-align: right;'>{oi.LineTotal:N2}</td>" +
                        $"</tr>");
                }

                return $@"
                <div style='font-family: Arial, sans-serif; max-width: 600px; margin: 0 auto;'>
                    <h2 style='color: #333; border-bottom: 2px solid #4CAF50; padding-bottom: 10px;'>Purchase Order #{WebUtility.HtmlEncode(order.OrderNumber)}</h2>
                    
                    <div style='margin-bottom: 20px;'>
                        <p><strong>Date:</strong> {order.OrderDate:dd MMM yyyy}</p>
                        <p><strong>Vendor:</strong> {WebUtility.HtmlEncode(vendor.VendorName)}</p>
                        {(string.IsNullOrEmpty(vendor.MobileNumber) ? "" : $"<p><strong>Mobile:</strong> {WebUtility.HtmlEncode(vendor.MobileNumber)}</p>")}
                    </div>

                    <table style='width: 100%; border-collapse: collapse; margin-bottom: 20px;'>
                        <thead>
                            <tr style='background-color: #4CAF50; color: white;'>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: left;'>Item</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: center;'>Qty</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: right;'>Rate</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: center;'>Tax %</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: right;'>Tax Amt</th>
                                <th style='padding: 10px; border: 1px solid #ddd; text-align: right;'>Amount</th>
                            </tr>
                        </thead>
                        <tbody>
                            {itemsHtml}
                        </tbody>
                    </table>

                    <div style='text-align: right; margin-top: 20px;'>
                        <p><strong>Sub Total:</strong> {order.SubTotal:N2}</p>
                        <p><strong>Tax Amount:</strong> {order.TaxAmount:N2}</p>
                        {(order.DiscountAmount > 0 ? $"<p><strong>Discount:</strong> {order.DiscountAmount:N2}</p>" : "")}
                        <p style='font-size: 18px; color: #4CAF50;'><strong>Grand Total: {order.GrandTotal:N2}</strong></p>
                    </div>

                    {(string.IsNullOrEmpty(order.Remarks) ? "" : $"<div style='margin-top: 20px; padding: 10px; background-color: #f9f9f9; border-left: 4px solid #4CAF50;'><strong>Remarks:</strong> {WebUtility.HtmlEncode(order.Remarks)}</div>")}

                    <p style='margin-top: 30px; color: #666; font-size: 12px;'>This is a computer-generated purchase order. Please contact us for any queries.</p>
                </div>";
            }

        public async Task<PurchaseOrderHeaderDto> CreateAsync(CreatePurchaseOrderDto dto)
        {
            var branch = await _branchRepository.GetByIdAsync(dto.BranchId);
            if (branch == null)
                throw new System.ArgumentException("Branch not found", nameof(dto.BranchId));

            var vendor = await _vendorRepository.GetByIdAsync(dto.VendorId);
            if (vendor == null)
                throw new System.ArgumentException("Vendor not found", nameof(dto.VendorId));

            var orderNumber = await GenerateOrderNumberAsync();

            var orderItems = new List<PurchaseOrderItem>();
            decimal calculatedSubTotal = 0m;
            decimal calculatedTaxAmount = 0m;

            foreach (var itemDto in dto.PurchaseOrderItems)
            {
                var item = await _itemRepository.GetByIdAsync(itemDto.ItemId);
                if (item == null)
                    throw new System.ArgumentException($"Item not found: {itemDto.ItemId}", nameof(itemDto.ItemId));

                var taxPercent = item.Tax;

                // Calculate cost, costInc, gross, discountAmount, taxAmount, lineTotal
                // Same logic as Purchase but NO stock/inventory impact
                decimal cost, costInc, gross, discountAmount, taxAmount, lineTotal;

                if (itemDto.PurchaseTaxInclusive)
                {
                    var unitBasePrice = System.Math.Round(itemDto.Rate / (1 + taxPercent / 100m), 2);
                    gross = RoundCurrency(unitBasePrice * itemDto.Quantity);
                    discountAmount = RoundCurrency(gross * itemDto.DiscountPercent / 100m);
                    cost = RoundCurrency(gross - discountAmount);
                    taxAmount = RoundCurrency(cost * taxPercent / 100m);
                    costInc = RoundCurrency(cost + taxAmount);
                    lineTotal = costInc;
                }
                else
                {
                    gross = RoundCurrency(itemDto.Rate * itemDto.Quantity);
                    discountAmount = RoundCurrency(gross * itemDto.DiscountPercent / 100m);
                    cost = RoundCurrency(gross - discountAmount);
                    taxAmount = RoundCurrency(cost * taxPercent / 100m);
                    costInc = RoundCurrency(cost + taxAmount);
                    lineTotal = costInc;
                }

                orderItems.Add(new PurchaseOrderItem
                {
                    ItemId = itemDto.ItemId,
                    Quantity = itemDto.Quantity,
                    Rate = itemDto.Rate,
                    SaleRate = itemDto.SaleRate,
                    MRP = itemDto.MRP,
                    Cost = cost,
                    CostInc = costInc,
                    Gross = gross,
                    TaxPercent = taxPercent,
                    TaxAmount = taxAmount,
                    DiscountPercent = itemDto.DiscountPercent,
                    DiscountAmount = discountAmount,
                    LineTotal = lineTotal,
                    SaleTaxInclusive = itemDto.SaleTaxInclusive,
                    PurchaseTaxInclusive = itemDto.PurchaseTaxInclusive,
                    VariantId = itemDto.VariantId,
                    Multiplier = itemDto.Multiplier,
                    VariantName = itemDto.VariantName
                });

                calculatedSubTotal += cost;
                calculatedTaxAmount += taxAmount;
            }

            var grandTotal = RoundCurrency(calculatedSubTotal + calculatedTaxAmount);

            var order = new PurchaseOrderHeader
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId,
                VendorId = dto.VendorId,
                OrderNumber = orderNumber,
                OrderDate = dto.OrderDate,
                SubTotal = RoundCurrency(calculatedSubTotal),
                TaxAmount = RoundCurrency(calculatedTaxAmount),
                DiscountAmount = dto.DiscountAmount,
                GrandTotal = grandTotal,
                PaymentType = dto.PaymentType,
                TaxType = dto.TaxType,
                Remarks = dto.Remarks,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                PurchaseOrderItems = orderItems
            };

            var created = await _purchaseOrderRepository.AddAsync(order);

            // Automatically send email to vendor
            try
            {
                await SendToVendorAsync(created.PurchaseOrderId);
            }
            catch
            {
                // Email failure should not block purchase order creation
            }

            return await MapToDtoAsync(created);
        }

        private async Task<string> GenerateOrderNumberAsync()
        {
            var allOrders = await _purchaseOrderRepository.GetAllAsync();
            var lastOrderNumber = allOrders
                .OrderByDescending(o => o.PurchaseOrderId)
                .Select(o => o.OrderNumber)
                .FirstOrDefault();

            if (string.IsNullOrEmpty(lastOrderNumber))
                return $"PO-{DateTimeHelper.Now(_tenantService.GetCountryCode()):yyyyMMdd}-0001";

            var parts = lastOrderNumber.Split('-');
            if (parts.Length == 3 && int.TryParse(parts[2], out var sequence))
            {
                var lastDate = parts[1];
                var currentDate = DateTimeHelper.Now(_tenantService.GetCountryCode()).ToString("yyyyMMdd");
                return lastDate == currentDate
                    ? $"PO-{currentDate}-{(sequence + 1):D4}"
                    : $"PO-{currentDate}-0001";
            }
            return $"PO-{DateTimeHelper.Now(_tenantService.GetCountryCode()):yyyyMMdd}-0001";
        }

        public async Task<IEnumerable<PurchaseOrderHeaderDto>> GetAllAsync()
        {
            var orders = await _purchaseOrderRepository.GetAllAsync();
            var result = new List<PurchaseOrderHeaderDto>();
            foreach (var order in orders)
                result.Add(await MapToDtoAsync(order));
            return result;
        }

        public async Task<PaginatedResult<PurchaseOrderHeaderDto>> GetAllAsync(int page, int pageSize, string? search = null)
        {
            var (orders, totalCount) = await _purchaseOrderRepository.GetAllAsync(page, pageSize, search);
            var dtos = new List<PurchaseOrderHeaderDto>();
            foreach (var order in orders)
                dtos.Add(await MapToDtoAsync(order));

            return new PaginatedResult<PurchaseOrderHeaderDto>
            {
                Data = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<PaginatedResult<PurchaseOrderHeaderDto>> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? orderNumber = null, DateTime? orderDate = null)
        {
            var (orders, totalCount) = await _purchaseOrderRepository.FilterAsync(page, pageSize, vendorId, branchId, orderNumber, orderDate);
            var dtos = new List<PurchaseOrderHeaderDto>();
            foreach (var order in orders)
                dtos.Add(await MapToDtoAsync(order));

            return new PaginatedResult<PurchaseOrderHeaderDto>
            {
                Data = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<PurchaseOrderHeaderDto?> GetByIdAsync(int id)
        {
            var order = await _purchaseOrderRepository.GetByIdAsync(id);
            if (order == null) return null;
            return await MapToDtoAsync(order);
        }

        public async Task<PurchaseOrderHeaderDto?> UpdateAsync(int id, UpdatePurchaseOrderDto dto)
        {
            var existingOrder = await _purchaseOrderRepository.GetByIdAsync(id);
            if (existingOrder == null) return null;

            var vendor = await _vendorRepository.GetByIdAsync(dto.VendorId);
            if (vendor == null)
                throw new System.ArgumentException("Vendor not found", nameof(dto.VendorId));

            var orderItems = new List<PurchaseOrderItem>();
            decimal calculatedSubTotal = 0m;
            decimal calculatedTaxAmount = 0m;

            foreach (var itemDto in dto.PurchaseOrderItems)
            {
                var item = await _itemRepository.GetByIdAsync(itemDto.ItemId);
                if (item == null)
                    throw new System.ArgumentException($"Item not found: {itemDto.ItemId}", nameof(itemDto.ItemId));

                var taxPercent = item.Tax;
                decimal cost, costInc, gross, discountAmount, taxAmount, lineTotal;

                if (itemDto.PurchaseTaxInclusive)
                {
                    var unitBasePrice = System.Math.Round(itemDto.Rate / (1 + taxPercent / 100m), 2);
                    gross = RoundCurrency(unitBasePrice * itemDto.Quantity);
                    discountAmount = RoundCurrency(gross * itemDto.DiscountPercent / 100m);
                    cost = RoundCurrency(gross - discountAmount);
                    taxAmount = RoundCurrency(cost * taxPercent / 100m);
                    costInc = RoundCurrency(cost + taxAmount);
                    lineTotal = costInc;
                }
                else
                {
                    gross = RoundCurrency(itemDto.Rate * itemDto.Quantity);
                    discountAmount = RoundCurrency(gross * itemDto.DiscountPercent / 100m);
                    cost = RoundCurrency(gross - discountAmount);
                    taxAmount = RoundCurrency(cost * taxPercent / 100m);
                    costInc = RoundCurrency(cost + taxAmount);
                    lineTotal = costInc;
                }

                orderItems.Add(new PurchaseOrderItem
                {
                    ItemId = itemDto.ItemId,
                    Quantity = itemDto.Quantity,
                    Rate = itemDto.Rate,
                    SaleRate = itemDto.SaleRate,
                    MRP = itemDto.MRP,
                    Cost = cost,
                    CostInc = costInc,
                    Gross = gross,
                    TaxPercent = taxPercent,
                    TaxAmount = taxAmount,
                    DiscountPercent = itemDto.DiscountPercent,
                    DiscountAmount = discountAmount,
                    LineTotal = lineTotal,
                    SaleTaxInclusive = itemDto.SaleTaxInclusive,
                    PurchaseTaxInclusive = itemDto.PurchaseTaxInclusive,
                    VariantId = itemDto.VariantId,
                    Multiplier = itemDto.Multiplier,
                    VariantName = itemDto.VariantName
                });

                calculatedSubTotal += cost;
                calculatedTaxAmount += taxAmount;
            }

            var grandTotal = RoundCurrency(calculatedSubTotal + calculatedTaxAmount);

            existingOrder.VendorId = dto.VendorId;
            existingOrder.OrderDate = dto.OrderDate;
            existingOrder.SubTotal = RoundCurrency(calculatedSubTotal);
            existingOrder.TaxAmount = RoundCurrency(calculatedTaxAmount);
            existingOrder.DiscountAmount = dto.DiscountAmount;
            existingOrder.GrandTotal = grandTotal;
            existingOrder.PaymentType = dto.PaymentType;
            existingOrder.TaxType = dto.TaxType;
            existingOrder.Remarks = dto.Remarks;
            existingOrder.PurchaseOrderItems = orderItems;

            await _purchaseOrderRepository.UpdateAsync(existingOrder);
            return await MapToDtoAsync(existingOrder);
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var order = await _purchaseOrderRepository.GetByIdAsync(id);
            if (order == null) return false;
            await _purchaseOrderRepository.DeleteAsync(order);
            return true;
        }

        public async Task<bool> DeleteItemAsync(int purchaseOrderItemId)
        {
            return await _purchaseOrderRepository.DeletePurchaseOrderItemAsync(purchaseOrderItemId);
        }

        public async Task<PurchaseHeaderDto> ConvertToPurchaseAsync(int purchaseOrderId, CreatePurchaseOrderDto dto)
        {
            var order = await _purchaseOrderRepository.GetByIdAsync(purchaseOrderId);
            if (order == null)
                throw new System.ArgumentException("Purchase order not found.");

            if (order.ConvertedToPurchaseId.HasValue)
                throw new System.InvalidOperationException($"This purchase order has already been converted to Purchase #{order.ConvertedToPurchaseId}.");

            // PaymentType and TaxType are required for conversion
            if (string.IsNullOrWhiteSpace(dto.PaymentType))
                throw new System.ArgumentException("PaymentType is required for conversion.");
            if (string.IsNullOrWhiteSpace(dto.TaxType))
                throw new System.ArgumentException("TaxType is required for conversion.");

            // Build CreatePurchaseDto from the submitted data (user may have modified items)
            var createPurchaseDto = new CreatePurchaseDto
            {
                BranchId = dto.BranchId,
                VendorId = dto.VendorId,
                InvoiceDate = dto.OrderDate,
                SubTotal = dto.SubTotal,
                TaxAmount = dto.TaxAmount,
                DiscountAmount = dto.DiscountAmount,
                GrandTotal = dto.GrandTotal,
                PaymentType = dto.PaymentType,
                TaxType = dto.TaxType,
                Remarks = dto.Remarks,
                PurchaseItems = dto.PurchaseOrderItems.Select(i => new CreatePurchaseItemDto
                {
                    ItemId = i.ItemId,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    SaleRate = i.SaleRate,
                    MRP = i.MRP,
                    DiscountPercent = i.DiscountPercent,
                    SaleTaxInclusive = i.SaleTaxInclusive,
                    PurchaseTaxInclusive = i.PurchaseTaxInclusive,
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier,
                    VariantName = i.VariantName,
                    SerialNumbers = i.SerialNumbers
                }).ToList()
            };

            // Create actual purchase (with stock, inventory batches, journal entries)
            var createdPurchase = await _purchaseService.CreateAsync(createPurchaseDto);

            // Mark order as converted
            order.ConvertedToPurchaseId = createdPurchase.PurchaseId;
            order.PaymentType = createdPurchase.PaymentType;
            order.TaxType = dto.TaxType;
            await _purchaseOrderRepository.UpdateAsync(order);

            return createdPurchase;
        }

        private static decimal RoundCurrency(decimal value)
            => System.Math.Round(value, 2, System.MidpointRounding.AwayFromZero);

        private sealed record TaxBreakup(decimal SgstAmount, decimal CgstAmount, decimal IgstAmount);

        private static TaxBreakup CalculateTaxBreakup(decimal taxAmount, string? taxType)
        {
            var normalizedTax = RoundCurrency(taxAmount);
            if (taxType == "GST")
            {
                var sgst = RoundCurrency(normalizedTax / 2m);
                var cgst = RoundCurrency(normalizedTax - sgst);
                return new TaxBreakup(sgst, cgst, 0m);
            }
            return new TaxBreakup(0m, 0m, normalizedTax);
        }

        private async Task<PurchaseOrderHeaderDto> MapToDtoAsync(PurchaseOrderHeader order)
        {
            var vendor = await _vendorRepository.GetByIdAsync(order.VendorId);
            var branch = order.BranchId.HasValue ? await _branchRepository.GetByIdAsync(order.BranchId.Value) : null;

            // Calculate header-level tax breakup
            var headerTaxBreakup = CalculateTaxBreakup(order.TaxAmount, order.TaxType);
            // VAT amount is carried in the Igst bucket internally; expose it as VatAmount only
            var isVatOrder = order.TaxType == "VAT";

            return new PurchaseOrderHeaderDto
            {
                PurchaseOrderId = order.PurchaseOrderId,
                BranchId = order.BranchId ?? 0,
                BranchName = branch?.BranchName ?? string.Empty,
                VendorId = order.VendorId,
                VendorName = vendor?.VendorName ?? string.Empty,
                OrderNumber = order.OrderNumber,
                OrderDate = order.OrderDate,
                SubTotal = order.SubTotal,
                TaxAmount = order.TaxAmount,
                SgstAmount = headerTaxBreakup.SgstAmount,
                CgstAmount = headerTaxBreakup.CgstAmount,
                IgstAmount = isVatOrder ? 0m : headerTaxBreakup.IgstAmount,
                VatAmount = isVatOrder ? headerTaxBreakup.IgstAmount : 0m,
                TaxType = order.TaxType,
                DiscountAmount = order.DiscountAmount,
                GrandTotal = order.GrandTotal,
                PaymentType = order.PaymentType,
                Remarks = order.Remarks,
                CreatedDate = order.CreatedDate,
                ConvertedToPurchaseId = order.ConvertedToPurchaseId,
                PurchaseOrderItems = order.PurchaseOrderItems.Select(i =>
                {
                    var itemTaxBreakup = CalculateTaxBreakup(i.TaxAmount, order.TaxType);
                    return new PurchaseOrderItemDto
                    {
                        PurchaseOrderItemId = i.PurchaseOrderItemId,
                        ItemId = i.ItemId,
                        ItemName = i.Item?.ItemName ?? string.Empty,
                        ItemImageUrl = i.Item?.ImageUrl,
                        ItemCode = i.Item?.ItemCode ?? string.Empty,
                        Quantity = i.Quantity,
                        Rate = i.Rate,
                        SaleRate = i.SaleRate,
                        MRP = i.MRP,
                        Cost = i.Cost,
                        CostInc = i.CostInc,
                        Gross = i.Gross,
                        DiscountPercent = i.DiscountPercent,
                        DiscountAmount = i.DiscountAmount,
                        TaxPercent = i.TaxPercent,
                        TaxAmount = i.TaxAmount,
                        SgstAmount = itemTaxBreakup.SgstAmount,
                        CgstAmount = itemTaxBreakup.CgstAmount,
                        IgstAmount = isVatOrder ? 0m : itemTaxBreakup.IgstAmount,
                        VatAmount = isVatOrder ? itemTaxBreakup.IgstAmount : 0m,
                        TaxType = order.TaxType,
                        LineTotal = i.LineTotal,
                        SaleTaxInclusive = i.SaleTaxInclusive,
                        PurchaseTaxInclusive = i.PurchaseTaxInclusive,
                        VariantId = i.VariantId,
                        Multiplier = i.Multiplier,
                        VariantName = i.VariantName ?? i.Variant?.Name,
                        SerialNumberAvailable = i.Item?.SerialNumberAvailable ?? false
                    };
                }).ToList()
            };
        }
    }
}
