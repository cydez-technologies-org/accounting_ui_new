using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class LaundryOrderService : ILaundryOrderService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public LaundryOrderService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<LaundryOrderResultDto> CreateLaundryOrderAsync(LaundryOrderDto dto)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return new LaundryOrderResultDto { Success = false, Message = "Store not found." };

                var branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
                var referenceNo = await GenerateReferenceNoAsync(storeId.Value, branchId);

                var header = new LaundryOrderHeader
                {
                    StoreId = storeId.Value,
                    BranchId = branchId,
                    CustomerId = dto.CustomerId,
                    CustomerName = dto.CustomerName,
                    CustomerPhone = dto.CustomerPhone,
                    ReferenceNo = referenceNo,
                    OrderDate = dto.OrderDate,
                    ExpectedDeliveryDate = dto.ExpectedDeliveryDate,
                    ServiceType = dto.ServiceType,
                    Status = string.IsNullOrWhiteSpace(dto.Status) ? "collected" : dto.Status!.ToLower(),
                    AdvancePaymentAmount = dto.AdvancepaymentAmount,
                    AdvancePaymentMethod = dto.AdvancepaymentMethod,
                    DiscountAmount = dto.DiscountAmount ?? 0,
                    BalanceDue = dto.BalanceDue ?? 0,
                    ExcessAmount = dto.ExcessAmount ?? 0,
                    ExcessAmountVoucher = null,
                    VoucherAmount = 0,
                    PaymentMethod = dto.PaymentMethod,
                    Subtotal = dto.Subtotal,
                    Tax = dto.Tax,
                    Total = dto.Total,
                    TaxType = dto.TaxType,
                    SaleType = "laundry",
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };

                _db.LaundryOrderHeaders.Add(header);
                await _db.SaveChangesAsync();

                // Create payment voucher if excessAmount > 0
                var excessAmt = dto.ExcessAmount ?? 0;
                if (excessAmt > 0)
                {
                    header.VoucherAmount = excessAmt;
                    await CreateExcessAmountVoucherAsync(header, excessAmt);
                    header.ExcessAmountVoucher = "paymentvoucher";
                    await _db.SaveChangesAsync();
                }

                if (dto.Items != null && dto.Items.Count > 0)
                {
                    foreach (var item in dto.Items)
                    {
                        _db.LaundryOrderItems.Add(new LaundryOrderItem
                        {
                            LaundryOrderHeaderId = header.Id,
                            ItemId = item.ItemId,
                            ItemNameSnapshot = item.ItemName,
                            Quantity = item.Quantity,
                            Rate = item.Rate,
                            Amount = item.Amount,
                            Notes = item.Note
                        });

                        if (item.ItemId.HasValue)
                        {
                            var dbItem = await _db.Items.FirstOrDefaultAsync(i => i.Id == item.ItemId.Value);
                            if (dbItem != null)
                            {
                                dbItem.Stock += item.Quantity;
                            }
                        }
                    }

                    await _db.SaveChangesAsync();
                }

                if (dto.AdvancepaymentDetails != null && dto.AdvancepaymentDetails.Count > 0)
                {
                    foreach (var pd in dto.AdvancepaymentDetails)
                    {
                        _db.LaundryOrderPaymentDetails.Add(new LaundryOrderPaymentDetail
                        {
                            LaundryOrderHeaderId = header.Id,
                            PaymentMethod = pd.PaymentMethod,
                            Amount = pd.Amount,
                            PaymentType = "advance"
                        });
                    }

                    await _db.SaveChangesAsync();
                }

                if (dto.PaymentDetails != null && dto.PaymentDetails.Count > 0)
                {
                    foreach (var pd in dto.PaymentDetails)
                    {
                        _db.LaundryOrderPaymentDetails.Add(new LaundryOrderPaymentDetail
                        {
                            LaundryOrderHeaderId = header.Id,
                            PaymentMethod = pd.PaymentMethod,
                            Amount = pd.Amount,
                            PaymentType = "final"
                        });
                    }

                    await _db.SaveChangesAsync();
                }

                // If created directly in a terminal status, the items leave the laundry
                // (reverse the stock increase above); a delivered order also gets an invoice number.
                if (IsTerminalStatus(header.Status))
                {
                    await AdjustStockForOrderAsync(header.Id, -1);
                    if (header.Status == "delivered" && string.IsNullOrEmpty(header.Invoice))
                        header.Invoice = await GenerateInvoiceNoAsync(storeId.Value, branchId);
                    await _db.SaveChangesAsync();
                }

                return new LaundryOrderResultDto
                {
                    Success = true,
                    Message = "Laundry order created successfully.",
                    LaundryOrderId = header.Id,
                    ReferenceNo = header.ReferenceNo
                };
            }
            catch (Exception ex)
            {
                return new LaundryOrderResultDto
                {
                    Success = false,
                    Message = ex.InnerException?.Message ?? ex.Message
                };
            }
        }

        public async Task<IEnumerable<LaundryOrderListDto>> GetLaundryOrdersAsync(int? branchId, DateTime? fromDate, DateTime? toDate)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Enumerable.Empty<LaundryOrderListDto>();

            var query = _db.LaundryOrderHeaders
                .AsNoTracking()
                .Where(r => r.StoreId == storeId.Value);

            var tenantBranchId = _tenantService.GetCurrentBranchId();
            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);
            else if (tenantBranchId.HasValue)
                query = query.Where(r => r.BranchId == tenantBranchId.Value);

            if (fromDate.HasValue)
                query = query.Where(r => r.OrderDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(r => r.OrderDate <= toDate.Value.Date.AddDays(1).AddTicks(-1));

            return await query
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new LaundryOrderListDto
                {
                    Id = r.Id,
                    ReferenceNo = r.ReferenceNo,
                    CustomerId = r.CustomerId,
                    CustomerName = r.CustomerName,
                    CustomerPhone = r.CustomerPhone,
                    BranchId = r.BranchId,
                    OrderDate = r.OrderDate,
                    ExpectedDeliveryDate = r.ExpectedDeliveryDate,
                    ServiceType = r.ServiceType,
                    Status = r.Status,
                    AdvancePaymentAmount = r.AdvancePaymentAmount,
                    DiscountAmount = r.DiscountAmount,
                    BalanceDue = r.BalanceDue,
                    ExcessAmount = r.ExcessAmount,
                    ExcessAmountVoucher = r.ExcessAmountVoucher,
                    VoucherAmount = r.VoucherAmount,
                    Subtotal = r.Subtotal,
                    Tax = r.Tax,
                    Total = r.Total,
                    Invoice = r.Invoice ?? "not generated"
                })
                .ToListAsync();
        }

        public async Task<LaundryOrderDetailDto?> GetLaundryOrderByIdAsync(int id, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return null;

            var query = _db.LaundryOrderHeaders
                .AsNoTracking()
                .Include(r => r.LaundryOrderItems)
                .Include(r => r.LaundryOrderPaymentDetails)
                .Where(r => r.StoreId == storeId.Value && r.Id == id);

            var tenantBranchId = _tenantService.GetCurrentBranchId();
            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);
            else if (tenantBranchId.HasValue)
                query = query.Where(r => r.BranchId == tenantBranchId.Value);

            var order = await query.FirstOrDefaultAsync();
            if (order == null)
                return null;

            return new LaundryOrderDetailDto
            {
                Id = order.Id,
                ReferenceNo = order.ReferenceNo,
                CustomerId = order.CustomerId,
                CustomerName = order.CustomerName,
                CustomerPhone = order.CustomerPhone,
                BranchId = order.BranchId,
                OrderDate = order.OrderDate,
                ExpectedDeliveryDate = order.ExpectedDeliveryDate,
                ServiceType = order.ServiceType,
                Status = order.Status,
                AdvancePaymentAmount = order.AdvancePaymentAmount,
                AdvancePaymentMethod = order.AdvancePaymentMethod,
                AdvancePaymentDetails = order.LaundryOrderPaymentDetails?
                    .Where(p => p.PaymentType == "advance")
                    .Select(p => new LaundryOrderPaymentDetailDto
                    {
                        PaymentMethod = p.PaymentMethod,
                        Amount = p.Amount
                    })
                    .ToList(),
                DiscountAmount = order.DiscountAmount,
                BalanceDue = order.BalanceDue,
                ExcessAmount = order.ExcessAmount,
                ExcessAmountVoucher = order.ExcessAmountVoucher,
                VoucherAmount = order.VoucherAmount,
                PaymentMethod = order.PaymentMethod,
                PaymentDetails = order.LaundryOrderPaymentDetails?
                    .Where(p => p.PaymentType == "final")
                    .Select(p => new LaundryOrderPaymentDetailDto
                    {
                        PaymentMethod = p.PaymentMethod,
                        Amount = p.Amount
                    })
                    .ToList(),
                Subtotal = order.Subtotal,
                Tax = order.Tax,
                Total = order.Total,
                TaxType = order.TaxType,
                SaleType = order.SaleType,
                Invoice = order.Invoice ?? "not generated",
                Items = order.LaundryOrderItems?
                    .Select(i => new LaundryOrderItemDto
                    {
                        ItemId = i.ItemId,
                        ItemName = i.ItemNameSnapshot,
                        Quantity = i.Quantity,
                        Rate = i.Rate,
                        Amount = i.Amount,
                        Note = i.Notes
                    })
                    .ToList()
            };
        }

        public async Task<LaundryOrderResultDto> UpdateLaundryOrderAsync(int id, LaundryOrderDto dto)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return new LaundryOrderResultDto { Success = false, Message = "Store not found." };

                var header = await _db.LaundryOrderHeaders
                    .FirstOrDefaultAsync(r => r.StoreId == storeId.Value && r.Id == id);

                if (header == null)
                    return new LaundryOrderResultDto { Success = false, Message = $"Laundry order with ID {id} not found." };

                var oldStatus = header.Status;

                header.CustomerId = dto.CustomerId;
                header.BranchId = dto.BranchId ?? header.BranchId;
                header.CustomerName = dto.CustomerName;
                header.CustomerPhone = dto.CustomerPhone;
                header.OrderDate = dto.OrderDate;
                header.ExpectedDeliveryDate = dto.ExpectedDeliveryDate;
                header.ServiceType = dto.ServiceType;
                header.Status = string.IsNullOrWhiteSpace(dto.Status) ? header.Status : dto.Status!.ToLower();
                header.AdvancePaymentAmount = dto.AdvancepaymentAmount;
                header.AdvancePaymentMethod = dto.AdvancepaymentMethod;
                header.DiscountAmount = dto.DiscountAmount ?? 0;
                header.BalanceDue = dto.BalanceDue ?? 0;
                header.ExcessAmount = dto.ExcessAmount ?? 0;
                header.VoucherAmount = dto.VoucherAmount ?? 0;
                header.PaymentMethod = dto.PaymentMethod;
                header.Subtotal = dto.Subtotal;
                header.Tax = dto.Tax;
                header.Total = dto.Total;
                header.TaxType = dto.TaxType;
                header.SaleType = "laundry";
                header.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                var existingItems = await _db.LaundryOrderItems
                    .Where(i => i.LaundryOrderHeaderId == id)
                    .ToListAsync();
                _db.LaundryOrderItems.RemoveRange(existingItems);

                if (dto.Items != null && dto.Items.Count > 0)
                {
                    foreach (var item in dto.Items)
                    {
                        _db.LaundryOrderItems.Add(new LaundryOrderItem
                        {
                            LaundryOrderHeaderId = header.Id,
                            ItemId = item.ItemId,
                            ItemNameSnapshot = item.ItemName,
                            Quantity = item.Quantity,
                            Rate = item.Rate,
                            Amount = item.Amount,
                            Notes = item.Note
                        });
                    }
                }

                var existingAdvance = await _db.LaundryOrderPaymentDetails
                    .Where(p => p.LaundryOrderHeaderId == id && p.PaymentType == "advance")
                    .ToListAsync();
                _db.LaundryOrderPaymentDetails.RemoveRange(existingAdvance);

                if (dto.AdvancepaymentDetails != null)
                {
                    foreach (var pd in dto.AdvancepaymentDetails)
                    {
                        _db.LaundryOrderPaymentDetails.Add(new LaundryOrderPaymentDetail
                        {
                            LaundryOrderHeaderId = header.Id,
                            PaymentMethod = pd.PaymentMethod,
                            Amount = pd.Amount,
                            PaymentType = "advance"
                        });
                    }
                }

                if (dto.PaymentDetails != null)
                {
                    var existingFinal = await _db.LaundryOrderPaymentDetails
                        .Where(p => p.LaundryOrderHeaderId == id && p.PaymentType == "final")
                        .ToListAsync();
                    _db.LaundryOrderPaymentDetails.RemoveRange(existingFinal);

                    foreach (var pd in dto.PaymentDetails)
                    {
                        _db.LaundryOrderPaymentDetails.Add(new LaundryOrderPaymentDetail
                        {
                            LaundryOrderHeaderId = header.Id,
                            PaymentMethod = pd.PaymentMethod,
                            Amount = pd.Amount,
                            PaymentType = "final"
                        });
                    }
                }

                // Create payment voucher if excessAmount > 0
                var excessAmt = dto.ExcessAmount ?? 0;
                if (excessAmt > 0)
                {
                    header.VoucherAmount = excessAmt;
                    await CreateExcessAmountVoucherAsync(header, excessAmt);
                    header.ExcessAmountVoucher = "paymentvoucher";
                }

                await _db.SaveChangesAsync();

                // Apply stock movement / invoice when the status crosses into or out of a
                // terminal state (delivered / cancelled). Items must be persisted first.
                await ApplyStatusTransitionAsync(header, oldStatus, header.Status);

                await _db.SaveChangesAsync();

                return new LaundryOrderResultDto
                {
                    Success = true,
                    Message = "Laundry order updated successfully.",
                    LaundryOrderId = header.Id,
                    ReferenceNo = header.ReferenceNo
                };
            }
            catch (Exception ex)
            {
                return new LaundryOrderResultDto
                {
                    Success = false,
                    Message = ex.InnerException?.Message ?? ex.Message
                };
            }
        }

        public async Task<LaundryOrderPagedResult> GetLaundryOrdersByStatusAsync(int? branchId, string[] statuses, int page, int pageSize)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new LaundryOrderPagedResult();

            var query = _db.LaundryOrderHeaders
                .AsNoTracking()
                .Where(r => r.StoreId == storeId.Value);

            var tenantBranchId = _tenantService.GetCurrentBranchId();
            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);
            else if (tenantBranchId.HasValue)
                query = query.Where(r => r.BranchId == tenantBranchId.Value);

            query = query.Where(r => statuses.Contains(r.Status));

            var totalCount = await query.CountAsync();

            var data = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new LaundryOrderListDto
                {
                    Id = r.Id,
                    ReferenceNo = r.ReferenceNo,
                    CustomerId = r.CustomerId,
                    CustomerName = r.CustomerName,
                    CustomerPhone = r.CustomerPhone,
                    BranchId = r.BranchId,
                    OrderDate = r.OrderDate,
                    ExpectedDeliveryDate = r.ExpectedDeliveryDate,
                    ServiceType = r.ServiceType,
                    Status = r.Status,
                    AdvancePaymentAmount = r.AdvancePaymentAmount,
                    DiscountAmount = r.DiscountAmount,
                    BalanceDue = r.BalanceDue,
                    ExcessAmount = r.ExcessAmount,
                    ExcessAmountVoucher = r.ExcessAmountVoucher,
                    VoucherAmount = r.VoucherAmount,
                    Subtotal = r.Subtotal,
                    Tax = r.Tax,
                    Total = r.Total,
                    Invoice = r.Invoice ?? "not generated"
                })
                .ToListAsync();

            return new LaundryOrderPagedResult
            {
                Data = data,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<LaundryOrderResultDto> UpdateStatusAsync(int id, string status)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return new LaundryOrderResultDto { Success = false, Message = "Store not found." };

                var header = await _db.LaundryOrderHeaders
                    .FirstOrDefaultAsync(r => r.StoreId == storeId.Value && r.Id == id);

                if (header == null)
                    return new LaundryOrderResultDto { Success = false, Message = $"Laundry order with ID {id} not found." };

                var validStatuses = new[]
                {
                    "collected", "sorting", "soaking", "washing", "drycleaning",
                    "rinsing", "drying", "ironing", "steampressing", "folding",
                    "completed", "delivered", "cancelled"
                };

                var newStatus = status.ToLower().Trim();
                if (!validStatuses.Contains(newStatus))
                    return new LaundryOrderResultDto { Success = false, Message = $"Invalid status '{status}'." };

                var oldStatus = header.Status;
                header.Status = newStatus;
                header.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                // Decrease stock and (for delivered) generate an invoice when the order
                // moves into a terminal state; restore stock if it moves back out.
                await ApplyStatusTransitionAsync(header, oldStatus, newStatus);

                await _db.SaveChangesAsync();

                return new LaundryOrderResultDto
                {
                    Success = true,
                    Message = $"Status updated to '{newStatus}'.",
                    LaundryOrderId = header.Id,
                    ReferenceNo = header.ReferenceNo
                };
            }
            catch (Exception ex)
            {
                return new LaundryOrderResultDto
                {
                    Success = false,
                    Message = ex.InnerException?.Message ?? ex.Message
                };
            }
        }

        public async Task<LaundryOrderResultDto> DeleteLaundryOrderAsync(int id)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return new LaundryOrderResultDto { Success = false, Message = "Store not found." };

                var header = await _db.LaundryOrderHeaders
                    .FirstOrDefaultAsync(r => r.StoreId == storeId.Value && r.Id == id);

                if (header == null)
                    return new LaundryOrderResultDto { Success = false, Message = $"Laundry order with ID {id} not found." };

                var items = await _db.LaundryOrderItems
                    .Where(i => i.LaundryOrderHeaderId == id)
                    .ToListAsync();
                var payments = await _db.LaundryOrderPaymentDetails
                    .Where(p => p.LaundryOrderHeaderId == id)
                    .ToListAsync();

                _db.LaundryOrderItems.RemoveRange(items);
                _db.LaundryOrderPaymentDetails.RemoveRange(payments);
                _db.LaundryOrderHeaders.Remove(header);

                await _db.SaveChangesAsync();

                return new LaundryOrderResultDto
                {
                    Success = true,
                    Message = "Laundry order deleted successfully.",
                    LaundryOrderId = id,
                    ReferenceNo = header.ReferenceNo
                };
            }
            catch (Exception ex)
            {
                return new LaundryOrderResultDto
                {
                    Success = false,
                    Message = ex.InnerException?.Message ?? ex.Message
                };
            }
        }

        private async Task<string> CreateExcessAmountVoucherAsync(LaundryOrderHeader header, decimal voucherAmount)
        {
            var storeId = header.StoreId ?? 0;
            var branchId = header.BranchId ?? 0;

            // Generate voucher number
            var lastVoucherNo = await _db.PaymentVouchers
                .Where(pv => pv.StoreId == storeId)
                .OrderByDescending(pv => pv.PaymentVoucherId)
                .Select(pv => pv.VoucherNo)
                .FirstOrDefaultAsync();

            var nextNum = 1;
            if (!string.IsNullOrEmpty(lastVoucherNo))
            {
                var numPart = new string(lastVoucherNo.Where(char.IsDigit).ToArray());
                if (int.TryParse(numPart, out var parsed))
                    nextNum = parsed + 1;
            }
            var voucherNo = $"PV-{nextNum:D5}";

            // Find Cash ledger for this branch
            var cashLedger = await _db.Ledgers
                .Include(l => l.AccountGroup)
                .Where(l => l.StoreId == storeId && l.BranchId == branchId
                    && l.Title == "Cash"
                    && l.AccountGroup != null && l.AccountGroup.GroupName == "Cash")
                .FirstOrDefaultAsync();

            var paymentLedgerId = cashLedger?.Id ?? 0;

            var paymentVoucher = new PaymentVoucher
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                PaymentMethod = "CASH",
                TransactionType = "Debit",
                PaymentLedgerId = paymentLedgerId,
                TotalAmount = voucherAmount,
                Remarks = $"Laundry Order Excess Amount - Ref: {header.ReferenceNo}",
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CreatedByUserId = _tenantService.GetCurrentUserId(),
                Entries = new List<PaymentVoucherEntry>()
            };

            // If cash ledger found, add entry
            if (cashLedger != null)
            {
                paymentVoucher.Entries.Add(new PaymentVoucherEntry
                {
                    LedgerId = cashLedger.Id,
                    Narration = $"Excess amount from Laundry Order {header.ReferenceNo}",
                    Amount = voucherAmount
                });
            }

            _db.PaymentVouchers.Add(paymentVoucher);
            await _db.SaveChangesAsync();

            return voucherNo;
        }

        private static bool IsTerminalStatus(string? status)
            => status == "delivered" || status == "cancelled";

        /// <summary>
        /// Adjusts inventory stock for every item on an order. sign = -1 removes the
        /// items from stock (delivered/cancelled), sign = +1 puts them back.
        /// </summary>
        private async Task AdjustStockForOrderAsync(int headerId, int sign)
        {
            var items = await _db.LaundryOrderItems
                .Where(i => i.LaundryOrderHeaderId == headerId)
                .ToListAsync();

            foreach (var item in items)
            {
                if (!item.ItemId.HasValue)
                    continue;

                var dbItem = await _db.Items.FirstOrDefaultAsync(i => i.Id == item.ItemId.Value);
                if (dbItem != null)
                    dbItem.Stock += sign * item.Quantity;
            }
        }

        /// <summary>
        /// Handles the side effects of a laundry order status change:
        /// entering a terminal state (delivered/cancelled) removes stock, and a
        /// delivered order is assigned an invoice number; leaving a terminal state
        /// restores stock.
        /// </summary>
        private async Task ApplyStatusTransitionAsync(LaundryOrderHeader header, string? oldStatus, string? newStatus)
        {
            var wasTerminal = IsTerminalStatus(oldStatus);
            var isTerminal = IsTerminalStatus(newStatus);

            if (!wasTerminal && isTerminal)
            {
                await AdjustStockForOrderAsync(header.Id, -1);
            }
            else if (wasTerminal && !isTerminal)
            {
                await AdjustStockForOrderAsync(header.Id, +1);
            }

            if (newStatus == "delivered" && string.IsNullOrEmpty(header.Invoice))
            {
                header.Invoice = await GenerateInvoiceNoAsync(header.StoreId ?? 0, header.BranchId);
            }
        }

        private async Task<string> GenerateInvoiceNoAsync(int storeId, int? branchId)
        {
            var query = _db.LaundryOrderHeaders
                .Where(r => r.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            var allInvoices = await query
                .Where(r => r.Invoice != null)
                .Select(r => r.Invoice)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var inv in allInvoices)
            {
                var numericPart = new string(inv!.Where(char.IsDigit).ToArray());
                if (int.TryParse(numericPart, out int num) && num > maxNumber)
                    maxNumber = num;
            }

            return $"INV{maxNumber + 1:D2}";
        }

        private async Task<string> GenerateReferenceNoAsync(int storeId, int? branchId)
        {
            var query = _db.LaundryOrderHeaders
                .Where(r => r.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            var lastRef = await query
                .Where(r => r.ReferenceNo != null)
                .OrderByDescending(r => r.Id)
                .Select(r => r.ReferenceNo)
                .FirstOrDefaultAsync();

            var nextNumber = 1;
            if (!string.IsNullOrEmpty(lastRef))
            {
                var numericPart = new string(lastRef.Where(char.IsDigit).ToArray());
                if (int.TryParse(numericPart, out var lastNumber))
                    nextNumber = lastNumber + 1;
            }

            return $"LDY{nextNumber:D4}";
        }
    }
}
