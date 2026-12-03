using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;
using System.Text.Json;

namespace BillingManagementSystem.Application.Services
{
    public class RentalSaleService : IRentalSaleService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public RentalSaleService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<RentalSaleResultDto> CreateRentalSaleAsync(RentalSaleDto dto)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return new RentalSaleResultDto { Success = false, Message = "Store not found." };

                var branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

                // Generate reference number (REN01, REN02, ...)
                var referenceNo = await GenerateReferenceNoAsync(storeId.Value, branchId);

                var header = new RentalSaleHeader
                {
                    StoreId = storeId.Value,
                    BranchId = branchId,
                    CustomerId = dto.CustomerId,
                    ReferenceNo = referenceNo,
                    BillDate = dto.BillDate,
                    AdvancePaymentAmount = dto.AdvancepaymentAmount,
                    AdvancePaymentMethod = dto.AdvancepaymentMethod,
                    Subtotal = dto.Subtotal,
                    Tax = dto.Tax,
                    Total = dto.Total,
                    TaxType = dto.TaxType,
                    SaleType = "rentalsale",
                    Status = dto.Status ?? "pending",
                    ReturnDate = dto.ReturnDate,
                    ReturnTime = dto.ReturnTime,
                    DiscountAmount = dto.DiscountAmount ?? 0,
                    BalanceDue = dto.BalanceDue ?? 0,
                    ExcessAmount = dto.ExcessAmount ?? 0,
                    ExcessAmountVoucher = null,
                    VoucherAmount = 0,
                    PaymentMethod = dto.PaymentMethod,
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };

                _db.RentalSaleHeaders.Add(header);
                await _db.SaveChangesAsync();

                // Create payment voucher if excessAmount > 0
                var excessAmt = dto.ExcessAmount ?? 0;
                if (excessAmt > 0)
                {
                    header.VoucherAmount = excessAmt;
                    await CreateExcessAmountVoucherAsync(header, excessAmt);
                    header.ExcessAmountVoucher = "paymentvoucher";
                }

                // Generate invoice number if completed
                if (header.Status == "completed")
                {
                    header.Invoice = await GenerateInvoiceNoAsync(storeId.Value, branchId);
                }

                await _db.SaveChangesAsync();

