using BillingManagementSystem.Application.Dtos.ReceiptVoucher;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Globalization;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/cake-orders")]
    public class CakeOrderController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly ILogger<CakeOrderController> _logger;
        private readonly IReceiptVoucherService _receiptVoucherService;
        private readonly ITenantService _tenantService;

        public CakeOrderController(ApplicationDbContext db, ILogger<CakeOrderController> logger, IReceiptVoucherService receiptVoucherService, ITenantService tenantService)
        {
            _db = db;
            _logger = logger;
            _receiptVoucherService = receiptVoucherService;
            _tenantService = tenantService;
        }

        private int? GetStoreId() =>
            int.TryParse(User.FindFirst("StoreId")?.Value, out var id) ? id : null;
        private int? GetBranchId() =>
            int.TryParse(User.FindFirst("BranchId")?.Value, out var id) ? id : null;
        private string? GetUserId() => User.FindFirst("UserId")?.Value
            ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value;

        // ===== Generate next order number =====
        private async Task<string> GenerateOrderNo(int? storeId)
        {
            var lastOrder = await _db.CakeOrders
                .Where(o => o.StoreId == storeId)
                .OrderByDescending(o => o.Id)
                .FirstOrDefaultAsync();

            int nextNum = 1;
            if (lastOrder != null && lastOrder.OrderNo.StartsWith("CK"))
            {
                if (int.TryParse(lastOrder.OrderNo.Substring(2), out int last))
                    nextNum = last + 1;
            }
            return $"CK{nextNum:D5}";
        }

        // ===== CREATE cake order with advance =====
        [HttpPost]
        public async Task<IActionResult> Create([FromBody] CreateCakeOrderDto dto)
        {
            var storeId = GetStoreId();
            // Prefer BranchId from the request body (sent by frontend when admin has no branch claim)
            var branchId = dto.BranchId ?? GetBranchId();
            // Fallback: if user has no branch claim (store admin), use the first branch of the store
            if (branchId == null && storeId != null)
                branchId = await _db.Branches
                    .Where(b => b.StoreId == storeId)
                    .OrderBy(b => b.Id)
                    .Select(b => (int?)b.Id)
                    .FirstOrDefaultAsync();
            var userId = GetUserId();

            var totalAmount = dto.Items.Sum(i => i.Amount);
            var advanceAmount = Math.Round(totalAmount * 0.30m, 2);
            var balanceAmount = totalAmount - advanceAmount;

            // Allow custom advance if provided
            if (dto.AdvanceAmount.HasValue && dto.AdvanceAmount.Value > 0)
            {
                advanceAmount = dto.AdvanceAmount.Value;
                balanceAmount = totalAmount - advanceAmount;
            }

            var order = new CakeOrder
            {
                OrderNo = await GenerateOrderNo(storeId),
                StoreId = storeId,
                BranchId = branchId,
                CustomerId = dto.CustomerId,
                CustomerName = dto.CustomerName,
                CustomerPhone = dto.CustomerPhone ?? "",
                OrderDate = DateTime.UtcNow,
                DeliveryDate = dto.DeliveryDate,
                DeliveryTime = dto.DeliveryTime,
                EventType = dto.EventType,
                TotalAmount = totalAmount,
                AdvanceAmount = advanceAmount,
                BalanceAmount = balanceAmount,
                AdvancePaymentMethod = dto.AdvancePaymentMethod ?? "Cash",
                Remarks = dto.Remarks,
                Status = CakeOrderStatus.Pending,
                CreatedByUserId = userId,
                Items = dto.Items.Select(i => new CakeOrderItem
                {
                    ItemId = i.ItemId,
                    CakeName = i.CakeName,
                    CakeFlavour = i.CakeFlavour,
                    Weight = i.Weight,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    CustomizationCharge = i.CustomizationCharge,
                    Amount = i.Amount,
                    Remarks = i.Remarks,
                    CakeDesign = i.CakeDesign,
                    CustomizationDetails = i.CustomizationDetails,
                    ImageUrl = i.ImageUrl
                }).ToList()
            };

            _db.CakeOrders.Add(order);
            await _db.SaveChangesAsync();

            // Create a SalesHeader immediately so the advance appears in Sales → Invoices.
            // Total = advanceAmount (only what was collected); updated to grandTotal at completion.
            var billNo = await GenerateBillNo(storeId, branchId);
            var sale = new SalesHeader
            {
                StoreId = storeId,
                BranchId = branchId,
                CustomerId = dto.CustomerId,
                PaymentMethod = dto.AdvancePaymentMethod ?? "Cash",
                Subtotal = advanceAmount,
                Tax = 0,
                Total = advanceAmount,
                PaidAmount = advanceAmount,
                BalanceAmount = 0,
                PaymentStatus = PaymentStatus.Paid,
                BillNo = billNo,
                BillDates = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CreatedByUserId = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _db.SalesHeaders.Add(sale);
            await _db.SaveChangesAsync();

            // Record advance payment detail
            if (advanceAmount > 0)
            {
                _db.PaymentDetails.Add(new PaymentDetail
                {
                    SalesHeaderId = sale.Id,
                    PaymentMethod = order.AdvancePaymentMethod ?? "Cash",
                    Amount = advanceAmount
                });
            }

            // Insert SalesItem rows for the ordered items
            foreach (var item in order.Items)
            {
                _db.SalesItems.Add(new SalesItem
                {
                    SalesHeaderId = sale.Id,
                    ItemId = item.ItemId,
                    CustomItemName = item.ItemId == null ? item.CakeName : null,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    Amount = item.Amount,
                    Tax = 0,
                    TaxPercent = 0,
                    DiscountPercent = 0,
                    CostRate = 0,
                    Multiplier = 1
                });
            }

            // Link the SalesHeader back to the CakeOrder
            order.SalesHeaderId = sale.Id;
            await _db.SaveChangesAsync();

            _logger.LogInformation("Cake order {OrderNo} created. Bill: {BillNo}. Advance: {Advance}", order.OrderNo, billNo, advanceAmount);

            // Create ledger entry for advance payment
            if (advanceAmount > 0 && branchId.HasValue)
            {
                try
                {
                    await CreateCakeOrderReceiptVoucherAsync(
                        branchId.Value,
                        advanceAmount,
                        order.AdvancePaymentMethod ?? "Cash",
                        $"Cake order {order.OrderNo} — advance payment received");
                }
                catch (Exception ex)
                {
                    _logger.LogWarning(ex, "Ledger entry failed for cake order advance {OrderNo}", order.OrderNo);
                }
            }

            return Ok(new
            {
                success = true,
                orderId = order.Id,
                orderNo = order.OrderNo,
                billNo,
                saleId = sale.Id,
                totalAmount,
                advanceAmount,
                balanceAmount,
                message = $"Cake order {order.OrderNo} placed. Advance: ₹{advanceAmount:F2}"
            });
        }

        // ===== GET all orders (with filters) =====
        [HttpGet]
        public async Task<IActionResult> GetAll(
            [FromQuery] string? status = null,
            [FromQuery] DateTime? fromDate = null,
            [FromQuery] DateTime? toDate = null,
            [FromQuery] int? branchId = null,
            [FromQuery] string? search = null,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var storeId = GetStoreId();
            var query = _db.CakeOrders
                .Include(o => o.Items).ThenInclude(i => i.Item)
                .Where(o => o.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(o => o.BranchId == branchId);

            if (!string.IsNullOrEmpty(status) && Enum.TryParse<CakeOrderStatus>(status, true, out var s))
                query = query.Where(o => o.Status == s);

            if (fromDate.HasValue)
                query = query.Where(o => o.OrderDate >= fromDate.Value);
            if (toDate.HasValue)
                query = query.Where(o => o.OrderDate <= toDate.Value.AddDays(1));

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(o =>
                    o.OrderNo.Contains(term) ||
                    o.CustomerName.Contains(term) ||
                    o.CustomerPhone.Contains(term));
            }

            var totalCount = await query.CountAsync();

            var orders = await query
                .OrderByDescending(o => o.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var data = orders.Select(o => new
            {
                o.Id,
                o.OrderNo,
                o.CustomerName,
                o.CustomerPhone,
                o.OrderDate,
                o.DeliveryDate,
                o.DeliveryTime,
                o.EventType,
                o.TotalAmount,
                o.AdvanceAmount,
                o.BalanceAmount,
                o.AdvancePaymentMethod,
                o.Remarks,
                status = o.Status.ToString(),
                o.SalesHeaderId,
                itemCount = o.Items.Count,
                items = o.Items.Select(i => new
                {
                    i.Id,
                    i.ItemId,
                    i.CakeName,
                    i.CakeFlavour,
                    i.Weight,
                    i.Quantity,
                    i.Rate,
                    i.CustomizationCharge,
                    i.Amount,
                    i.Remarks,
                    i.CakeDesign,
                    i.CustomizationDetails,
                    i.ImageUrl,
                    hsnCode = i.Item != null ? i.Item.HSNCode : null,
                    taxPercent = i.Item != null ? i.Item.Tax : 0
                })
            }).ToList();

            return Ok(new
            {
                data,
                page,
                pageSize,
                totalCount,
                totalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            });
        }

        // ===== GET single order =====
        [HttpGet("{id}")]
        public async Task<IActionResult> GetById(int id)
        {
            var order = await _db.CakeOrders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id);

            if (order == null) return NotFound("Order not found");

            return Ok(new
            {
                order.Id,
                order.OrderNo,
                order.CustomerName,
                order.CustomerPhone,
                order.CustomerId,
                order.OrderDate,
                order.DeliveryDate,
                order.DeliveryTime,
                order.EventType,
                order.TotalAmount,
                order.AdvanceAmount,
                order.BalanceAmount,
                order.AdvancePaymentMethod,
                order.Remarks,
                status = order.Status.ToString(),
                order.SalesHeaderId,
                items = order.Items.Select(i => new
                {
                    i.Id,
                    i.CakeName,
                    i.CakeFlavour,
                    i.Weight,
                    i.Quantity,
                    i.Rate,
                    i.Amount,
                    i.Remarks,
                    i.CakeDesign
                })
            });
        }

        // ===== GET pending orders for delivery (today or specific date) =====
        [HttpGet("pending")]
        public async Task<IActionResult> GetPending([FromQuery] DateTime? deliveryDate = null)
        {
            var storeId = GetStoreId();
            var targetDate = deliveryDate?.Date ?? DateTime.UtcNow.Date;

            var orders = await _db.CakeOrders
                .Include(o => o.Items)
                .Where(o => o.StoreId == storeId
                    && o.Status == CakeOrderStatus.Pending
                    && o.DeliveryDate.Date == targetDate)
                .OrderBy(o => o.DeliveryTime)
                .ToListAsync();

            return Ok(orders.Select(o => new
            {
                o.Id,
                o.OrderNo,
                o.CustomerName,
                o.CustomerPhone,
                o.DeliveryDate,
                o.DeliveryTime,
                o.EventType,
                o.TotalAmount,
                o.AdvanceAmount,
                o.BalanceAmount,
                o.Remarks,
                items = o.Items.Select(i => new
                {
                    i.CakeName,
                    i.CakeFlavour,
                    i.Weight,
                    i.Quantity,
                    i.Rate,
                    i.Amount,
                    i.Remarks,
                    i.CakeDesign
                })
            }));
        }

        // ===== Calendar: past events in a month so you can call customers to rebook for the target year =====
        [HttpGet("calendar")]
        public async Task<IActionResult> Calendar([FromQuery] int month, [FromQuery] int? year = null, [FromQuery] int? branchId = null)
        {
            var storeId = GetStoreId();

            if (month is < 1 or > 12)
                return BadRequest("month must be between 1 and 12");

            var query = _db.CakeOrders
                .Where(o => o.StoreId == storeId && o.DeliveryDate.Month == month);

            // year = the year you're planning for; include this month's events up to and including that year
            if (year.HasValue)
                query = query.Where(o => o.DeliveryDate.Year <= year.Value);

            if (branchId.HasValue)
                query = query.Where(o => o.BranchId == branchId);

            var orders = await query
                .OrderBy(o => o.DeliveryDate.Day)
                .ThenByDescending(o => o.DeliveryDate.Year)
                .ToListAsync();

            return Ok(new
            {
                year,
                month,
                monthName = CultureInfo.InvariantCulture.DateTimeFormat.GetMonthName(month),
                count = orders.Count,
                orders = orders.Select(o => new
                {
                    orderId = o.Id,
                    o.OrderNo,
                    o.CustomerName,
                    o.CustomerPhone,
                    o.EventType,
                    o.DeliveryDate
                })
            });
        }

        // ===== COMPLETE order (balance payment + create sale) =====
        [HttpPost("{id}/complete")]
        public async Task<IActionResult> Complete(int id, [FromBody] CompleteCakeOrderDto dto)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                var order = await _db.CakeOrders
                    .Include(o => o.Items)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (order == null)
                    return NotFound("Order not found");

                if (order.Status == CakeOrderStatus.Completed)
                    return BadRequest("Order is already completed");

                if (order.Status == CakeOrderStatus.Cancelled)
                    return BadRequest("Cannot complete a cancelled order");

                // Create sale entry for the full amount
                var grandTotal = order.TotalAmount;
                var finalBalance = dto.BalanceAmount ?? (grandTotal - order.AdvanceAmount);

                // Fetch the existing SalesHeader created at order placement (if any)
                SalesHeader sale;
                string billNo;
                if (order.SalesHeaderId.HasValue)
                {
                    sale = await _db.SalesHeaders.FirstAsync(s => s.Id == order.SalesHeaderId.Value);
                    billNo = sale.BillNo!;
                    // Update to reflect final totals
                    sale.Subtotal = grandTotal;
                    sale.Total = grandTotal;
                    sale.PaidAmount = grandTotal;
                    sale.BalanceAmount = 0;
                    sale.PaymentStatus = PaymentStatus.Paid;
                    sale.PaymentMethod = order.AdvanceAmount > 0 ? "Split Payment" : (dto.BalancePaymentMethod ?? "Cash");
                    sale.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }
                else
                {
                    // No prior SalesHeader — create one now (fallback for old orders)
                    billNo = await GenerateBillNo(order.StoreId, order.BranchId);
                    sale = new SalesHeader
                    {
                        StoreId = order.StoreId,
                        BranchId = order.BranchId,
                        CustomerId = order.CustomerId,
                        PaymentMethod = order.AdvanceAmount > 0 ? "Split Payment" : (dto.BalancePaymentMethod ?? "Cash"),
                        Subtotal = grandTotal,
                        Tax = 0,
                        Total = grandTotal,
                        PaidAmount = grandTotal,
                        BalanceAmount = 0,
                        PaymentStatus = PaymentStatus.Paid,
                        BillNo = billNo,
                        BillDates = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        CreatedByUserId = GetUserId(),
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _db.SalesHeaders.Add(sale);
                    // Advance payment detail for old orders
                    if (order.AdvanceAmount > 0)
                    {
                        _db.PaymentDetails.Add(new PaymentDetail
                        {
                            SalesHeaderId = sale.Id,
                            PaymentMethod = order.AdvancePaymentMethod ?? "Cash",
                            Amount = order.AdvanceAmount
                        });
                    }
                }

                await _db.SaveChangesAsync();

                // Update CakeOrder totals to reflect extra items
                order.Status = CakeOrderStatus.Completed;
                order.SalesHeaderId = sale.Id;
                order.TotalAmount = grandTotal;
                order.BalanceAmount = finalBalance;
                order.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                // Add balance payment detail
                if (finalBalance > 0)
                {
                    _db.PaymentDetails.Add(new PaymentDetail
                    {
                        SalesHeaderId = sale.Id,
                        PaymentMethod = dto.BalancePaymentMethod ?? "Cash",
                        Amount = finalBalance
                    });
                }

                // Insert SalesItem rows for the order items when none exist yet
                // (original items were inserted at Create time when SalesHeaderId was set)
                // For old orders (fallback path), insert all items
                var existingSalesItemCount = await _db.SalesItems.CountAsync(si => si.SalesHeaderId == sale.Id);
                var itemsToInsert = existingSalesItemCount == 0 ? order.Items.ToList() : new List<CakeOrderItem>();

                foreach (var item in itemsToInsert)
                {
                    _db.SalesItems.Add(new SalesItem
                    {
                        SalesHeaderId = sale.Id,
                        ItemId = item.ItemId,
                        CustomItemName = item.ItemId == null ? item.CakeName : null,
                        Quantity = item.Quantity,
                        Rate = item.Rate,
                        Amount = item.Amount,
                        Tax = 0,
                        TaxPercent = 0,
                        DiscountPercent = 0,
                        CostRate = 0,
                        Multiplier = 1
                    });
                }

                await _db.SaveChangesAsync();
                await transaction.CommitAsync();

                _logger.LogInformation("Cake order {OrderNo} completed. Sale {BillNo} created. Grand total: {Total}", order.OrderNo, billNo, grandTotal);

                // Create ledger entry for balance payment (outside transaction — non-critical)
                if (finalBalance > 0 && order.BranchId.HasValue)
                {
                    try
                    {
                        await CreateCakeOrderReceiptVoucherAsync(
                            order.BranchId.Value,
                            finalBalance,
                            dto.BalancePaymentMethod ?? "Cash",
                            $"Cake order {order.OrderNo} — balance payment received (Bill: {billNo})");
                    }
                    catch (Exception ex)
                    {
                        _logger.LogWarning(ex, "Ledger entry failed for cake order balance {OrderNo}", order.OrderNo);
                    }
                }

                return Ok(new
                {
                    success = true,
                    orderNo = order.OrderNo,
                    billNo,
                    saleId = sale.Id,
                    totalAmount = grandTotal,
                    advancePaid = order.AdvanceAmount,
                    balancePaid = finalBalance,
                    message = $"Order {order.OrderNo} completed. Balance ₹{finalBalance:F2} collected."
                });
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                _logger.LogError(ex, "Failed to complete cake order {Id}", id);
                return StatusCode(500, "Failed to complete order");
            }
        }

        // ===== CANCEL order =====
        [HttpPost("{id}/cancel")]
        public async Task<IActionResult> Cancel(int id)
        {
            var order = await _db.CakeOrders.FindAsync(id);
            if (order == null) return NotFound("Order not found");
            if (order.Status == CakeOrderStatus.Completed)
                return BadRequest("Cannot cancel a completed order");

            order.Status = CakeOrderStatus.Cancelled;
            order.UpdatedAt = DateTime.UtcNow;
            await _db.SaveChangesAsync();

            return Ok(new { success = true, message = $"Order {order.OrderNo} cancelled." });
        }

        // ===== DELETE order =====
        [HttpDelete("{id}")]
        public async Task<IActionResult> Delete(int id)
        {
            var storeId = GetStoreId();
            var order = await _db.CakeOrders
                .FirstOrDefaultAsync(o => o.Id == id && o.StoreId == storeId);
            if (order == null) return NotFound("Order not found");

            if (order.Status == CakeOrderStatus.Completed)
                return BadRequest("Cannot delete a completed order");

            // Items are removed via cascade
            _db.CakeOrders.Remove(order);
            await _db.SaveChangesAsync();

            return Ok(new { success = true, message = $"Order {order.OrderNo} deleted." });
        }

        private async Task<string> GenerateBillNo(int? storeId, int? branchId)
        {
            // Use same logic as KotSaleService.GenerateKotBillNoAsync:
            // read InvoiceSettings prefix, then scan MAX across all matching BillNos.
            // The old approach (OrderByDescending(Id).First()) caused duplicate-key errors
            // when two cake orders were completed without a KOT sale in between —
            // both reads returned the same last KOT row and produced the same BillNo.
            var invoiceSettings = storeId != null
                ? await _db.InvoiceSettings.FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId)
                  ?? await _db.InvoiceSettings.FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == null)
                : null;

            var prefix = invoiceSettings?.Prefix ?? "INV";
            var configuredLastNumber = invoiceSettings?.LastNumber ?? 0;

            var billNos = await _db.SalesHeaders
                .Where(s => s.BillNo != null && s.BillNo.StartsWith(prefix) && s.StoreId == storeId)
                .Select(s => s.BillNo!)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var bn in billNos)
            {
                var remaining = bn.Substring(prefix.Length);
                if (int.TryParse(remaining, out int n) && n > maxNumber)
                    maxNumber = n;
            }

            return $"{prefix}{Math.Max(configuredLastNumber, maxNumber) + 1}";
        }

        // ===== Helper: create a receipt voucher ledger entry for cake order payments =====
        private async Task CreateCakeOrderReceiptVoucherAsync(
            int branchId, decimal amount, string paymentMethod, string narration)
        {
            var storeId = GetStoreId();

            // Priority 1: existing "Sales" ledger for this branch
            // Priority 2: any "Sales" ledger for this store (branch-agnostic)
            // Priority 3: any ledger whose title contains "Sales" for this store
            // Priority 4: create a new "Sales Income" ledger
            var salesLedger = await _db.Ledgers
                .Where(l => l.StoreId == storeId && l.BranchId == branchId && l.Title == "Sales")
                .FirstOrDefaultAsync()
                ?? await _db.Ledgers
                    .Where(l => l.StoreId == storeId && l.Title == "Sales")
                    .FirstOrDefaultAsync()
                ?? await _db.Ledgers
                    .Where(l => l.StoreId == storeId && l.Title.Contains("Sales"))
                    .FirstOrDefaultAsync();

            if (salesLedger == null)
            {
                // No Sales ledger exists yet — create one under Direct Income
                var accountGroup = await _db.AccountGroups
                    .Where(ag => (ag.StoreId == storeId || ag.StoreId == null)
                        && ag.GroupName == "Direct Income")
                    .FirstOrDefaultAsync();

                if (accountGroup == null)
                {
                    accountGroup = new AccountGroup
                    {
                        StoreId = storeId,
                        GroupCode = "DIRECT-INCOME",
                        GroupName = "Direct Income",
                        Category = Domain.Enums.AccountGroupCategory.Income
                    };
                    _db.AccountGroups.Add(accountGroup);
                    await _db.SaveChangesAsync();
                }

                var maxId = await _db.Ledgers.MaxAsync(l => (int?)l.Id) ?? 0;
                salesLedger = new Ledger
                {
                    StoreId = storeId,
                    BranchId = branchId,
                    LedgerCode = $"L{(maxId + 1):D4}",
                    Title = "Sales Income",
                    AccountGroupId = accountGroup.Id
                };
                _db.Ledgers.Add(salesLedger);
                await _db.SaveChangesAsync();
            }

            await _receiptVoucherService.CreateAsync(new CreateReceiptVoucherDto
            {
                BranchId = branchId,
                VoucherDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                PaymentMethod = paymentMethod,
                TransactionType = "Debit",
                Remarks = narration,
                Entries = new List<CreateReceiptVoucherEntryDto>
                {
                    new CreateReceiptVoucherEntryDto
                    {
                        LedgerId = salesLedger.Id,
                        Narration = narration,
                        Amount = amount
                    }
                }
            });
        }
    }

    // ===== DTOs =====
    public class CreateCakeOrderDto
    {
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public string? CustomerPhone { get; set; }
        public DateTime DeliveryDate { get; set; }
        public string? DeliveryTime { get; set; }
        public string? EventType { get; set; }
        public decimal? AdvanceAmount { get; set; }
        public string? AdvancePaymentMethod { get; set; }
        public string? Remarks { get; set; }
        public List<CakeOrderItemDto> Items { get; set; } = new();
    }

    public class CakeOrderItemDto
    {
        public int? ItemId { get; set; } // Reference to Items master
        public string CakeName { get; set; } = string.Empty;
        public string? CakeFlavour { get; set; }
        public string Weight { get; set; } = "1 kg";
        public int Quantity { get; set; } = 1;
        public decimal Rate { get; set; }
        public decimal CustomizationCharge { get; set; } = 0;
        public decimal Amount { get; set; }
        public string? Remarks { get; set; }
        public string? CakeDesign { get; set; }
        public string? CustomizationDetails { get; set; }
        public string? ImageUrl { get; set; }
    }

    public class CompleteCakeOrderDto
    {
        public decimal? BalanceAmount { get; set; }
        public string? BalancePaymentMethod { get; set; }
    }
}
