using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Application.Dtos.ReceiptVoucher;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "SuperAdmin,Administrator,Manager")]
    public class AdminOnlineOrdersController(
        ApplicationDbContext context,
        IReceiptVoucherService receiptVoucherService,
        ITenantService tenantService) : ControllerBase
    {
        private int? GetStoreId() =>
            int.TryParse(User.FindFirst("StoreId")?.Value, out var id) ? id : null;

        private int? GetBranchId() =>
            int.TryParse(User.FindFirst("BranchId")?.Value, out var id) ? id : null;

        /// <summary>
        /// List all online orders for the admin's branch. Filter by status optionally.
        /// GET /api/AdminOnlineOrders?branchId=1&status=Pending
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetOrders(
            [FromQuery] int? branchId,
            [FromQuery] string? status,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            // Use branchId from query or fall back to the admin's own branch
            var targetBranchId = branchId ?? GetBranchId();

            var query = context.BuyerOrders
                .Include(o => o.Items)
                .Where(o => o.StoreId == storeId);

            if (targetBranchId.HasValue)
                query = query.Where(o => o.BranchId == targetBranchId.Value);

            // Filter by status name if provided (e.g. "Pending", "Confirmed")
            if (!string.IsNullOrWhiteSpace(status) &&
                Enum.TryParse<BuyerOrderStatus>(status, ignoreCase: true, out var parsedStatus))
            {
                query = query.Where(o => o.Status == parsedStatus);
            }

            var totalCount = await query.CountAsync();

            var orders = await query
                .OrderByDescending(o => o.PlacedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(o => new AdminOrderSummaryDto
                {
                    Id = o.Id,
                    OrderNumber = o.OrderNumber,
                    BuyerUserId = o.BuyerUserId,
                    BuyerName = o.ReceiverName,
                    BuyerPhone = o.ReceiverPhone,
                    Status = o.Status.ToString(),
                    PaymentMethod = o.PaymentMethod,
                    TotalAmount = o.TotalAmount,
                    ItemCount = o.Items.Count,
                    PlacedAt = o.PlacedAt,
                    DeliveryLatitude = o.Latitude,
                    DeliveryLongitude = o.Longitude,
                    DeliveryAddress = (o.HouseFlatFloor + ", " + o.BuildingStreet + ", " + o.AreaLocality + ", " + o.City + " " + o.Pincode).Trim(),
                    Fulfilment = o.Fulfilment,
                    DeliveryMethod = o.DeliveryMethod
                })
                .ToListAsync();

            return Ok(new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = orders
            });
        }

        /// <summary>
        /// Get full detail of a single order
        /// GET /api/AdminOnlineOrders/{id}
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetOrder(int id)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var order = await context.BuyerOrders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id && o.StoreId == storeId);

            if (order == null)
                return NotFound(new { Message = "Order not found." });

            var addressParts = new[] { order.HouseFlatFloor, order.BuildingStreet, order.AreaLocality, order.City, order.State, order.Pincode }
                .Where(p => !string.IsNullOrWhiteSpace(p));

            return Ok(new BuyerOrderResponseDto
            {
                Id = order.Id,
                OrderNumber = order.OrderNumber,
                PaymentMethod = order.PaymentMethod,
                Status = order.Status.ToString(),
                SubTotal = order.SubTotal,
                DeliveryFee = order.DeliveryFee,
                HandlingFee = order.HandlingFee,
                TotalAmount = order.TotalAmount,
                TaxAmount = order.TaxAmount,
                TaxIncludedAmount = order.TaxIncludedAmount,
                Fulfilment = order.Fulfilment,
                DeliveryMethod = order.DeliveryMethod,
                DeliveryTimeText = order.DeliveryTimeText,
                ReceiverName = order.ReceiverName,
                ReceiverPhone = order.ReceiverPhone,
                DeliveryAddress = string.Join(", ", addressParts),
                DeliveryLatitude = order.Latitude,
                DeliveryLongitude = order.Longitude,
                DeliveryInstructions = order.DeliveryInstructions,
                DeliveryNote = order.DeliveryNote,
                PlacedAt = order.PlacedAt,
                Items = order.Items.Select(i => new BuyerOrderItemDto
                {
                    OnlineCatalogItemId = i.OnlineCatalogItemId,
                    OnlineCatalogItemVariantId = i.OnlineCatalogItemVariantId,
                    ItemName = i.ItemName,
                    VariantLabel = i.VariantLabel,
                    UnitLabel = i.UnitLabel,
                    UnitPrice = i.UnitPrice,
                    Quantity = i.Quantity,
                    LineTotal = i.LineTotal,
                    TaxPercent = i.TaxPercent,
                    TaxInclusive = i.TaxInclusive
                }).ToList()
            });
        }

        /// <summary>
        /// Update order status (Accept, Reject, mark as Processing, Out for Delivery, Delivered)
        /// PUT /api/AdminOnlineOrders/{id}/status
        /// </summary>
        [HttpPut("{id}/status")]
        public async Task<IActionResult> UpdateStatus(int id, [FromBody] UpdateOrderStatusDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var order = await context.BuyerOrders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id && o.StoreId == storeId);

            if (order == null)
                return NotFound(new { Message = "Order not found." });

            // Prevent updating a cancelled or delivered order
            if (order.Status == BuyerOrderStatus.Cancelled)
                return BadRequest(new { Message = "Cannot update a cancelled order." });

            if (order.Status == BuyerOrderStatus.Delivered)
                return BadRequest(new { Message = "Cannot update an already delivered order." });

            // ── Restore stock and void the POS invoice if already converted ──
            if (dto.Status == BuyerOrderStatus.Cancelled && order.LinkedSalesId != null)
            {
                // 1. Restore stock for each item
                foreach (var item in order.Items)
                {
                    var catalogItem = await context.OnlineCatalogItems
                        .Include(c => c.Item)
                        .FirstOrDefaultAsync(c => c.Id == item.OnlineCatalogItemId);
                    if (item.OnlineCatalogItemVariantId.HasValue
                        && catalogItem?.Item?.HasVariants == true
                        && catalogItem.Item.VariantType == BillingManagementSystem.Domain.Enums.VariantType.Feature)
                    {
                        var variant = await context.OnlineCatalogItemVariants
                            .Include(v => v.ItemVariant)
                            .FirstOrDefaultAsync(v => v.Id == item.OnlineCatalogItemVariantId.Value);
                        if (variant?.ItemVariant != null)
                            variant.ItemVariant.Stock += item.Quantity;
                    }
                    else
                    {
                        if (catalogItem?.Item != null)
                        {
                            decimal multiplier = 1;
                            if (item.OnlineCatalogItemVariantId.HasValue)
                            {
                                var variant = await context.OnlineCatalogItemVariants
                                    .Include(v => v.ItemVariant)
                                    .FirstOrDefaultAsync(v => v.Id == item.OnlineCatalogItemVariantId.Value);
                                multiplier = variant?.ItemVariant?.Multiplier ?? 1;
                            }
                            catalogItem.Item.Stock += item.Quantity * multiplier;
                        }
                    }
                }

                // 2. Void the linked POS invoice
                var linkedSale = await context.SalesHeaders
                    .FirstOrDefaultAsync(s => s.Id == order.LinkedSalesId.Value);
                if (linkedSale != null)
                    linkedSale.Status = BillingManagementSystem.Domain.Enums.InvoiceStatus.Cancelled;
            }

            order.Status = dto.Status;
            order.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await context.SaveChangesAsync();

            return Ok(new
            {
                Message = dto.Status == BuyerOrderStatus.Cancelled && order.PaymentMethod == Services.StorefrontPaymentService.OnlineMethod
                    ? "Order cancelled. The customer paid online: please refund them from your Razorpay dashboard."
                    : $"Order status updated to {dto.Status}.",
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                Status = order.Status.ToString()
            });
        }

        // ────────────────────────────────────────────
        //  POST /api/AdminOnlineOrders/{id}/convert-to-pos
        // ────────────────────────────────────────────
        [HttpPost("{id}/convert-to-pos")]
        public async Task<IActionResult> ConvertToPosSale(int id)
        {
            var storeId = GetStoreId();
            if (storeId == null)
                return Unauthorized(new { Message = "Store not found in token." });

            var order = await context.BuyerOrders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id && o.StoreId == storeId);

            if (order == null)
                return NotFound(new { Message = "Order not found." });

            if (order.Status != BuyerOrderStatus.Confirmed)
                return BadRequest(new { Message = "Only Confirmed orders can be converted to a POS sale." });

            if (order.LinkedSalesId != null)
                return BadRequest(new { Message = $"Order already converted to POS sale (Bill ID: {order.LinkedSalesId})." });

            var now = DateTimeHelper.Now(tenantService.GetCountryCode());

            // ── Resolve buyer details from AspNetUsers ──────────────────
            var buyerUser = await context.Users
                .FirstOrDefaultAsync(u => u.Id == order.BuyerUserId);

            var buyerPhone = buyerUser?.PhoneNumber ?? order.ReceiverPhone;
            var buyerName  = buyerUser?.FullName ?? order.ReceiverName;

            // ── Find or create Customer in this store ───────────────────
            var customer = await context.Customers
                .FirstOrDefaultAsync(c => c.StoreId == storeId
                                       && c.MobileNumber == buyerPhone);

            if (customer == null)
            {
                customer = new Customer
                {
                    Name = buyerName,
                    MobileNumber = buyerPhone,
                    StoreId = storeId,
                    BranchId = order.BranchId,
                    BuyerUserId = order.BuyerUserId
                };
                context.Customers.Add(customer);
                await context.SaveChangesAsync(); // get customer.Id
            }

            // ── Generate BillNo (same logic as CakeOrderController) ─────
            var invoiceSettings = await context.InvoiceSettings
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == order.BranchId)
                ?? await context.InvoiceSettings
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == null);

            var prefix = invoiceSettings?.Prefix ?? "INV";
            var configuredLastNumber = invoiceSettings?.LastNumber ?? 0;

            var existingBillNos = await context.SalesHeaders
                .Where(s => s.BillNo != null && s.BillNo.StartsWith(prefix) && s.StoreId == storeId)
                .Select(s => s.BillNo!)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var bn in existingBillNos)
            {
                var remaining = bn.Substring(prefix.Length);
                if (int.TryParse(remaining, out int n) && n > maxNumber)
                    maxNumber = n;
            }
            var billNo = $"{prefix}{Math.Max(configuredLastNumber, maxNumber) + 1}";

            // Online orders were paid into the shop's bank through Razorpay; the rest are cash on delivery.
            var paidOnline = order.PaymentMethod == Services.StorefrontPaymentService.OnlineMethod;
            var salePaymentMethod = paidOnline ? "Bank" : "Cash";

            // ── Create SalesHeader (fully paid) ─────────────────────────
            var sale = new SalesHeader
            {
                StoreId = storeId,
                BranchId = order.BranchId,
                CustomerId = customer.Id,
                PaymentMethod = salePaymentMethod,
                Subtotal = order.SubTotal,
                Tax = 0,
                Total = order.TotalAmount,
                PaidAmount = order.TotalAmount,
                BalanceAmount = 0,
                PaymentStatus = PaymentStatus.Paid,
                BillNo = billNo,
                BillDates = now,
                SaleType = "sale",
                CreatedAt = now,
                UpdatedAt = now
            };
            context.SalesHeaders.Add(sale);
            await context.SaveChangesAsync(); // get sale.Id

            // ── Create SalesItems ───────────────────────────────────────
            foreach (var item in order.Items)
            {
                // Look up the master ItemId from the catalog entry
                var catalogItem = await context.OnlineCatalogItems
                    .FirstOrDefaultAsync(c => c.Id == item.OnlineCatalogItemId);

                int? variantId = null;
                if (item.OnlineCatalogItemVariantId.HasValue)
                {
                    variantId = await context.OnlineCatalogItemVariants
                        .Where(v => v.Id == item.OnlineCatalogItemVariantId.Value)
                        .Select(v => v.ItemVariantId)
                        .FirstOrDefaultAsync();
                }

                context.SalesItems.Add(new SalesItem
                {
                    SalesHeaderId = sale.Id,
                    ItemId = catalogItem?.ItemId,
                    CustomItemName = catalogItem == null ? item.ItemName : null,
                    Quantity = item.Quantity,
                    Rate = item.UnitPrice,
                    Amount = item.LineTotal,
                    Tax = 0,
                    TaxPercent = 0,
                    DiscountPercent = 0,
                    CostRate = 0,
                    VariantId = variantId,
                    VariantName = item.VariantLabel,
                    Multiplier = 1
                });
            }

            // ── Deduct stock at conversion time ─────────────────────────
            foreach (var item in order.Items)
            {
                var catalogItem = await context.OnlineCatalogItems
                    .Include(c => c.Item)
                    .FirstOrDefaultAsync(c => c.Id == item.OnlineCatalogItemId);
                if (item.OnlineCatalogItemVariantId.HasValue
                    && catalogItem?.Item?.HasVariants == true
                    && catalogItem.Item.VariantType == BillingManagementSystem.Domain.Enums.VariantType.Feature)
                {
                    var variant = await context.OnlineCatalogItemVariants
                        .Include(v => v.ItemVariant)
                        .FirstOrDefaultAsync(v => v.Id == item.OnlineCatalogItemVariantId.Value);
                    if (variant?.ItemVariant != null)
                        variant.ItemVariant.Stock -= item.Quantity;
                }
                else
                {
                    if (catalogItem?.Item != null)
                    {
                        decimal multiplier = 1;
                        if (item.OnlineCatalogItemVariantId.HasValue)
                        {
                            var variant = await context.OnlineCatalogItemVariants
                                .Include(v => v.ItemVariant)
                                .FirstOrDefaultAsync(v => v.Id == item.OnlineCatalogItemVariantId.Value);
                            multiplier = variant?.ItemVariant?.Multiplier ?? 1;
                        }
                        catalogItem.Item.Stock -= item.Quantity * multiplier;
                    }
                }
            }

            // ── PaymentDetail record for the payment ────────────────────
            context.PaymentDetails.Add(new PaymentDetail
            {
                SalesHeaderId = sale.Id,
                PaymentMethod = salePaymentMethod,
                Amount = order.TotalAmount
            });

            // ── Link sale back to order & advance status ────────────────
            order.LinkedSalesId = sale.Id;
            order.Status = BuyerOrderStatus.Processing;
            order.UpdatedAt = now;

            await context.SaveChangesAsync();

            // ── Cash ledger entry via Receipt Voucher (non-critical) ─────
            try
            {
                var salesLedger = await context.Ledgers
                    .Where(l => l.StoreId == storeId && l.BranchId == order.BranchId && l.Title == "Sales")
                    .FirstOrDefaultAsync()
                    ?? await context.Ledgers
                    .Where(l => l.StoreId == storeId && l.Title == "Sales")
                    .FirstOrDefaultAsync()
                    ?? await context.Ledgers
                    .Where(l => l.StoreId == storeId && l.Title.Contains("Sales"))
                    .FirstOrDefaultAsync();

                if (salesLedger == null)
                {
                    var accountGroup = await context.AccountGroups
                        .Where(ag => (ag.StoreId == storeId || ag.StoreId == null) && ag.GroupName == "Direct Income")
                        .FirstOrDefaultAsync();

                    if (accountGroup == null)
                    {
                        accountGroup = new AccountGroup
                        {
                            StoreId = storeId,
                            GroupCode = "DIRECT-INCOME",
                            GroupName = "Direct Income",
                            Category = AccountGroupCategory.Income
                        };
                        context.AccountGroups.Add(accountGroup);
                        await context.SaveChangesAsync();
                    }

                    var maxId = await context.Ledgers.MaxAsync(l => (int?)l.Id) ?? 0;
                    salesLedger = new Ledger
                    {
                        StoreId = storeId,
                        BranchId = order.BranchId,
                        LedgerCode = $"L{(maxId + 1):D4}",
                        Title = "Sales Income",
                        AccountGroupId = accountGroup.Id
                    };
                    context.Ledgers.Add(salesLedger);
                    await context.SaveChangesAsync();
                }

                await receiptVoucherService.CreateAsync(new CreateReceiptVoucherDto
                {
                    BranchId = order.BranchId,
                    VoucherDate = now,
                    PaymentMethod = salePaymentMethod,
                    TransactionType = "Debit",
                    Remarks = $"{(paidOnline ? "Online payment" : "COD collection")} — Order {order.OrderNumber} (Bill: {billNo})",
                    Entries = new List<CreateReceiptVoucherEntryDto>
                    {
                        new CreateReceiptVoucherEntryDto
                        {
                            LedgerId = salesLedger.Id,
                            Narration = $"Online order {order.OrderNumber} converted to POS sale",
                            Amount = order.TotalAmount
                        }
                    }
                });
            }
            catch (Exception ex)
            {
                // Ledger entry failure must not roll back the sale
                _ = ex;
            }

            return Ok(new
            {
                Message = "Order successfully converted to POS sale.",
                OrderId = order.Id,
                OrderNumber = order.OrderNumber,
                SalesId = sale.Id,
                BillNo = billNo,
                Status = order.Status.ToString()
            });
        }
    }
}