                // Add items
                if (dto.Items != null && dto.Items.Count > 0)
                {
                    // Get general settings for negative stock check
                    var generalSettings = await _db.GeneralSettings
                        .AsNoTracking()
                        .FirstOrDefaultAsync(s => s.StoreId == storeId.Value && s.BranchId == branchId);
                    bool allowNegativeStock = generalSettings?.NegativeStockEntry ?? true;

                    foreach (var item in dto.Items)
                    {
                        // Load item with variants for stock/serial operations
                        var dbItem = await _db.Items
                            .Include(i => i.Variants)
                            .FirstOrDefaultAsync(i => i.Id == item.ItemId);

                        if (dbItem == null)
                            return new RentalSaleResultDto { Success = false, Message = $"Item with ID {item.ItemId} not found." };

                        // Validate and consume serial numbers
                        var serialNumbers = NormalizeSerialNumbers(item.SerialNumbers);
                        if (dbItem.SerialNumberAvailable)
                        {
                            var requiredCount = (int)item.Quantity;
                            if (serialNumbers == null || serialNumbers.Count != requiredCount)
                                return new RentalSaleResultDto { Success = false, Message = $"Item '{dbItem.ItemName}' requires exactly {requiredCount} serial numbers." };

                            var effectiveVariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null;
                            ItemVariant? variant = null;
                            if (effectiveVariantId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                                variant = dbItem.Variants.FirstOrDefault(v => v.Id == effectiveVariantId.Value);

                            ConsumeSerialNumbersFromInventory(dbItem, variant, serialNumbers);
                        }
                        else
                        {
                            item.SerialNumbers = null;
                            serialNumbers = null;
                        }

                        // Decrease stock
                        var multiplier = item.Multiplier ?? 1m;
                        var effectiveVarId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null;
                        ItemVariant? stockVariant = null;
                        if (effectiveVarId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                            stockVariant = dbItem.Variants.FirstOrDefault(v => v.Id == effectiveVarId.Value);

                        if (stockVariant != null)
                        {
                            if (dbItem.VariantType == Domain.Enums.VariantType.Qty)
                            {
                                var stockToDeduct = item.Quantity * multiplier;
                                if (!allowNegativeStock && dbItem.Stock < stockToDeduct)
                                    return new RentalSaleResultDto { Success = false, Message = $"Not enough stock for {stockVariant.Name} of {dbItem.ItemName}. Available: {dbItem.Stock}" };
                                dbItem.Stock -= stockToDeduct;
                            }
                            else if (dbItem.VariantType == Domain.Enums.VariantType.Feature)
                            {
                                if (!allowNegativeStock && stockVariant.Stock < item.Quantity)
                                    return new RentalSaleResultDto { Success = false, Message = $"Not enough stock for {stockVariant.Name} of {dbItem.ItemName}. Available: {stockVariant.Stock}" };
                                stockVariant.Stock -= item.Quantity;
                            }
                        }
                        else
                        {
                            if (!allowNegativeStock && dbItem.Stock < item.Quantity)
                                return new RentalSaleResultDto { Success = false, Message = $"Not enough stock for item {dbItem.ItemName}." };
                            dbItem.Stock -= item.Quantity;
                        }

                        var saleItem = new RentalSaleItem
                        {
                            RentalSaleHeaderId = header.Id,
                            ItemId = item.ItemId,
                            Quantity = item.Quantity,
                            Rate = item.Rate,
                            DiscountPercent = item.DiscountPercent ?? 0,
                            Tax = item.Tax,
                            Amount = item.Amount,
                            GstType = item.GstType,
                            VariantId = item.VariantId,
                            Multiplier = item.Multiplier ?? 1,
                            SerialNumbersJson = serialNumbers != null && serialNumbers.Count > 0
                                ? JsonSerializer.Serialize(serialNumbers)
                                : null
                        };
                        _db.RentalSaleItems.Add(saleItem);
                    }
                    await _db.SaveChangesAsync();
                }

                // Add advance payment details
                if (dto.AdvancepaymentDetails != null && dto.AdvancepaymentDetails.Count > 0)
                {
                    foreach (var pd in dto.AdvancepaymentDetails)
                    {
                        _db.RentalSalePaymentDetails.Add(new RentalSalePaymentDetail
                        {
                            RentalSaleHeaderId = header.Id,
                            PaymentMethod = pd.PaymentMethod,
                            Amount = pd.Amount,
                            PaymentType = "advance"
                        });
                    }
                    await _db.SaveChangesAsync();
                }

                // Add final payment details
                if (dto.PaymentDetails != null && dto.PaymentDetails.Count > 0)
                {
                    foreach (var pd in dto.PaymentDetails)
                    {
                        _db.RentalSalePaymentDetails.Add(new RentalSalePaymentDetail
                        {
                            RentalSaleHeaderId = header.Id,
                            PaymentMethod = pd.PaymentMethod,
                            Amount = pd.Amount,
                            PaymentType = "final"
                        });
                    }
                    await _db.SaveChangesAsync();
                }

                return new RentalSaleResultDto
                {
                    Success = true,
                    Message = "Rental sale created successfully.",
                    RentalSaleId = header.Id,
                    ReferenceNo = header.ReferenceNo
                };
            }
            catch (Exception ex)
            {
                return new RentalSaleResultDto
                {
                    Success = false,
                    Message = ex.InnerException?.Message ?? ex.Message
                };
            }
        }

        public async Task<IEnumerable<RentalSaleListDto>> GetRentalSalesAsync(int? branchId, DateTime? fromDate, DateTime? toDate)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Enumerable.Empty<RentalSaleListDto>();

            var query = _db.RentalSaleHeaders
                .Include(r => r.Customer)
                .Where(r => r.StoreId == storeId.Value);

            // Apply branch filter
            var tenantBranchId = _tenantService.GetCurrentBranchId();
            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);
            else if (tenantBranchId.HasValue)
                query = query.Where(r => r.BranchId == tenantBranchId.Value);

            if (fromDate.HasValue)
                query = query.Where(r => r.BillDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(r => r.BillDate <= toDate.Value.Date.AddDays(1).AddTicks(-1));

            var results = await query
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new RentalSaleListDto
                {
                    Id = r.Id,
                    ReferenceNo = r.ReferenceNo,
                    CustomerName = r.Customer != null ? r.Customer.Name : null,
                    CustomerId = r.CustomerId,
                    BranchId = r.BranchId,
                    BillDate = r.BillDate,
                    ReturnDate = r.ReturnDate,
                    ReturnTime = r.ReturnTime,
                    DiscountAmount = r.DiscountAmount,
                    BalanceDue = r.BalanceDue,
                    ExcessAmount = r.ExcessAmount,
                    ExcessAmountVoucher = r.ExcessAmountVoucher,
                    VoucherAmount = r.VoucherAmount,
                    AdvancePaymentAmount = r.AdvancePaymentAmount,
                    Total = r.Total,
                    Status = r.Status,
                    Invoice = r.Invoice ?? "not generated"
                })
                .ToListAsync();

            return results;
        }

        public async Task<RentalSalePagedResult> GetRentalSalesPendingAsync(int? branchId, int page, int pageSize)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new RentalSalePagedResult();

            var query = _db.RentalSaleHeaders
                .Include(r => r.Customer)
                .Where(r => r.StoreId == storeId.Value && r.Status == "pending");

            var tenantBranchId = _tenantService.GetCurrentBranchId();
            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);
            else if (tenantBranchId.HasValue)
                query = query.Where(r => r.BranchId == tenantBranchId.Value);

            var totalCount = await query.CountAsync();

            var results = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new RentalSaleListDto
                {
                    Id = r.Id,
                    ReferenceNo = r.ReferenceNo,
                    CustomerName = r.Customer != null ? r.Customer.Name : null,
                    CustomerId = r.CustomerId,
                    BranchId = r.BranchId,
                    BillDate = r.BillDate,
                    ReturnDate = r.ReturnDate,
                    ReturnTime = r.ReturnTime,
                    DiscountAmount = r.DiscountAmount,
                    BalanceDue = r.BalanceDue,
                    ExcessAmount = r.ExcessAmount,
                    ExcessAmountVoucher = r.ExcessAmountVoucher,
                    VoucherAmount = r.VoucherAmount,
                    AdvancePaymentAmount = r.AdvancePaymentAmount,
                    Total = r.Total,
                    Status = r.Status,
                    Invoice = r.Invoice ?? "not generated"
                })
                .ToListAsync();

            return new RentalSalePagedResult
            {
                Data = results,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<RentalSalePagedResult> GetRentalSalesCompletedAsync(int? branchId, int page, int pageSize)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return new RentalSalePagedResult();

            var query = _db.RentalSaleHeaders
                .Include(r => r.Customer)
                .Where(r => r.StoreId == storeId.Value && r.Status == "completed");

            var tenantBranchId = _tenantService.GetCurrentBranchId();
            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);
            else if (tenantBranchId.HasValue)
                query = query.Where(r => r.BranchId == tenantBranchId.Value);

            var totalCount = await query.CountAsync();

            var results = await query
                .OrderByDescending(r => r.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(r => new RentalSaleListDto
                {
                    Id = r.Id,
                    ReferenceNo = r.ReferenceNo,
                    CustomerName = r.Customer != null ? r.Customer.Name : null,
                    CustomerId = r.CustomerId,
                    BranchId = r.BranchId,
                    BillDate = r.BillDate,
                    ReturnDate = r.ReturnDate,
                    ReturnTime = r.ReturnTime,
                    DiscountAmount = r.DiscountAmount,
                    BalanceDue = r.BalanceDue,
                    ExcessAmount = r.ExcessAmount,
                    ExcessAmountVoucher = r.ExcessAmountVoucher,
                    VoucherAmount = r.VoucherAmount,
                    AdvancePaymentAmount = r.AdvancePaymentAmount,
                    Total = r.Total,
                    Status = r.Status,
                    Invoice = r.Invoice ?? "not generated"
                })
                .ToListAsync();

            return new RentalSalePagedResult
            {
                Data = results,
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize
            };
        }

        public async Task<IEnumerable<RentalSaleListDto>> GetRentalSaleInvoicesAsync(int? branchId, DateTime? fromDate, DateTime? toDate)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Enumerable.Empty<RentalSaleListDto>();

            var query = _db.RentalSaleHeaders
                .Include(r => r.Customer)
                .Where(r => r.StoreId == storeId.Value && r.Status == "completed" && r.Invoice != null);

            var tenantBranchId = _tenantService.GetCurrentBranchId();
            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);
            else if (tenantBranchId.HasValue)
                query = query.Where(r => r.BranchId == tenantBranchId.Value);

            if (fromDate.HasValue)
                query = query.Where(r => r.BillDate >= fromDate.Value.Date);

            if (toDate.HasValue)
                query = query.Where(r => r.BillDate <= toDate.Value.Date.AddDays(1).AddTicks(-1));

            var results = await query
                .OrderByDescending(r => r.CreatedAt)
                .Select(r => new RentalSaleListDto
                {
                    Id = r.Id,
                    ReferenceNo = r.ReferenceNo,
                    CustomerName = r.Customer != null ? r.Customer.Name : null,
                    CustomerId = r.CustomerId,
                    BranchId = r.BranchId,
                    BillDate = r.BillDate,
                    ReturnDate = r.ReturnDate,
                    ReturnTime = r.ReturnTime,
                    DiscountAmount = r.DiscountAmount,
                    BalanceDue = r.BalanceDue,
                    ExcessAmount = r.ExcessAmount,
                    ExcessAmountVoucher = r.ExcessAmountVoucher,
                    VoucherAmount = r.VoucherAmount,
                    AdvancePaymentAmount = r.AdvancePaymentAmount,
                    Total = r.Total,
                    Status = r.Status,
                    Invoice = r.Invoice ?? "not generated"
                })
                .ToListAsync();

            return results;
        }

        public async Task<RentalSaleDetailDto?> GetRentalSaleByReferenceNoAsync(string referenceNo, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return null;

            var query = _db.RentalSaleHeaders
                .Include(r => r.Customer)
                .Include(r => r.RentalSaleItems!)
                    .ThenInclude(i => i.Item)
                .Include(r => r.RentalSalePaymentDetails)
                .Where(r => r.StoreId == storeId.Value && r.ReferenceNo == referenceNo);

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            var header = await query.FirstOrDefaultAsync();

            if (header == null)
                return null;

            var advancePayments = header.RentalSalePaymentDetails?
                .Where(p => p.PaymentType == "advance")
                .Select(p => new RentalSalePaymentDetailDto { PaymentMethod = p.PaymentMethod, Amount = p.Amount })
                .ToList();

            var finalPayments = header.RentalSalePaymentDetails?
                .Where(p => p.PaymentType == "final")
                .Select(p => new RentalSalePaymentDetailDto { PaymentMethod = p.PaymentMethod, Amount = p.Amount })
                .ToList();

            var items = header.RentalSaleItems?.Select(i => new RentalSaleItemDetailDto
            {
                ItemId = i.ItemId ?? 0,
                ItemName = i.Item?.ItemName,
                Quantity = i.Quantity,
                Rate = i.Rate,
                DiscountPercent = i.DiscountPercent,
                Tax = i.Tax,
                Amount = i.Amount,
                GstType = i.GstType,
                VariantId = i.VariantId,
                Multiplier = i.Multiplier,
                SerialNumbers = !string.IsNullOrEmpty(i.SerialNumbersJson)
                    ? JsonSerializer.Deserialize<List<string>>(i.SerialNumbersJson)
                    : null,
                SACCode = i.Item?.SACCode,
                Unit = i.Item?.Unit
            }).ToList();

            return new RentalSaleDetailDto
            {
                Id = header.Id,
                ReferenceNo = header.ReferenceNo,
                CustomerId = header.CustomerId,
                CustomerName = header.Customer?.Name,
                BranchId = header.BranchId,
                BillDate = header.BillDate,
                ReturnDate = header.ReturnDate,
                ReturnTime = header.ReturnTime,
                DiscountAmount = header.DiscountAmount,
                BalanceDue = header.BalanceDue,
                ExcessAmount = header.ExcessAmount,
                ExcessAmountVoucher = header.ExcessAmountVoucher,
                VoucherAmount = header.VoucherAmount,
                AdvancePaymentAmount = header.AdvancePaymentAmount,
                AdvancePaymentMethod = header.AdvancePaymentMethod,
                AdvancePaymentDetails = advancePayments,
                PaymentMethod = header.PaymentMethod,
                PaymentDetails = finalPayments,
                Subtotal = header.Subtotal,
                Tax = header.Tax,
                Total = header.Total,
                TaxType = header.TaxType,
                SaleType = header.SaleType,
                Status = header.Status,
                Invoice = header.Invoice ?? "not generated",
                Items = items
            };
        }

        public async Task<RentalSaleResultDto> UpdateRentalSaleAsync(int id, RentalSaleDto dto)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return new RentalSaleResultDto { Success = false, Message = "Store not found." };

                var header = await _db.RentalSaleHeaders
                    .Include(r => r.RentalSaleItems)
                    .Where(r => r.StoreId == storeId.Value && r.Id == id)
                    .FirstOrDefaultAsync();

                if (header == null)
                    return new RentalSaleResultDto { Success = false, Message = $"Rental sale with ID {id} not found." };

                // Validate status
                var oldStatus = header.Status;
                var newStatus = dto.Status?.ToLower() ?? header.Status;
                if (newStatus != "pending" && newStatus != "completed")
                    return new RentalSaleResultDto { Success = false, Message = "Status must be 'pending' or 'completed'." };

                // If completing, returnDate is required
                if (newStatus == "completed")
                {
                    if (!dto.ReturnDate.HasValue)
                        return new RentalSaleResultDto { Success = false, Message = "ReturnDate is required when completing a rental sale." };

                    // If balanceDue > 0, paymentMethod and paymentDetails are required
                    if ((dto.BalanceDue ?? 0) > 0)
                    {
                        if (string.IsNullOrWhiteSpace(dto.PaymentMethod))
                            return new RentalSaleResultDto { Success = false, Message = "PaymentMethod is required when balanceDue > 0." };
                        if (dto.PaymentDetails == null || dto.PaymentDetails.Count == 0)
                            return new RentalSaleResultDto { Success = false, Message = "PaymentDetails is required when balanceDue > 0." };
                    }

                    // If excessAmount > 0, paymentMethod and paymentDetails should be null
                    if ((dto.ExcessAmount ?? 0) > 0)
                    {
                        dto.PaymentMethod = null;
                        dto.PaymentDetails = null;
                    }
                }

                // Update header fields
                header.CustomerId = dto.CustomerId ?? header.CustomerId;
                header.BranchId = dto.BranchId ?? header.BranchId;
                header.BillDate = dto.BillDate ?? header.BillDate;
                header.ReturnDate = dto.ReturnDate;
                header.ReturnTime = dto.ReturnTime;
                header.DiscountAmount = dto.DiscountAmount ?? 0;
                header.BalanceDue = dto.BalanceDue ?? 0;
                header.ExcessAmount = dto.ExcessAmount ?? 0;
                header.VoucherAmount = dto.VoucherAmount ?? 0;
                header.AdvancePaymentAmount = dto.AdvancepaymentAmount;
                header.AdvancePaymentMethod = dto.AdvancepaymentMethod ?? header.AdvancePaymentMethod;
                header.PaymentMethod = dto.PaymentMethod;
                header.Subtotal = dto.Subtotal;
                header.Tax = dto.Tax;
                header.Total = dto.Total;
                header.TaxType = dto.TaxType ?? header.TaxType;
                header.Status = newStatus;
                header.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                // Update items - remove old, add new
                if (dto.Items != null && dto.Items.Count > 0)
                {
                    var existingItems = await _db.RentalSaleItems
                        .Where(i => i.RentalSaleHeaderId == id)
                        .ToListAsync();
                    _db.RentalSaleItems.RemoveRange(existingItems);

                    foreach (var item in dto.Items)
                    {
                        _db.RentalSaleItems.Add(new RentalSaleItem
                        {
                            RentalSaleHeaderId = header.Id,
                            ItemId = item.ItemId,
                            Quantity = item.Quantity,
                            Rate = item.Rate,
                            DiscountPercent = item.DiscountPercent ?? 0,
                            Tax = item.Tax,
                            Amount = item.Amount,
                            GstType = item.GstType,
                            VariantId = item.VariantId,
                            Multiplier = item.Multiplier ?? 1,
                            SerialNumbersJson = item.SerialNumbers != null && item.SerialNumbers.Count > 0
                                ? JsonSerializer.Serialize(item.SerialNumbers)
                                : null
                        });
                    }
                }

                // When completing (rental return): increase stock and restore serial numbers
                if (newStatus == "completed" && oldStatus == "pending")
                {
                    var rentalItems = await _db.RentalSaleItems
                        .Where(i => i.RentalSaleHeaderId == id)
                        .ToListAsync();

                    foreach (var rentalItem in rentalItems)
                    {
                        var dbItem = await _db.Items
                            .Include(i => i.Variants)
                            .FirstOrDefaultAsync(i => i.Id == rentalItem.ItemId);

                        if (dbItem == null) continue;

                        // Restore serial numbers to inventory
                        if (dbItem.SerialNumberAvailable && !string.IsNullOrWhiteSpace(rentalItem.SerialNumbersJson))
                        {
                            var effectiveVariantId = rentalItem.VariantId.HasValue && rentalItem.VariantId.Value > 0 ? rentalItem.VariantId : null;
                            ItemVariant? variant = null;
                            if (effectiveVariantId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                                variant = dbItem.Variants.FirstOrDefault(v => v.Id == effectiveVariantId.Value);

                            RestoreSerialNumbersToInventory(dbItem, variant, rentalItem.SerialNumbersJson);
                        }

                        // Increase stock (return product to inventory)
                        var multiplier = rentalItem.Multiplier;
                        var effectiveVarId = rentalItem.VariantId.HasValue && rentalItem.VariantId.Value > 0 ? rentalItem.VariantId : null;
                        ItemVariant? stockVariant = null;
                        if (effectiveVarId.HasValue && dbItem.HasVariants && dbItem.Variants != null)
                            stockVariant = dbItem.Variants.FirstOrDefault(v => v.Id == effectiveVarId.Value);

                        if (stockVariant != null)
                        {
                            if (dbItem.VariantType == Domain.Enums.VariantType.Qty)
                            {
                                dbItem.Stock += rentalItem.Quantity * multiplier;
                            }
                            else if (dbItem.VariantType == Domain.Enums.VariantType.Feature)
                            {
                                stockVariant.Stock += rentalItem.Quantity;
                            }
                        }
                        else
                        {
                            dbItem.Stock += rentalItem.Quantity;
                        }
                    }
                    await _db.SaveChangesAsync();
                }

                // Update advance payment details
                if (dto.AdvancepaymentDetails != null)
                {
                    var existingAdvance = await _db.RentalSalePaymentDetails
                        .Where(p => p.RentalSaleHeaderId == id && p.PaymentType == "advance")
                        .ToListAsync();
                    _db.RentalSalePaymentDetails.RemoveRange(existingAdvance);

                    foreach (var pd in dto.AdvancepaymentDetails)
                    {
                        _db.RentalSalePaymentDetails.Add(new RentalSalePaymentDetail
                        {
                            RentalSaleHeaderId = header.Id,
                            PaymentMethod = pd.PaymentMethod,
                            Amount = pd.Amount,
                            PaymentType = "advance"
                        });
                    }
                }

                // Update final payment details
                if (dto.PaymentDetails != null)
                {
                    var existingFinal = await _db.RentalSalePaymentDetails
                        .Where(p => p.RentalSaleHeaderId == id && p.PaymentType == "final")
                        .ToListAsync();
                    _db.RentalSalePaymentDetails.RemoveRange(existingFinal);

                    foreach (var pd in dto.PaymentDetails)
                    {
                        _db.RentalSalePaymentDetails.Add(new RentalSalePaymentDetail
                        {
                            RentalSaleHeaderId = header.Id,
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

                // Generate invoice number if completed and not already generated
                if (newStatus == "completed" && string.IsNullOrEmpty(header.Invoice))
                {
                    header.Invoice = await GenerateInvoiceNoAsync(header.StoreId ?? 0, header.BranchId);
                }

                await _db.SaveChangesAsync();

                return new RentalSaleResultDto
                {
                    Success = true,
                    Message = newStatus == "completed"
                        ? "Rental sale completed successfully."
                        : "Rental sale updated successfully.",
                    RentalSaleId = header.Id
                };
            }
            catch (Exception ex)
            {
                return new RentalSaleResultDto
                {
                    Success = false,
                    Message = ex.InnerException?.Message ?? ex.Message
                };
            }
        }

        private async Task<string> CreateExcessAmountVoucherAsync(RentalSaleHeader header, decimal voucherAmount)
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
                Remarks = $"Rental Sale Excess Amount - Ref: {header.ReferenceNo}",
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
                    Narration = $"Excess amount from Rental Sale {header.ReferenceNo}",
                    Amount = voucherAmount
                });
            }

            _db.PaymentVouchers.Add(paymentVoucher);
            await _db.SaveChangesAsync();

            return voucherNo;
        }

        private async Task<string> GenerateReferenceNoAsync(int storeId, int? branchId)
        {
            var query = _db.RentalSaleHeaders
                .Where(r => r.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            var lastRef = await query
                .Where(r => r.ReferenceNo != null)
                .OrderByDescending(r => r.Id)
                .Select(r => r.ReferenceNo)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (!string.IsNullOrEmpty(lastRef))
            {
                var numericPart = new string(lastRef.Where(char.IsDigit).ToArray());
                if (int.TryParse(numericPart, out int lastNumber))
                    nextNumber = lastNumber + 1;
            }

            return $"REN{nextNumber:D2}";
        }

        private async Task<string> GenerateInvoiceNoAsync(int storeId, int? branchId)
        {
            var query = _db.RentalSaleHeaders
                .Where(r => r.StoreId == storeId);

            if (branchId.HasValue)
                query = query.Where(r => r.BranchId == branchId.Value);

            var lastInvoice = await query
                .Where(r => r.Invoice != null)
                .OrderByDescending(r => r.Id)
                .Select(r => r.Invoice)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (!string.IsNullOrEmpty(lastInvoice))
            {
                var numericPart = new string(lastInvoice.Where(char.IsDigit).ToArray());
                if (int.TryParse(numericPart, out int lastNumber))
                    nextNumber = lastNumber + 1;
            }

            return $"INV{nextNumber:D2}";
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

        private static List<string>? DeserializeSerialNumbers(string? serialNumbersJson)
        {
            if (string.IsNullOrWhiteSpace(serialNumbersJson))
                return null;

            try
            {
                var list = JsonSerializer.Deserialize<List<string>>(serialNumbersJson);
                return list != null && list.Count > 0 ? list : null;
            }
            catch
            {
                return null;
            }
        }

        private static void ConsumeSerialNumbersFromInventory(Item dbItem, ItemVariant? variant, List<string> serialNumbers)
        {
            if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Feature)
            {
                var pool = DeserializeSerialNumbers(variant.SerialNumbersJson) ?? new List<string>();
                foreach (var serial in serialNumbers)
                {
                    if (!pool.Any(s => s.Equals(serial, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException(
                            $"Serial number '{serial}' for variant '{variant.Name}' of '{dbItem.ItemName}' is not available in stock.");
                }
                var remaining = pool
                    .Where(s => !serialNumbers.Any(sold => sold.Equals(s, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                variant.SerialNumbersJson = remaining.Count > 0 ? JsonSerializer.Serialize(remaining) : null;
            }
            else
            {
                var pool = DeserializeSerialNumbers(dbItem.SerialNumbersJson) ?? new List<string>();
                foreach (var serial in serialNumbers)
                {
                    if (!pool.Any(s => s.Equals(serial, StringComparison.OrdinalIgnoreCase)))
                        throw new InvalidOperationException(
                            $"Serial number '{serial}' for item '{dbItem.ItemName}' is not available in stock.");
                }
                var remaining = pool
                    .Where(s => !serialNumbers.Any(sold => sold.Equals(s, StringComparison.OrdinalIgnoreCase)))
                    .ToList();
                dbItem.SerialNumbersJson = remaining.Count > 0 ? JsonSerializer.Serialize(remaining) : null;
            }
        }

        private static void RestoreSerialNumbersToInventory(Item dbItem, ItemVariant? variant, string? serialNumbersJson)
        {
            if (string.IsNullOrWhiteSpace(serialNumbersJson)) return;
            var soldSerials = DeserializeSerialNumbers(serialNumbersJson);
            if (soldSerials == null || soldSerials.Count == 0) return;

            if (variant != null && dbItem.VariantType == Domain.Enums.VariantType.Feature)
            {
                var existing = DeserializeSerialNumbers(variant.SerialNumbersJson) ?? new List<string>();
                existing.AddRange(soldSerials.Where(s => !existing.Any(e => e.Equals(s, StringComparison.OrdinalIgnoreCase))));
                variant.SerialNumbersJson = JsonSerializer.Serialize(existing);
            }
            else
            {
                var existing = DeserializeSerialNumbers(dbItem.SerialNumbersJson) ?? new List<string>();
                existing.AddRange(soldSerials.Where(s => !existing.Any(e => e.Equals(s, StringComparison.OrdinalIgnoreCase))));
                dbItem.SerialNumbersJson = JsonSerializer.Serialize(existing);
            }
        }
    }
}
