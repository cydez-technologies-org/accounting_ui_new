using BillingManagementSystem.Application.Dtos.Kot;
using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Infrastructure.Extensions;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class KotSaleService : IKotSaleService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;
        private readonly IPosService _posService;

        public KotSaleService(ApplicationDbContext db, ITenantService tenantService, IPosService posService)
        {
            _db = db;
            _tenantService = tenantService;
            _posService = posService;
        }

        /// <summary>
        /// Generate KOT only — sends order to kitchen. No payment processing, no stock deduction, no journal entries.
        /// </summary>
        public async Task<KotResultDto> GenerateKotAsync(GenerateKotDto dto)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                ValidateKotItems(dto);

                int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
                if (!branchId.HasValue)
                    return Fail("BranchId is required.");

                string kotNo = await GenerateKotNoAsync(branchId.Value);

                int? resolvedCheckInId = null;
                string resolvedCustomerName = dto.CustomerName ?? string.Empty;
                if (dto.RoomId.HasValue)
                {
                    var activeCheckIn = await _db.GuestCheckIns
                        .Where(g => g.RoomId == dto.RoomId.Value && g.Status == CheckInStatus.CheckedIn)
                        .Select(g => new { g.Id, g.GuestName })
                        .FirstOrDefaultAsync();
                    if (activeCheckIn == null)
                        return Fail("No active check-in found for this room.");
                    resolvedCheckInId = activeCheckIn.Id;
                    resolvedCustomerName = activeCheckIn.GuestName;
                }

                // KOT tax type follows the store's tax regime
                var kotStoreId = _tenantService.GetCurrentStoreId();
                var storeRegime = await _db.Stores
                    .Where(s => s.Id == kotStoreId)
                    .Select(s => s.TaxRegime)
                    .FirstOrDefaultAsync();
                var kotTaxType = string.Equals(storeRegime, "VAT", StringComparison.OrdinalIgnoreCase) ? "VAT" : "GST";

                var kotHeader = new KotHeader
                {
                    KotNo = kotNo,
                    StoreId = kotStoreId,
                    BranchId = branchId,
                    CustomerId = dto.CustomerId == 0 ? null : dto.CustomerId,
                    CustomerName = resolvedCustomerName,
                    OrderTypeId = dto.OrderTypeId,
                    TableNo = dto.TableNo.Count > 0 ? string.Join(",", dto.TableNo) : null,
                    KotNote = dto.KotNote,
                    TaxType = kotTaxType,
                    Subtotal = 0m,
                    Tax = 0m,
                    Total = 0m,
                    InvoiceDiscountPercent = 0m,
                    Status = KotStatus.Pending,
                    PaymentStatus = PaymentStatus.Unpaid,
                    BillDates = dto.BillDates,
                    GuestCheckInId = resolvedCheckInId,
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };

                string batch = $"{kotNo}-1";

                // Load Item entities for SalesInclusive fallback
                var itemIds = dto.Items.Select(i => i.ItemId).Distinct().ToList();
                var dbItemMap = await _db.Items.Where(i => itemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);

                var kotItems = dto.Items.Select(item => {
                    var dbItem = dbItemMap.GetValueOrDefault(item.ItemId);
                    // Use Item master's SalesRate for non-variant items (like POS)
                    var effectiveRate = (item.VariantId.HasValue && item.VariantId.Value > 0)
                        ? item.Rate
                        : (dbItem?.SalesRate ?? item.Rate);
                    var isInclusive = "Inclusive".Equals(item.GstType, StringComparison.OrdinalIgnoreCase)
                        || (string.IsNullOrEmpty(item.GstType) && (
                            "Inclusive".Equals(dbItem?.GSTType, StringComparison.OrdinalIgnoreCase)
                            || (dbItem?.SalesInclusive == true)));
                    var resolvedGstType = isInclusive ? "Inclusive" : "Exclusive";
                    var grossAmount = effectiveRate * item.Quantity;
                    decimal baseAmount = isInclusive ? grossAmount / (1 + item.Tax / 100m) : grossAmount;
                    var discountAmount = baseAmount * ((item.DiscountPercent ?? 0m) / 100m);
                    var taxableAmount = baseAmount - discountAmount;
                    var tax = Math.Round(taxableAmount * item.Tax / 100m, 2);
                    var amount = Math.Round(taxableAmount + tax, 2);
                    return new KotItem
                {
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Rate = effectiveRate,
                    DiscountPercent = item.DiscountPercent ?? 0m,
                    TaxPercent = item.Tax,
                    Tax = tax,
                    Amount = amount,
                    GstType = resolvedGstType,
                    VariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null,
                    Multiplier = item.Multiplier ?? 1m,
                    Note = item.Note,
                    KotBatch = batch,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                }).ToList();

                // Calculate totals server-side from items
                kotHeader.Subtotal = kotItems.Sum(i => i.Amount);
                kotHeader.Tax = kotItems.Sum(i => i.Tax);
                kotHeader.Total = kotHeader.Subtotal + kotHeader.Tax;

                kotHeader.KotItems = kotItems;
                _db.KotHeaders.Add(kotHeader);
                await _db.SaveChangesAsync();

                if (kotHeader.GuestCheckInId.HasValue)
                {
                    var checkIn = await _db.GuestCheckIns.FindAsync(kotHeader.GuestCheckInId.Value);
                    if (checkIn != null && checkIn.Status == CheckInStatus.CheckedIn)
                    {
                        checkIn.BalanceAmount += kotHeader.Total;
                        checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                        await _db.SaveChangesAsync();
                    }
                }

                await transaction.CommitAsync();

                return new KotResultDto
                {
                    Success = true,
                    Message = "KOT generated successfully",
                    KotId = kotHeader.Id,
                    KotNo = kotHeader.KotNo,
                    Total = kotHeader.Total
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return Fail(ex.Message);
            }
        }

        /// <summary>
        /// Quick Bill — creates KOT + processes sale (stock deduction, journal entries, payment) in one shot.
        /// </summary>
        public async Task<KotResultDto> QuickBillAsync(KotSaleDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.PaymentMethod))
                return Fail("PaymentMethod is required for Quick Bill.");

            // 1. Convert to SaleDto and process sale via existing PosService
            var saleDto = new SaleDto
            {
                CustomerId = dto.CustomerId,
                BranchId = dto.BranchId,
                Items = dto.Items.Select(i => new SaleItemDto
                {
                    ItemId = i.ItemId,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier
                }).ToList(),
                PaymentMethod = dto.PaymentMethod,
                PaymentDetails = dto.PaymentDetails?.Select(p => new PaymentDetailDto
                {
                    PaymentMethod = p.PaymentMethod,
                    Amount = p.Amount
                }).ToList(),
                Subtotal = dto.Subtotal,
                Tax = dto.Tax,
                Total = dto.Total,
                CashGiven = dto.CashGiven,
                BillDates = dto.BillDates,
                TaxType = dto.TaxType,
                InvoiceDiscountPercent = dto.InvoiceDiscountPercent
            };

            var saleResult = await _posService.ProcessSaleAsync(saleDto);

            if (!saleResult.Success)
                return Fail(saleResult.Message);

            // 2. Create KOT record linked to the sale
            try
            {
                int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
                string kotNo = await GenerateKotNoAsync(branchId ?? 0);

                int? resolvedCheckInId = null;
                string resolvedCustomerName = dto.CustomerName ?? string.Empty;
                if (dto.RoomId.HasValue)
                {
                    var activeCheckIn = await _db.GuestCheckIns
                        .Where(g => g.RoomId == dto.RoomId.Value && g.Status == CheckInStatus.CheckedIn)
                        .Select(g => new { g.Id, g.GuestName })
                        .FirstOrDefaultAsync();
                    if (activeCheckIn == null)
                        return Fail("No active check-in found for this room.");
                    resolvedCheckInId = activeCheckIn.Id;
                    resolvedCustomerName = activeCheckIn.GuestName;
                }

                // Check if this is a Takeaway order and whether enableTakeawayUpdate is off
                bool isTakeawayCompleted = false;
                if (dto.OrderTypeId.HasValue)
                {
                    var orderTypeName = await _db.OrderTypes
                        .Where(o => o.Id == dto.OrderTypeId.Value)
                        .Select(o => o.Name)
                        .FirstOrDefaultAsync();

                    if (string.Equals(orderTypeName, "Takeaway", StringComparison.OrdinalIgnoreCase) && branchId.HasValue)
                    {
                        var enableTakeawayUpdate = await _db.GeneralSettings
                            .Where(s => s.StoreId == _tenantService.GetCurrentStoreId() && s.BranchId == branchId.Value)
                            .Select(s => s.EnableTakeawayUpdate)
                            .FirstOrDefaultAsync();

                        // enableTakeawayUpdate defaults to true; when false, auto-complete the takeaway
                        if (!enableTakeawayUpdate)
                            isTakeawayCompleted = true;
                    }
                }

                var kotHeader = new KotHeader
                {
                    KotNo = kotNo,
                    StoreId = _tenantService.GetCurrentStoreId(),
                    BranchId = branchId,
                    CustomerId = dto.CustomerId == 0 ? null : dto.CustomerId,
                    CustomerName = resolvedCustomerName,
                    OrderTypeId = dto.OrderTypeId,
                    TableNo = null,
                    KotNote = dto.KotNote,
                    TaxType = dto.TaxType ?? "GST",
                    Subtotal = dto.Subtotal,
                    Tax = dto.Tax,
                    Total = dto.Total,
                    InvoiceDiscountPercent = dto.InvoiceDiscountPercent ?? 0m,
                    Status = KotStatus.Billed,
                    PaymentMethod = dto.PaymentMethod,
                    PaymentStatus = PaymentStatus.Paid,
                    CashGiven = saleResult.CashGiven,
                    BalanceGiven = saleResult.BalanceGiven,
                    SalesHeaderId = saleResult.SaleId,
                    GuestCheckInId = resolvedCheckInId,
                    BillDates = dto.BillDates,
                    TakeawayStatus = isTakeawayCompleted ? "Completed" : "Pending",
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };

                string qbBatch = $"{kotNo}-1";

                var kotItems = dto.Items.Select(item => new KotItem
                {
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    DiscountPercent = item.DiscountPercent ?? 0m,
                    TaxPercent = item.Tax,
                    Tax = 0m,
                    Amount = item.Amount,
                    GstType = item.GstType,
                    VariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null,
                    Multiplier = item.Multiplier ?? 1m,
                    Note = item.Note,
                    KotBatch = qbBatch,
                    Status = isTakeawayCompleted ? KotItemStatus.Served : KotItemStatus.Pending,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                }).ToList();

                kotHeader.KotItems = kotItems;
                _db.KotHeaders.Add(kotHeader);
                await _db.SaveChangesAsync();

                if (kotHeader.GuestCheckInId.HasValue)
                {
                    var checkIn = await _db.GuestCheckIns.FindAsync(kotHeader.GuestCheckInId.Value);
                    if (checkIn != null && checkIn.Status == CheckInStatus.CheckedIn)
                    {
                        checkIn.BalanceAmount += kotHeader.Total;
                        checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                        await _db.SaveChangesAsync();
                    }
                }

                return new KotResultDto
                {
                    Success = true,
                    Message = "Quick Bill processed successfully",
                    KotId = kotHeader.Id,
                    KotNo = kotHeader.KotNo,
                    InvoiceNumber = saleResult.BillNo,
                    SaleId = saleResult.SaleId,
                    Total = saleResult.Total,
                    CashGiven = saleResult.CashGiven,
                    BalanceGiven = saleResult.BalanceGiven
                };
            }
            catch (Exception ex)
            {
                // Sale was already committed — KOT record creation failed but sale is valid
                return new KotResultDto
                {
                    Success = true,
                    Message = $"Sale processed (BillNo: {saleResult.BillNo}) but KOT record creation failed: {ex.Message}",
                    SaleId = saleResult.SaleId,
                    InvoiceNumber = saleResult.BillNo,
                    Total = saleResult.Total,
                    CashGiven = saleResult.CashGiven,
                    BalanceGiven = saleResult.BalanceGiven
                };
            }
        }

        public async Task<KotResultDto> QuickBillDeliveryAsync(KotSaleDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            if (!dto.OrderTypeId.HasValue || dto.OrderTypeId == 0)
            {
                dto.OrderTypeId = await _db.OrderTypes
                    .Where(o => o.StoreId == storeId && o.Name == "Delivery")
                    .Select(o => o.Id)
                    .FirstOrDefaultAsync();
            }

            // If PaymentMethod is provided, use the normal quick bill flow
            if (!string.IsNullOrWhiteSpace(dto.PaymentMethod))
                return await QuickBillAsync(dto);

            // No payment — create unpaid SalesHeader + KOT (unpaid delivery)
            try
            {
                int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();
                string billNo = await GenerateKotBillNoAsync(branchId);

                // Delivery charge is added on top of the items total.
                var deliveryCharge = dto.DeliveryCharge;
                var finalTotal = dto.Total + deliveryCharge;

                // Create unpaid SalesHeader to hold the invoice number
                var salesHeader = new BillingManagementSystem.Domain.Models.SalesHeader
                {
                    CustomerId = dto.CustomerId == 0 ? null : dto.CustomerId,
                    PaymentMethod = null,
                    Subtotal = dto.Subtotal,
                    Tax = dto.Tax,
                    Total = finalTotal,
                    DeliveryCharge = deliveryCharge,
                    Discount = 0m,
                    InvoiceDiscountPercent = dto.InvoiceDiscountPercent ?? 0m,
                    TaxType = dto.TaxType ?? "GST",
                    InvoiceNumber = billNo,
                    InvoiceDate = dto.BillDates,
                    BillNo = billNo,
                    BillDates = dto.BillDates,
                    PaymentStatus = PaymentStatus.Unpaid,
                    PaidAmount = 0m,
                    BalanceAmount = finalTotal,
                    CashGiven = 0m,
                    BalanceGiven = 0m,
                    StoreId = storeId,
                    BranchId = branchId,
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    UpdatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    SalesItems = dto.Items.Select(item => new Domain.Models.SalesItem
                    {
                        ItemId = item.ItemId,
                        Quantity = item.Quantity,
                        Rate = item.Rate,
                        DiscountPercent = item.DiscountPercent ?? 0m,
                        TaxPercent = item.Tax,
                        Tax = item.Rate * item.Quantity * (1 - (item.DiscountPercent ?? 0m) / 100m) * item.Tax / 100m,
                        Amount = item.Amount,
                        GstType = item.GstType ?? "Exclusive",
                        VariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null,
                        Multiplier = item.Multiplier ?? 1m
                    }).ToList()
                };

                _db.SalesHeaders.Add(salesHeader);
                await _db.SaveChangesAsync();

                string kotNo = await GenerateKotNoAsync(branchId ?? 0);

                int? resolvedCheckInId = null;
                string resolvedCustomerName = dto.CustomerName ?? string.Empty;
                if (dto.RoomId.HasValue)
                {
                    var activeCheckIn = await _db.GuestCheckIns
                        .Where(g => g.RoomId == dto.RoomId.Value && g.Status == CheckInStatus.CheckedIn)
                        .Select(g => new { g.Id, g.GuestName })
                        .FirstOrDefaultAsync();
                    if (activeCheckIn == null)
                        return Fail("No active check-in found for this room.");
                    resolvedCheckInId = activeCheckIn.Id;
                    resolvedCustomerName = activeCheckIn.GuestName;
                }

                var kotHeader = new KotHeader
                {
                    KotNo = kotNo,
                    StoreId = storeId,
                    BranchId = branchId,
                    CustomerId = dto.CustomerId == 0 ? null : dto.CustomerId,
                    CustomerName = resolvedCustomerName,
                    OrderTypeId = dto.OrderTypeId,
                    TableNo = null,
                    KotNote = dto.KotNote,
                    TaxType = dto.TaxType ?? "GST",
                    Subtotal = dto.Subtotal,
                    Tax = dto.Tax,
                    Total = finalTotal,
                    DeliveryCharge = deliveryCharge,
                    InvoiceDiscountPercent = dto.InvoiceDiscountPercent ?? 0m,
                    Status = KotStatus.Billed,
                    PaymentMethod = null,
                    PaymentStatus = PaymentStatus.Unpaid,
                    CashGiven = 0m,
                    BalanceGiven = 0m,
                    SalesHeaderId = salesHeader.Id,
                    GuestCheckInId = resolvedCheckInId,
                    BillDates = dto.BillDates,
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };

                string qbBatch = $"{kotNo}-1";

                var kotItems = dto.Items.Select(item => new KotItem
                {
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Rate = item.Rate,
                    DiscountPercent = item.DiscountPercent ?? 0m,
                    TaxPercent = item.Tax,
                    Tax = 0m,
                    Amount = item.Amount,
                    GstType = item.GstType,
                    VariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null,
                    Multiplier = item.Multiplier ?? 1m,
                    Note = item.Note,
                    KotBatch = qbBatch,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                }).ToList();

                kotHeader.KotItems = kotItems;
                _db.KotHeaders.Add(kotHeader);
                await _db.SaveChangesAsync();

                if (kotHeader.GuestCheckInId.HasValue)
                {
                    var checkIn = await _db.GuestCheckIns.FindAsync(kotHeader.GuestCheckInId.Value);
                    if (checkIn != null && checkIn.Status == CheckInStatus.CheckedIn)
                    {
                        checkIn.BalanceAmount += kotHeader.Total;
                        checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                        await _db.SaveChangesAsync();
                    }
                }

                return new KotResultDto
                {
                    Success = true,
                    Message = "Quick Bill Delivery created (Unpaid)",
                    KotId = kotHeader.Id,
                    KotNo = kotHeader.KotNo,
                    InvoiceNumber = billNo,
                    SaleId = salesHeader.Id,
                    Total = finalTotal,
                    CashGiven = 0m,
                    BalanceGiven = 0m
                };
            }
            catch (Exception ex)
            {
                return Fail($"Failed to create delivery bill: {ex.Message}");
            }
        }

        private void ValidateKotItems(GenerateKotDto dto)
        {
            if (dto.Items == null || dto.Items.Count == 0)
                throw new InvalidOperationException("At least one item is required.");

            if (string.IsNullOrWhiteSpace(dto.CustomerName) && !dto.RoomId.HasValue)
                throw new InvalidOperationException("CustomerName is required.");

            foreach (var item in dto.Items)
            {
                if (item.Quantity <= 0)
                    throw new InvalidOperationException($"Invalid Quantity for item {item.ItemId}. Must be greater than 0.");

                if (item.Quantity > 999999.999m)
                    throw new InvalidOperationException($"Invalid Quantity for item {item.ItemId}. Maximum allowed is 999,999.999.");

                if (item.Rate < 0m)
                    throw new InvalidOperationException($"Invalid Rate for item {item.ItemId}. Must be 0 or greater.");

                if (item.DiscountPercent.HasValue && (item.DiscountPercent.Value < 0m || item.DiscountPercent.Value > 100m))
                    throw new InvalidOperationException($"Invalid DiscountPercent for item {item.ItemId}. Must be between 0 and 100.");

                if (item.Tax < 0m || item.Tax > 100m)
                    throw new InvalidOperationException($"Invalid Tax for item {item.ItemId}. Must be between 0 and 100.");
            }


        }

        private async Task<string> GenerateKotNoAsync(int branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var kotNos = await _db.KotHeaders
                .Where(k => k.StoreId == storeId && k.BranchId == branchId)
                .Select(k => k.KotNo)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var kotNo in kotNos)
            {
                if (kotNo.StartsWith("KOT") && int.TryParse(kotNo.Substring(3), out int number) && number > maxNumber)
                    maxNumber = number;
            }

            return $"KOT{maxNumber + 1}";
        }

        /// <summary>
        /// Returns the current status of each table (T1..TN) based on active KOTs.
        /// Status: Empty | Occupied | OrderDelay | OrderServed
        /// Table becomes Empty only after all KOTs are settled (Billed).
        /// Shows ALL active KOTs per table, not just the latest.
        /// </summary>
        public async Task<List<TableStatusDto>> GetTableStatusesAsync(int tableCount, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            // Get table order wait time from General Settings (default 30 minutes)
            var waitTimeMinutes = await _db.GeneralSettings
                .Where(s => s.StoreId == storeId && (branchId == null || s.BranchId == branchId.Value))
                .Select(s => (int?)s.TableOrderWaitTime)
                .FirstOrDefaultAsync() ?? 30;

            // Only fetch unsettled KOTs — Billed/Cancelled KOTs mean the table is free
            var activeStatuses = new[] { KotStatus.Pending, KotStatus.InProgress, KotStatus.Completed };

            var activeKots = await _db.KotHeaders
                .Where(k => k.StoreId == storeId
                    && (branchId == null || k.BranchId == branchId)
                    && activeStatuses.Contains(k.Status)
                    && k.PaymentStatus != PaymentStatus.Paid
                    && k.TableNo != null
                    && !k.MergedIntoKotId.HasValue)
                .Select(k => new { k.KotNo, k.TableNo, k.Status, k.CreatedAt, k.GenerateBillStatus, k.CustomerName })
                .ToListAsync();

            // Read BranchTables for id, tableNo, tableType
            var branchTables = branchId.HasValue
                ? await _db.BranchTables
                    .Where(t => t.BranchId == branchId.Value)
                    .OrderBy(t => t.Id)
                    .ToListAsync()
                : new List<BranchTable>();

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var result = new List<TableStatusDto>();

            // Always list exactly tableCount tables: use BranchTable data where available, virtual entries for the rest
            for (int i = 0; i < tableCount; i++)
            {
                int tableId;
                string tableLabel;
                string tableName;
                string tableType;

                if (i < branchTables.Count)
                {
                    tableId = branchTables[i].Id;
                    tableLabel = branchTables[i].TableNo;
                    tableName = string.IsNullOrEmpty(branchTables[i].TableName) ? branchTables[i].TableNo : branchTables[i].TableName;
                    tableType = branchTables[i].TableType;
                }
                else
                {
                    tableId = 0;
                    tableLabel = $"T{i + 1}";
                    tableName = $"T{i + 1}";
                    tableType = "Dine in";
                }
                var tableKots = activeKots
                    .Where(k => k.TableNo!.Split(',').Select(t => t.Trim())
                        .Contains(tableLabel, StringComparer.OrdinalIgnoreCase))
                    .OrderBy(k => k.CreatedAt)
                    .ToList();

                string tableStatus;

                if (tableKots.Count == 0)
                {
                    tableStatus = "Empty";
                }
                else
                {
                    bool anyBillGenerated = tableKots.Any(k => k.GenerateBillStatus);
                    bool allServed = tableKots.All(k => k.Status == KotStatus.Completed);
                    bool anyDelay = tableKots.Any(k =>
                        (k.Status == KotStatus.Pending || k.Status == KotStatus.InProgress)
                        && (int)(now - k.CreatedAt).TotalMinutes > waitTimeMinutes);

                    if (anyDelay)
                        tableStatus = "OrderDelay";
                    else if (anyBillGenerated)
                        tableStatus = "BillGenerated";
                    else if (allServed)
                        tableStatus = "OrderServed";
                    else
                        tableStatus = "Occupied";
                }

                var kotInfos = tableKots.Select(k =>
                {
                    var mins = (int)(now - k.CreatedAt).TotalMinutes;
                    string kotStatus;
                    if (k.GenerateBillStatus)
                        kotStatus = "BillGenerated";
                    else
                        kotStatus = k.Status switch
                        {
                            KotStatus.Completed => "OrderServed",
                            KotStatus.Pending or KotStatus.InProgress when mins > waitTimeMinutes => "OrderDelay",
                            _ => "Occupied"
                        };
                    return new TableKotInfoDto
                    {
                        KotNo = k.KotNo,
                        Status = kotStatus,
                        CustomerName = string.IsNullOrWhiteSpace(k.CustomerName) ? "Walk-in" : k.CustomerName,
                        MinutesElapsed = mins,
                        CreatedAt = k.CreatedAt
                    };
                }).ToList();

                result.Add(new TableStatusDto
                {
                    Id = tableId,
                    TableNo = tableLabel,
                    TableName = tableName,
                    TableType = tableType,
                    Status = tableStatus,
                    TotalKots = tableKots.Count,
                    Kots = kotInfos
                });
            }

            return result;
        }

        /// <summary>
        /// Returns all active KOTs for a specific table, with full item details, waiter name, and order type name.
        /// </summary>
        public async Task<TableKotsDto> GetKotsByTableAsync(string tableNo, int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var activeStatuses = new[] { KotStatus.Pending, KotStatus.InProgress, KotStatus.Completed, KotStatus.Billed };

            var kots = await _db.KotHeaders
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Item)
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Variant)
                .Include(k => k.SalesHeader)
                .Where(k => k.StoreId == storeId
                    && (branchId == null || k.BranchId == branchId)
                    && activeStatuses.Contains(k.Status)
                    && k.TableNo != null
                    && k.TableNo.Contains(tableNo))
                .OrderBy(k => k.CreatedAt)
                .ToListAsync();

            // Exact match filter (avoid T1 matching T10, T11, etc.)
            // Only return KOTs where PaymentStatus is not Paid
            // Exclude secondary merged KOTs (they are shown via the primary KOT)
            var filteredKots = kots
                .Where(k => k.TableNo!.Split(',')
                    .Select(t => t.Trim())
                    .Contains(tableNo, StringComparer.OrdinalIgnoreCase))
                .Where(k => k.PaymentStatus != PaymentStatus.Paid)
                .Where(k => !k.MergedIntoKotId.HasValue)
                .ToList();

            if (filteredKots.Count == 0)
                return new TableKotsDto { TableNo = tableNo, BranchId = branchId, TotalKots = 0 };

            // Look up the table name from BranchTable
            var branchTable = await _db.BranchTables
                .Where(t => t.BranchId == branchId && t.TableNo == tableNo)
                .FirstOrDefaultAsync();
            var tableName = branchTable?.TableName;

            // For merged primary KOTs, load their secondary KOTs' items
            var mergedPrimaryIds = filteredKots
                .Where(k => k.InvoiceStatus == "Merged")
                .Select(k => k.Id)
                .ToList();

            var secondaryKots = mergedPrimaryIds.Count > 0
                ? await _db.KotHeaders
                    .Include(k => k.KotItems).ThenInclude(i => i.Item)
                    .Include(k => k.KotItems).ThenInclude(i => i.Variant)
                    .Where(k => k.MergedIntoKotId.HasValue && mergedPrimaryIds.Contains(k.MergedIntoKotId.Value))
                    .ToListAsync()
                : new List<KotHeader>();

            // Group secondary KOTs by their primary KOT Id
            var secondaryByPrimary = secondaryKots.GroupBy(k => k.MergedIntoKotId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            // Batch-load order type names
            var orderTypeIds = filteredKots.Where(k => k.OrderTypeId.HasValue).Select(k => k.OrderTypeId!.Value).Distinct().ToList();
            var orderTypeMap = await _db.Set<BillingManagementSystem.Domain.Models.OrderType>()
                .Where(o => orderTypeIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o.Name);

            // Batch-load waiter names
            var waiterIds = filteredKots.Where(k => !string.IsNullOrEmpty(k.CreatedByUserId)).Select(k => k.CreatedByUserId!).Distinct().ToList();
            var waiterMap = await _db.Users
                .Where(u => waiterIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName ?? u.UserName ?? string.Empty);

            // Load order type price overrides for all KOTs
            var allOrderTypeIds = filteredKots.Where(k => k.OrderTypeId.HasValue).Select(k => k.OrderTypeId!.Value).Distinct().ToList();
            var allItemIds = filteredKots.SelectMany(k => k.KotItems.Select(i => i.ItemId)).Distinct().ToList();
            var orderTypePriceMap = allOrderTypeIds.Count > 0
                ? await _db.ItemOrderTypePrices
                    .Where(p => p.VariantId == null && allOrderTypeIds.Contains(p.OrderTypeId) && allItemIds.Contains(p.ItemId) && p.BranchId == branchId)
                    .ToDictionaryAsync(p => (p.ItemId, p.OrderTypeId), p => p)
                : new Dictionary<(int, int), Domain.Models.ItemOrderTypePrice>();

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var kotDetails = filteredKots.Select(k =>
            {
                // Collect items: primary KOT items + secondary KOT items (if merged)
                var allItems = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).ToList();
                List<string>? mergedKotNos = null;

                if (k.InvoiceStatus == "Merged" && secondaryByPrimary.TryGetValue(k.Id, out var secKots))
                {
                    mergedKotNos = new List<string> { k.KotNo };
                    foreach (var sec in secKots)
                    {
                        allItems.AddRange(sec.KotItems.Where(i => i.Status != KotItemStatus.Cancelled));
                        mergedKotNos.Add(sec.KotNo);
                    }
                }

                // Recalculate tax/amount using order type price override if available
                var itemTaxData = allItems.Select(i => {
                    // Check for order type price override
                    decimal? overrideRate = null;
                    if (k.OrderTypeId.HasValue && orderTypePriceMap.TryGetValue((i.ItemId, k.OrderTypeId.Value), out var otPrice))
                        overrideRate = otPrice.SalesRate;

                    var inclusive = "Inclusive".Equals(i.GstType, StringComparison.OrdinalIgnoreCase)
                        || (string.IsNullOrEmpty(i.GstType) && (
                            "Inclusive".Equals(i.Item?.GSTType, StringComparison.OrdinalIgnoreCase)
                            || (i.Item?.SalesInclusive == true)));
                    // Use the stored KOT item rate (set at KOT creation, updated by edit-price)
                    decimal effectiveRate = i.Rate;
                    var grossAmount = effectiveRate * i.Quantity;
                    decimal baseAmount = inclusive ? grossAmount / (1 + i.TaxPercent / 100m) : grossAmount;
                    var discountAmt = baseAmount * (i.DiscountPercent / 100m);
                    var taxableAmount = baseAmount - discountAmt;
                    var tax = Math.Round(taxableAmount * i.TaxPercent / 100m, 2);
                    var amount = Math.Round(taxableAmount + tax, 2);
                    return new { Item = i, IsInclusive = inclusive, Tax = tax, Amount = amount, Rate = effectiveRate, TaxableAmount = Math.Round(taxableAmount, 2) };
                }).ToList();
                var combinedSubtotal = itemTaxData.Sum(x => x.TaxableAmount);
                var combinedTax = itemTaxData.Sum(x => x.Tax);
                var combinedTotal = combinedSubtotal + combinedTax;

                return new TableKotDetailDto
                {
                    KotId = k.Id,
                    KotNo = k.KotNo,
                    Status = k.Status == KotStatus.Billed ? "Pending" : k.Status.ToString(),
                    KotNote = k.KotNote,
                    CustomerId = k.CustomerId,
                    CustomerName = k.CustomerName,
                    OrderTypeId = k.OrderTypeId,
                    OrderTypeName = k.OrderTypeId.HasValue && orderTypeMap.TryGetValue(k.OrderTypeId.Value, out var otName) ? otName : null,
                    WaiterName = !string.IsNullOrEmpty(k.CreatedByUserId) && waiterMap.TryGetValue(k.CreatedByUserId, out var wName) ? wName : null,
                    CreatedAt = k.CreatedAt,
                    MinutesElapsed = (int)(now - k.CreatedAt).TotalMinutes,
                    Subtotal = combinedSubtotal,
                    Tax = combinedTax,
                    Total = combinedTotal,
                    KotType = k.Status == KotStatus.Billed ? "Quick Bill" : "Generate Kot",
                    PaymentStatus = k.PaymentStatus.ToString(),
                    PaymentMethod = k.PaymentMethod,
                    GenerateBillStatus = k.GenerateBillStatus,
                    InvoiceNumber = k.GenerateBillStatus && k.SalesHeader != null ? (k.SalesHeader.InvoiceNumber ?? k.SalesHeader.BillNo) : null,
                    InvoiceStatus = k.InvoiceStatus,
                    MergedKot = mergedKotNos,
                    Items = allItems.Select(i => {
                        var td = itemTaxData.First(x => x.Item == i);
                        return new TableKotItemDto
                    {
                        KotItemId = i.Id,
                        ItemId = i.ItemId,
                        CategoryId = i.Item?.CategoryId,
                        Kotbatch = i.KotBatch,
                        ItemName = i.Item?.ItemName ?? string.Empty,
                        Quantity = i.Quantity,
                        Rate = td.Rate,
                        DiscountPercent = i.DiscountPercent,
                        TaxPercent = i.TaxPercent,
                        Tax = td.Tax,
                        Amount = td.Amount,
                        VariantName = i.VariantName ?? i.Variant?.Name,
                        Note = i.Note,
                        Status = i.Status.ToString(),
                        CreatedAt = i.CreatedAt
                    };
                    }).ToList()
                };
            }).ToList();

            return new TableKotsDto
            {
                TableNo = tableNo,
                TableName = tableName,
                BranchId = branchId,
                TotalKots = kotDetails.Count,
                Kots = kotDetails
            };
        }

        public async Task<GenerateBillResultDto> GenerateBillAsync(GenerateBillRequestDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var kot = await _db.KotHeaders
                .Include(k => k.KotItems).ThenInclude(i => i.Item)
                .Include(k => k.KotItems).ThenInclude(i => i.Variant)
                .FirstOrDefaultAsync(k => k.Id == dto.KotId && k.StoreId == storeId);

            if (kot == null)
                return new GenerateBillResultDto { Success = false, Message = "KOT not found." };

            if (kot.Status == KotStatus.Billed)
                return new GenerateBillResultDto { Success = false, Message = "KOT is already billed." };

            if (kot.Status == KotStatus.Cancelled)
                return new GenerateBillResultDto { Success = false, Message = "KOT is cancelled." };

            kot.GenerateBillStatus = dto.GenerateBillStatus;
            kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            if (dto.GenerateBillStatus)
            {
                // If KOT already has a draft SalesHeader, clean it up first
                if (kot.SalesHeaderId.HasValue)
                {
                    var existingDraft = await _db.SalesHeaders
                        .Include(s => s.SalesItems)
                        .FirstOrDefaultAsync(s => s.Id == kot.SalesHeaderId.Value);

                    if (existingDraft != null && existingDraft.PaymentStatus == PaymentStatus.Unpaid)
                    {
                        if (existingDraft.SalesItems != null)
                            _db.SalesItems.RemoveRange(existingDraft.SalesItems);
                        _db.SalesHeaders.Remove(existingDraft);
                    }
                    kot.SalesHeaderId = null;
                    await _db.SaveChangesAsync();
                }

                // Create a SalesHeader (invoice) with PaymentStatus = Unpaid
                var activeItems = kot.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).ToList();

                // If this is a merged KOT, also include items from secondary merged KOTs
                if (kot.InvoiceStatus == "Merged")
                {
                    var secondaryMergedKots = await _db.KotHeaders
                        .Include(k => k.KotItems).ThenInclude(i => i.Item)
                        .Include(k => k.KotItems).ThenInclude(i => i.Variant)
                        .Where(k => k.MergedIntoKotId == kot.Id)
                        .ToListAsync();

                    foreach (var secKot in secondaryMergedKots)
                    {
                        activeItems.AddRange(secKot.KotItems.Where(i => i.Status != KotItemStatus.Cancelled));
                    }
                }

                if (activeItems.Count == 0)
                    return new GenerateBillResultDto { Success = false, Message = "No active items in KOT." };

                int? branchId = kot.BranchId;
                string billNo = await GenerateKotBillNoAsync(branchId);

                // Calculate totals from active KOT items.
                // Use the already-correct i.Tax and i.Amount stored on each KotItem
                // (computed with inclusive/exclusive handling when the KOT was created).
                // Do NOT recalculate tax here — that would double-count tax for inclusive items
                // and add wrong tax for exclusive items that already have it baked into Amount.
                decimal tax = Math.Round(activeItems.Sum(i => i.Tax), 2);
                decimal total = Math.Round(activeItems.Sum(i => i.Amount), 2);
                decimal subtotal = Math.Round(total - tax, 2);

                // Tax breakdown
                decimal cgstAmt = 0m, sgstAmt = 0m, igstAmt = 0m;
                var taxType = kot.TaxType ?? "GST";
                if (tax > 0m)
                {
                    if (taxType.Equals("GST", StringComparison.OrdinalIgnoreCase))
                    {
                        cgstAmt = Math.Round(tax / 2m, 2);
                        sgstAmt = tax - cgstAmt;
                    }
                    else
                    {
                        igstAmt = tax;
                    }
                }

                // Create SalesHeader with Unpaid status (no stock deduction, no journal entries)
                var salesItems = activeItems
                    .GroupBy(i => new { i.ItemId, VariantId = i.VariantId ?? 0, i.Rate, i.DiscountPercent, i.TaxPercent })
                    .Select(g =>
                    {
                        var totalQty = g.Sum(i => i.Quantity);
                        var totalTax = Math.Round(g.Sum(i => i.Tax), 2);
                        var totalAmount = Math.Round(g.Sum(i => i.Amount), 2);
                        return new Domain.Models.SalesItem
                        {
                            ItemId = g.Key.ItemId,
                            Quantity = totalQty,
                            Rate = g.Key.Rate,
                            DiscountPercent = g.Key.DiscountPercent,
                            TaxPercent = g.Key.TaxPercent,
                            Tax = totalTax,
                            Amount = totalAmount,
                            CostRate = 0m,
                            GstType = g.First().GstType ?? "Exclusive",
                            VariantId = g.Key.VariantId == 0 ? null : g.Key.VariantId,
                            Multiplier = g.First().Multiplier,
                            VariantName = g.First().VariantName ?? g.First().Variant?.Name
                        };
                    }).ToList();

                var salesHeader = new Domain.Models.SalesHeader
                {
                    CustomerId = kot.CustomerId,
                    PaymentMethod = null,
                    Subtotal = subtotal,
                    Tax = tax,
                    Total = total,
                    Discount = 0m,
                    InvoiceDiscountPercent = kot.InvoiceDiscountPercent,
                    TaxType = taxType,
                    CgstAmount = cgstAmt,
                    SgstAmount = sgstAmt,
                    IgstAmount = igstAmt,
                    InvoiceNumber = billNo,
                    InvoiceDate = kot.BillDates ?? DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    BillNo = billNo,
                    BillDates = kot.BillDates ?? DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    PaymentStatus = PaymentStatus.Unpaid,
                    PaidAmount = 0m,
                    BalanceAmount = total,
                    CashGiven = 0m,
                    BalanceGiven = 0m,
                    StoreId = storeId,
                    BranchId = branchId,
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    UpdatedByUserId = _tenantService.GetCurrentUserId(),
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    SalesItems = salesItems
                };

                _db.SalesHeaders.Add(salesHeader);
                await _db.SaveChangesAsync();

                // Link SalesHeader to KOT
                kot.SalesHeaderId = salesHeader.Id;
                await _db.SaveChangesAsync();

                // Resolve names for response
                string? orderTypeName = null;
                if (kot.OrderTypeId.HasValue)
                {
                    orderTypeName = await _db.Set<Domain.Models.OrderType>()
                        .Where(o => o.Id == kot.OrderTypeId.Value)
                        .Select(o => o.Name)
                        .FirstOrDefaultAsync();
                }
                string? waiterName = null;
                if (!string.IsNullOrEmpty(kot.CreatedByUserId))
                {
                    waiterName = await _db.Users
                        .Where(u => u.Id == kot.CreatedByUserId)
                        .Select(u => u.FullName ?? u.UserName ?? string.Empty)
                        .FirstOrDefaultAsync();
                }

                return new GenerateBillResultDto
                {
                    Success = true,
                    Message = "Bill generated successfully",
                    KotId = kot.Id,
                    KotNo = kot.KotNo,
                    GenerateBillStatus = true,
                    SaleId = salesHeader.Id,
                    BillNo = billNo,
                    PaymentStatus = "Unpaid",
                    CustomerName = kot.CustomerName,
                    CustomerId = kot.CustomerId,
                    TableNo = kot.TableNo,
                    OrderTypeId = kot.OrderTypeId,
                    OrderTypeName = orderTypeName,
                    WaiterName = waiterName,
                    KotNote = kot.KotNote,
                    Subtotal = subtotal,
                    Tax = tax,
                    Total = total,
                    InvoiceDiscountPercent = kot.InvoiceDiscountPercent,
                    Discount = 0m,
                    BillDates = kot.BillDates,
                    CreatedAt = kot.CreatedAt,
                    Items = activeItems
                        .GroupBy(i => new { i.ItemId, VariantId = i.VariantId ?? 0, i.Rate, i.DiscountPercent, i.TaxPercent })
                        .Select(g => new GenerateBillItemDto
                        {
                            KotItemId = g.First().Id,
                            ItemId = g.Key.ItemId,
                            ItemName = g.First().Item?.ItemName ?? string.Empty,
                            VariantName = g.First().VariantName ?? g.First().Variant?.Name,
                            Quantity = g.Sum(i => i.Quantity),
                            Rate = g.Key.Rate,
                            DiscountPercent = g.Key.DiscountPercent,
                            TaxPercent = g.Key.TaxPercent,
                            Tax = g.Sum(i => i.Rate * i.Quantity * (1 - i.DiscountPercent / 100m) * i.TaxPercent / 100m),
                            Amount = g.Sum(i => i.Amount),
                            GstType = g.First().GstType,
                            Note = string.Join("; ", g.Where(i => !string.IsNullOrEmpty(i.Note)).Select(i => i.Note!).Distinct()),
                            KotBatch = g.First().KotBatch
                        }).ToList()
                };
            }
            else
            {
                // Revert generate bill: remove draft SalesHeader if exists
                if (kot.SalesHeaderId.HasValue)
                {
                    var draftSale = await _db.SalesHeaders
                        .Include(s => s.SalesItems)
                        .FirstOrDefaultAsync(s => s.Id == kot.SalesHeaderId.Value);

                    if (draftSale != null && draftSale.PaymentStatus == PaymentStatus.Unpaid)
                    {
                        if (draftSale.SalesItems != null)
                            _db.SalesItems.RemoveRange(draftSale.SalesItems);
                        _db.SalesHeaders.Remove(draftSale);
                    }
                    kot.SalesHeaderId = null;
                }

                await _db.SaveChangesAsync();

                return new GenerateBillResultDto
                {
                    Success = true,
                    Message = "Bill generation reverted",
                    KotId = kot.Id,
                    KotNo = kot.KotNo,
                    GenerateBillStatus = false
                };
            }
        }

        /// <summary>
        /// Generates a BillNo for KOT invoice.
        /// Mirrors the Retail flow (PosService.GenerateBillNoWithRetryAsync): the next
        /// number is Math.Max(InvoiceSettings.LastNumber, max BillNo in DB) + 1 and the
        /// counter is intentionally NOT persisted. This lets a deleted (latest) invoice
        /// number be reused on the next sale, exactly like the Retail module.
        /// </summary>
        private async Task<string> GenerateKotBillNoAsync(int? branchId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var invoiceSettings = storeId != null
                ? await _db.InvoiceSettings.FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == branchId)
                  ?? await _db.InvoiceSettings.FirstOrDefaultAsync(s => s.StoreId == storeId && s.BranchId == null)
                : null;

            var prefix = invoiceSettings?.Prefix ?? "INV";
            var configuredLastNumber = invoiceSettings?.LastNumber ?? 0;

            // Find max bill number from existing sales
            var billNos = await _db.SalesHeaders
                .Where(s => s.BillNo != null && s.BillNo.StartsWith(prefix) && s.StoreId == storeId)
                .Select(s => s.BillNo!)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var billNo in billNos)
            {
                var remaining = billNo.Substring(prefix.Length);
                if (int.TryParse(remaining, out int number) && number > maxNumber)
                    maxNumber = number;
            }

            var startNumber = Math.Max(configuredLastNumber, maxNumber);
            return $"{prefix}{startNumber + 1}";
        }

        public async Task<GeneratedBillsDto> GetGeneratedBillsAsync(int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            branchId ??= _tenantService.GetCurrentBranchId();

            var activeStatuses = new[] { KotStatus.Pending, KotStatus.InProgress, KotStatus.Completed };

            var kots = await _db.KotHeaders
                .Include(k => k.KotItems).ThenInclude(i => i.Item)
                .Include(k => k.KotItems).ThenInclude(i => i.Variant)
                .Include(k => k.SalesHeader)
                .Where(k => k.StoreId == storeId
                    && (branchId == null || k.BranchId == branchId)
                    && activeStatuses.Contains(k.Status)
                    && k.GenerateBillStatus
                    && k.PaymentStatus == PaymentStatus.Unpaid
                    && !k.MergedIntoKotId.HasValue)
                .OrderByDescending(k => k.UpdatedAt)
                .ToListAsync();

            if (kots.Count == 0)
                return new GeneratedBillsDto { BranchId = branchId, TotalBills = 0 };

            // Load secondary merged KOT items for merged primaries
            var mergedPrimaryIds = kots.Where(k => k.InvoiceStatus == "Merged").Select(k => k.Id).ToList();
            var secondaryKotsForBills = mergedPrimaryIds.Count > 0
                ? await _db.KotHeaders
                    .Include(k => k.KotItems).ThenInclude(i => i.Item)
                    .Include(k => k.KotItems).ThenInclude(i => i.Variant)
                    .Where(k => k.MergedIntoKotId.HasValue && mergedPrimaryIds.Contains(k.MergedIntoKotId.Value))
                    .ToListAsync()
                : new List<KotHeader>();
            var secByPrimaryForBills = secondaryKotsForBills.GroupBy(k => k.MergedIntoKotId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            var orderTypeIds = kots.Where(k => k.OrderTypeId.HasValue).Select(k => k.OrderTypeId!.Value).Distinct().ToList();
            var orderTypeMap = await _db.Set<BillingManagementSystem.Domain.Models.OrderType>()
                .Where(o => orderTypeIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o.Name);

            var waiterIds = kots.Where(k => !string.IsNullOrEmpty(k.CreatedByUserId)).Select(k => k.CreatedByUserId!).Distinct().ToList();
            var waiterMap = await _db.Users
                .Where(u => waiterIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName ?? u.UserName ?? string.Empty);

            var tableNoValuesForBills = kots
                .Where(k => !string.IsNullOrEmpty(k.TableNo))
                .SelectMany(k => k.TableNo!.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()))
                .Distinct().ToList();
            var tableNameMapForBills = await _db.BranchTables
                .Where(t => t.BranchId == branchId && tableNoValuesForBills.Contains(t.TableNo))
                .ToDictionaryAsync(t => t.TableNo, t => t.TableName);

            // Load order type price overrides for generated bills
            var allOrderTypeIds2 = kots.Where(k => k.OrderTypeId.HasValue).Select(k => k.OrderTypeId!.Value).Distinct().ToList();
            var allItemIds2 = kots.SelectMany(k => k.KotItems.Select(i => i.ItemId)).Distinct().ToList();
            var orderTypePriceMap2 = allOrderTypeIds2.Count > 0
                ? await _db.ItemOrderTypePrices
                    .Where(p => p.VariantId == null && allOrderTypeIds2.Contains(p.OrderTypeId) && allItemIds2.Contains(p.ItemId) && p.BranchId == branchId)
                    .ToDictionaryAsync(p => (p.ItemId, p.OrderTypeId), p => p)
                : new Dictionary<(int, int), Domain.Models.ItemOrderTypePrice>();

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var bills = kots.Select(k =>
            {
                var allItems = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).ToList();
                List<string>? mergedKotNos = null;

                if (k.InvoiceStatus == "Merged" && secByPrimaryForBills.TryGetValue(k.Id, out var secKots))
                {
                    mergedKotNos = new List<string> { k.KotNo };
                    foreach (var sec in secKots)
                    {
                        allItems.AddRange(sec.KotItems.Where(i => i.Status != KotItemStatus.Cancelled));
                        mergedKotNos.Add(sec.KotNo);
                    }
                }

                var itemTaxData2 = allItems.Select(i => {
                    // Check for order type price override
                    decimal? overrideRate = null;
                    if (k.OrderTypeId.HasValue && orderTypePriceMap2.TryGetValue((i.ItemId, k.OrderTypeId.Value), out var otPrice))
                        overrideRate = otPrice.SalesRate;

                    var inclusive = "Inclusive".Equals(i.GstType, StringComparison.OrdinalIgnoreCase)
                        || (string.IsNullOrEmpty(i.GstType) && (
                            "Inclusive".Equals(i.Item?.GSTType, StringComparison.OrdinalIgnoreCase)
                            || (i.Item?.SalesInclusive == true)));
                    decimal effectiveRate = i.Rate;
                    var grossAmount = effectiveRate * i.Quantity;
                    decimal baseAmount = inclusive ? grossAmount / (1 + i.TaxPercent / 100m) : grossAmount;
                    var discountAmt = baseAmount * (i.DiscountPercent / 100m);
                    var taxableAmount = baseAmount - discountAmt;
                    var tax = Math.Round(taxableAmount * i.TaxPercent / 100m, 2);
                    var amount = Math.Round(taxableAmount + tax, 2);
                    return new { Item = i, IsInclusive = inclusive, Tax = tax, Amount = amount, Rate = effectiveRate, TaxableAmount = Math.Round(taxableAmount, 2) };
                }).ToList();
                var combinedSubtotal = itemTaxData2.Sum(x => x.TaxableAmount);
                var combinedTax = itemTaxData2.Sum(x => x.Tax);
                var combinedTotal = combinedSubtotal + combinedTax;

                return new TableKotDetailDto
                {
                    KotId = k.Id,
                    KotNo = k.KotNo,
                    TableNo = k.TableNo,
                    TableName = !string.IsNullOrEmpty(k.TableNo)
                        ? string.Join(", ", k.TableNo.Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(t => t.Trim())
                            .Select(t => tableNameMapForBills.TryGetValue(t, out var n) ? n : t))
                        : null,
                    Status = k.Status == KotStatus.Billed ? "Pending" : k.Status.ToString(),
                    KotNote = k.KotNote,
                    CustomerId = k.CustomerId,
                    CustomerName = k.CustomerName,
                    OrderTypeId = k.OrderTypeId,
                    OrderTypeName = k.OrderTypeId.HasValue && orderTypeMap.TryGetValue(k.OrderTypeId.Value, out var otName) ? otName : null,
                    WaiterName = !string.IsNullOrEmpty(k.CreatedByUserId) && waiterMap.TryGetValue(k.CreatedByUserId, out var wName) ? wName : null,
                    CreatedAt = k.CreatedAt,
                    MinutesElapsed = (int)(now - k.CreatedAt).TotalMinutes,
                    Subtotal = combinedSubtotal,
                    Tax = combinedTax,
                    Total = combinedTotal,
                    KotType = k.Status == KotStatus.Billed ? "Quick Bill" : "Generate Kot",
                    PaymentStatus = k.PaymentStatus.ToString(),
                    PaymentMethod = k.PaymentMethod,
                    GenerateBillStatus = k.GenerateBillStatus,
                    InvoiceNumber = k.GenerateBillStatus && k.SalesHeader != null ? (k.SalesHeader.InvoiceNumber ?? k.SalesHeader.BillNo) : null,
                    InvoiceStatus = k.InvoiceStatus,
                    MergedKot = mergedKotNos,
                    Items = allItems
                        .GroupBy(i => new { i.ItemId, VariantId = i.VariantId ?? 0, i.DiscountPercent, i.TaxPercent })
                        .Select(g => {
                            var first = g.First();
                            var groupTax = g.Sum(i => itemTaxData2.First(x => x.Item == i).Tax);
                            var groupAmount = g.Sum(i => itemTaxData2.First(x => x.Item == i).Amount);
                            var groupRate = itemTaxData2.First(x => x.Item == first).Rate;
                            return new TableKotItemDto
                        {
                            KotItemId = first.Id,
                            ItemId = g.Key.ItemId,
                            CategoryId = first.Item?.CategoryId,
                            Kotbatch = first.KotBatch,
                            ItemName = first.Item?.ItemName ?? string.Empty,
                            Quantity = g.Sum(i => i.Quantity),
                            Rate = groupRate,
                            DiscountPercent = g.Key.DiscountPercent,
                            TaxPercent = g.Key.TaxPercent,
                            Tax = groupTax,
                            Amount = groupAmount,
                            VariantName = first.VariantName ?? first.Variant?.Name,
                            Note = string.Join("; ", g.Where(i => !string.IsNullOrEmpty(i.Note)).Select(i => i.Note!).Distinct()),
                            Status = first.Status.ToString(),
                            CreatedAt = first.CreatedAt
                        };
                        }).ToList()
                };
            }).ToList();

            return new GeneratedBillsDto
            {
                BranchId = branchId,
                TotalBills = bills.Count,
                Bills = bills
            };
        }

        public async Task<UnbilledKotsDto> GetUnbilledKotsAsync(int branchId, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var activeStatuses = new[] { KotStatus.Pending, KotStatus.InProgress, KotStatus.Completed, KotStatus.Billed };

            var query = _db.KotHeaders
                .Include(k => k.KotItems).ThenInclude(i => i.Item)
                .Include(k => k.KotItems).ThenInclude(i => i.Variant)
                .Include(k => k.SalesHeader)
                .Where(k => k.StoreId == storeId
                    && k.BranchId == branchId
                    && activeStatuses.Contains(k.Status)
                    && !k.MergedIntoKotId.HasValue);

            if (fromDate.HasValue)
                query = query.Where(k => k.CreatedAt >= fromDate.Value.Date);
            if (toDate.HasValue)
                query = query.Where(k => k.CreatedAt < toDate.Value.Date.AddDays(1));

            var kots = await query
                .OrderByDescending(k => k.UpdatedAt)
                .ToListAsync();

            if (kots.Count == 0)
                return new UnbilledKotsDto { BranchId = branchId, TotalKots = 0 };

            // Load secondary merged KOT items for merged primaries
            var mergedPrimaryIdsUnbilled = kots.Where(k => k.InvoiceStatus == "Merged").Select(k => k.Id).ToList();
            var secondaryKotsUnbilled = mergedPrimaryIdsUnbilled.Count > 0
                ? await _db.KotHeaders
                    .Include(k => k.KotItems).ThenInclude(i => i.Item)
                    .Include(k => k.KotItems).ThenInclude(i => i.Variant)
                    .Where(k => k.MergedIntoKotId.HasValue && mergedPrimaryIdsUnbilled.Contains(k.MergedIntoKotId.Value))
                    .ToListAsync()
                : new List<KotHeader>();
            var secByPrimaryUnbilled = secondaryKotsUnbilled.GroupBy(k => k.MergedIntoKotId!.Value)
                .ToDictionary(g => g.Key, g => g.ToList());

            var orderTypeIds = kots.Where(k => k.OrderTypeId.HasValue).Select(k => k.OrderTypeId!.Value).Distinct().ToList();
            var orderTypeMap = await _db.Set<BillingManagementSystem.Domain.Models.OrderType>()
                .Where(o => orderTypeIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o.Name);

            var waiterIds = kots.Where(k => !string.IsNullOrEmpty(k.CreatedByUserId)).Select(k => k.CreatedByUserId!).Distinct().ToList();
            var waiterMap = await _db.Users
                .Where(u => waiterIds.Contains(u.Id))
                .ToDictionaryAsync(u => u.Id, u => u.FullName ?? u.UserName ?? string.Empty);

            var tableNoValues = kots
                .Where(k => !string.IsNullOrEmpty(k.TableNo))
                .SelectMany(k => k.TableNo!.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(t => t.Trim()))
                .Distinct().ToList();
            var tableNameMap = await _db.BranchTables
                .Where(t => t.BranchId == branchId && tableNoValues.Contains(t.TableNo))
                .ToDictionaryAsync(t => t.TableNo, t => t.TableName);

            // Load order type price overrides for unbilled KOTs
            var allOrderTypeIds3 = kots.Where(k => k.OrderTypeId.HasValue).Select(k => k.OrderTypeId!.Value).Distinct().ToList();
            var allItemIds3 = kots.SelectMany(k => k.KotItems.Select(i => i.ItemId)).Distinct().ToList();
            var orderTypePriceMap3 = allOrderTypeIds3.Count > 0
                ? await _db.ItemOrderTypePrices
                    .Where(p => p.VariantId == null && allOrderTypeIds3.Contains(p.OrderTypeId) && allItemIds3.Contains(p.ItemId) && p.BranchId == branchId)
                    .ToDictionaryAsync(p => (p.ItemId, p.OrderTypeId), p => p)
                : new Dictionary<(int, int), Domain.Models.ItemOrderTypePrice>();

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var kotList = kots.Select(k =>
            {
                var allItems = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).ToList();
                List<string>? mergedKotNos = null;

                if (k.InvoiceStatus == "Merged" && secByPrimaryUnbilled.TryGetValue(k.Id, out var secKots))
                {
                    mergedKotNos = new List<string> { k.KotNo };
                    foreach (var sec in secKots)
                    {
                        allItems.AddRange(sec.KotItems.Where(i => i.Status != KotItemStatus.Cancelled));
                        mergedKotNos.Add(sec.KotNo);
                    }
                }

                var itemTaxData3 = allItems.Select(i => {
                    // Check for order type price override
                    decimal? overrideRate = null;
                    if (k.OrderTypeId.HasValue && orderTypePriceMap3.TryGetValue((i.ItemId, k.OrderTypeId.Value), out var otPrice))
                        overrideRate = otPrice.SalesRate;

                    var inclusive = "Inclusive".Equals(i.GstType, StringComparison.OrdinalIgnoreCase)
                        || (string.IsNullOrEmpty(i.GstType) && (
                            "Inclusive".Equals(i.Item?.GSTType, StringComparison.OrdinalIgnoreCase)
                            || (i.Item?.SalesInclusive == true)));
                    var effectiveRate = i.Rate;
                    var grossAmount = effectiveRate * i.Quantity;
                    decimal baseAmount = inclusive ? grossAmount / (1 + i.TaxPercent / 100m) : grossAmount;
                    var discountAmt = baseAmount * (i.DiscountPercent / 100m);
                    var taxableAmount = baseAmount - discountAmt;
                    var tax = Math.Round(taxableAmount * i.TaxPercent / 100m, 2);
                    var amount = Math.Round(taxableAmount + tax, 2);
                    return new { Item = i, IsInclusive = inclusive, Tax = tax, Amount = amount, Rate = effectiveRate, TaxableAmount = Math.Round(taxableAmount, 2) };
                }).ToList();
                var combinedSubtotal = itemTaxData3.Sum(x => x.TaxableAmount);
                var combinedTax = itemTaxData3.Sum(x => x.Tax);
                var combinedTotal = combinedSubtotal + combinedTax;

                return new TableKotDetailDto
                {
                    KotId = k.Id,
                    KotNo = k.KotNo,
                    TableNo = k.TableNo,
                    TableName = !string.IsNullOrEmpty(k.TableNo)
                        ? string.Join(", ", k.TableNo.Split(',', StringSplitOptions.RemoveEmptyEntries)
                            .Select(t => t.Trim())
                            .Select(t => tableNameMap.TryGetValue(t, out var n) ? n : t))
                        : null,
                    Status = k.Status.ToString(),
                    KotNote = k.KotNote,
                    CustomerId = k.CustomerId,
                    CustomerName = k.CustomerName,
                    OrderTypeId = k.OrderTypeId,
                    OrderTypeName = k.OrderTypeId.HasValue && orderTypeMap.TryGetValue(k.OrderTypeId.Value, out var otName) ? otName : null,
                    WaiterName = !string.IsNullOrEmpty(k.CreatedByUserId) && waiterMap.TryGetValue(k.CreatedByUserId, out var wName) ? wName : null,
                    CreatedAt = k.CreatedAt,
                    MinutesElapsed = (int)(now - k.CreatedAt).TotalMinutes,
                    Subtotal = combinedSubtotal,
                    Tax = combinedTax,
                    Total = combinedTotal,
                    KotType = "Generate Kot",
                    PaymentStatus = k.PaymentStatus.ToString(),
                    PaymentMethod = k.PaymentMethod,
                    GenerateBillStatus = k.GenerateBillStatus,
                    InvoiceNumber = k.GenerateBillStatus && k.SalesHeader != null ? (k.SalesHeader.InvoiceNumber ?? k.SalesHeader.BillNo) : null,
                    InvoiceStatus = k.InvoiceStatus,
                    MergedKot = mergedKotNos,
                    Items = allItems.Select(i => {
                        var td = itemTaxData3.First(x => x.Item == i);
                        return new TableKotItemDto
                    {
                        KotItemId = i.Id,
                        ItemId = i.ItemId,
                        CategoryId = i.Item?.CategoryId,
                        Kotbatch = i.KotBatch,
                        ItemName = i.Item?.ItemName ?? string.Empty,
                        Quantity = i.Quantity,
                        Rate = td.Rate,
                        DiscountPercent = i.DiscountPercent,
                        TaxPercent = i.TaxPercent,
                        Tax = td.Tax,
                        Amount = td.Amount,
                        VariantName = i.VariantName ?? i.Variant?.Name,
                        Note = i.Note,
                        Status = i.Status.ToString(),
                        CreatedAt = i.CreatedAt
                    };
                    }).ToList()
                };
            }).ToList();

            return new UnbilledKotsDto
            {
                BranchId = branchId,
                TotalKots = kotList.Count,
                Kots = kotList
            };
        }

        /// <summary>
        /// Updates a KOT item status (Pending → Served).
        /// If all items in the KOT are Served, the KOT is auto-marked as Completed.
        /// </summary>
        public async Task<KotItemStatusResultDto> UpdateKotItemStatusAsync(int kotItemId, string status)
        {
            if (!Enum.TryParse<KotItemStatus>(status, ignoreCase: true, out var parsedStatus))
                return FailItem($"Invalid status '{status}'. Allowed values: Pending, Served.");

            var kotItem = await _db.KotItems
                .Include(i => i.KotHeader)
                .FirstOrDefaultAsync(i => i.Id == kotItemId);

            if (kotItem == null)
                return FailItem($"KOT item {kotItemId} not found.");

            if (kotItem.KotHeader.Status == KotStatus.Billed || kotItem.KotHeader.Status == KotStatus.Cancelled)
                return FailItem($"Cannot update item status. KOT is already {kotItem.KotHeader.Status}.");

            kotItem.Status = parsedStatus;
            kotItem.KotHeader.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Check if all items in this KOT are now Served
            var allItems = await _db.KotItems
                .Where(i => i.KotHeaderId == kotItem.KotHeaderId)
                .ToListAsync();

            bool allServed = allItems.All(i => i.Status == KotItemStatus.Served);

            if (allServed && kotItem.KotHeader.Status != KotStatus.Completed)
                kotItem.KotHeader.Status = KotStatus.Completed;

            await _db.SaveChangesAsync();

            string kotStatus = kotItem.KotHeader.Status.ToString();
            string message = allServed
                ? $"All items served. KOT {kotItem.KotHeader.KotNo} marked as Completed."
                : $"Item status updated to {parsedStatus}.";

            return new KotItemStatusResultDto
            {
                Success = true,
                Message = message,
                KotItemId = kotItemId,
                KotId = kotItem.KotHeaderId,
                KotNo = kotItem.KotHeader.KotNo,
                KotStatus = kotStatus,
                AllItemsServed = allServed
            };
        }

        public async Task<KotStatusResultDto> UpdateKotStatusAsync(int kotId, string status, List<string>? kotBatch = null)
        {
            if (!Enum.TryParse<KotStatus>(status, true, out var parsedStatus))
                return new KotStatusResultDto { Success = false, Message = $"Invalid status: {status}. Allowed: Pending, InProgress, Completed, Cancelled" };

            var storeId = _tenantService.GetCurrentStoreId();

            var kot = await _db.KotHeaders
                .FirstOrDefaultAsync(k => k.StoreId == storeId && k.Id == kotId);

            if (kot == null)
                return new KotStatusResultDto { Success = false, Message = $"KOT with ID {kotId} not found." };

            // Business rules
            if (kot.Status == KotStatus.Cancelled)
                return new KotStatusResultDto { Success = false, Message = "Cannot update a cancelled KOT." };

            if (kot.Status == KotStatus.Billed)
                return new KotStatusResultDto { Success = false, Message = "Cannot update a billed KOT." };

            bool hasBatchFilter = kotBatch != null && kotBatch.Count > 0;

            kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            if (hasBatchFilter && parsedStatus == KotStatus.Completed)
            {
                // Mark only the specified batch items as Served
                var batchItems = await _db.KotItems
                    .Where(i => i.KotHeaderId == kotId
                             && i.Status != KotItemStatus.Cancelled
                             && i.KotBatch != null && kotBatch!.Contains(i.KotBatch))
                    .ToListAsync();

                foreach (var item in batchItems)
                    item.Status = KotItemStatus.Served;

                // Auto-determine KOT header status: Completed only if ALL non-cancelled items are Served
                var allItems = await _db.KotItems
                    .Where(i => i.KotHeaderId == kotId && i.Status != KotItemStatus.Cancelled)
                    .ToListAsync();

                kot.Status = allItems.All(i => i.Status == KotItemStatus.Served)
                    ? KotStatus.Completed
                    : KotStatus.Pending;
            }
            else
            {
                if (kot.Status == KotStatus.Completed && parsedStatus != KotStatus.Completed)
                    return new KotStatusResultDto { Success = false, Message = "Cannot change status of a completed KOT." };

                if (parsedStatus == KotStatus.Cancelled && kot.Status == KotStatus.Completed)
                    return new KotStatusResultDto { Success = false, Message = "Cannot cancel a completed KOT." };

                kot.Status = parsedStatus;

                if (parsedStatus == KotStatus.Cancelled)
                {
                    if (kot.GenerateBillStatus && kot.SalesHeaderId.HasValue)
                    {
                        var draftSale = await _db.SalesHeaders
                            .Include(s => s.SalesItems)
                            .FirstOrDefaultAsync(s => s.Id == kot.SalesHeaderId.Value && s.PaymentStatus == PaymentStatus.Unpaid);
                        if (draftSale != null)
                        {
                            _db.SalesItems.RemoveRange(draftSale.SalesItems);
                            _db.SalesHeaders.Remove(draftSale);
                        }
                    }
                    kot.GenerateBillStatus = false;
                    kot.SalesHeaderId = null;

                    if (kot.GuestCheckInId.HasValue && kot.Total > 0)
                    {
                        var checkIn = await _db.GuestCheckIns.FindAsync(kot.GuestCheckInId.Value);
                        if (checkIn != null)
                        {
                            checkIn.BalanceAmount -= kot.Total;
                            checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                        }
                    }
                }

                // When explicitly completing without a batch filter, mark all non-cancelled items as Served
                if (parsedStatus == KotStatus.Completed)
                {
                    var allItems = await _db.KotItems
                        .Where(i => i.KotHeaderId == kotId && i.Status != KotItemStatus.Cancelled)
                        .ToListAsync();

                    foreach (var item in allItems)
                        item.Status = KotItemStatus.Served;
                }
            }

            await _db.SaveChangesAsync();

            string batchInfo = hasBatchFilter ? $" (batches: {string.Join(", ", kotBatch!)})" : string.Empty;

            return new KotStatusResultDto
            {
                Success = true,
                Message = $"KOT {kot.KotNo} status updated to {kot.Status}{batchInfo}.",
                KotId = kot.Id,
                KotNo = kot.KotNo,
                Status = kot.Status.ToString()
            };
        }

        public async Task<TakeawayStatusResultDto> UpdateTakeawayStatusAsync(int kotId, string takeawayStatus)
        {
            var allowed = new[] { "Pending", "Completed" };
            if (!allowed.Contains(takeawayStatus, StringComparer.OrdinalIgnoreCase))
                return new TakeawayStatusResultDto { Success = false, Message = $"Invalid takeaway status: {takeawayStatus}. Allowed: Pending, Completed" };

            var storeId = _tenantService.GetCurrentStoreId();

            var kot = await _db.KotHeaders
                .FirstOrDefaultAsync(k => k.StoreId == storeId && k.Id == kotId);

            if (kot == null)
                return new TakeawayStatusResultDto { Success = false, Message = $"KOT with ID {kotId} not found." };

            if (kot.TakeawayStatus == "Completed")
                return new TakeawayStatusResultDto { Success = false, Message = "Takeaway is already completed." };

            kot.TakeawayStatus = takeawayStatus;
            kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // When marking takeaway as Completed, set all non-cancelled items to Served
            if (string.Equals(takeawayStatus, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                var kotItems = await _db.KotItems
                    .Where(i => i.KotHeaderId == kotId && i.Status != KotItemStatus.Cancelled)
                    .ToListAsync();

                foreach (var item in kotItems)
                {
                    item.Status = KotItemStatus.Served;
                }
            }

            await _db.SaveChangesAsync();

            return new TakeawayStatusResultDto
            {
                Success = true,
                Message = $"KOT {kot.KotNo} takeaway status updated to {takeawayStatus}.",
                KotId = kot.Id,
                KotNo = kot.KotNo,
                TakeawayStatus = kot.TakeawayStatus
            };
        }

        public async Task<DeliveryStatusResultDto> UpdateDeliveryStatusAsync(int kotId, string deliveryStatus)
        {
            var allowed = new[] { "Pending", "Completed" };
            if (!allowed.Contains(deliveryStatus, StringComparer.OrdinalIgnoreCase))
                return new DeliveryStatusResultDto { Success = false, Message = $"Invalid delivery status: {deliveryStatus}. Allowed: Pending, Completed" };

            var storeId = _tenantService.GetCurrentStoreId();

            var kot = await _db.KotHeaders
                .FirstOrDefaultAsync(k => k.StoreId == storeId && k.Id == kotId);

            if (kot == null)
                return new DeliveryStatusResultDto { Success = false, Message = $"KOT with ID {kotId} not found." };

            if (kot.TakeawayStatus == "Completed")
                return new DeliveryStatusResultDto { Success = false, Message = "Delivery is already completed." };

            kot.TakeawayStatus = deliveryStatus;
            kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            if (string.Equals(deliveryStatus, "Completed", StringComparison.OrdinalIgnoreCase))
            {
                var kotItems = await _db.KotItems
                    .Where(i => i.KotHeaderId == kotId && i.Status != KotItemStatus.Cancelled)
                    .ToListAsync();

                foreach (var item in kotItems)
                {
                    item.Status = KotItemStatus.Served;
                }
            }

            await _db.SaveChangesAsync();

            return new DeliveryStatusResultDto
            {
                Success = true,
                Message = $"KOT {kot.KotNo} delivery status updated to {deliveryStatus}.",
                KotId = kot.Id,
                KotNo = kot.KotNo,
                DeliveryStatus = kot.TakeawayStatus
            };
        }

        public async Task<ChangeKotTableResultDto> ChangeTableAsync(int kotId, ChangeKotTableDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var kot = await _db.KotHeaders
                .FirstOrDefaultAsync(k => k.StoreId == storeId && k.Id == kotId);

            if (kot == null)
                return new ChangeKotTableResultDto { Success = false, Message = $"KOT with ID {kotId} not found." };

            if (kot.Status == KotStatus.Billed || kot.Status == KotStatus.Cancelled)
                return new ChangeKotTableResultDto { Success = false, Message = $"Cannot change table for a KOT with status '{kot.Status}'." };

            if (kot.PaymentStatus == Domain.Enums.PaymentStatus.Paid)
                return new ChangeKotTableResultDto { Success = false, Message = "Cannot change table for a paid KOT." };

            var oldTableNo = kot.TableNo;
            var newTableNo = string.Join(",", dto.NewTableNo.Select(t => t.Trim()).Where(t => !string.IsNullOrEmpty(t)));

            kot.TableNo = newTableNo;
            kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // If this KOT has merged KOTs, update their TableNo as well
            var mergedKots = await _db.KotHeaders
                .Where(k => k.MergedIntoKotId == kotId && k.StoreId == storeId)
                .ToListAsync();
            foreach (var merged in mergedKots)
            {
                merged.TableNo = newTableNo;
                merged.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }

            await _db.SaveChangesAsync();

            return new ChangeKotTableResultDto
            {
                Success = true,
                Message = $"KOT {kot.KotNo} moved from table {oldTableNo ?? "none"} to {newTableNo}.",
                KotId = kot.Id,
                KotNo = kot.KotNo,
                OldTableNo = oldTableNo,
                NewTableNo = newTableNo
            };
        }

        /// <summary>
        /// Add new items to an existing KOT (must be Pending or Completed, not Billed/Cancelled).
        /// Recalculates subtotal, tax, and total.
        /// </summary>
        public async Task<KotResultDto> AddItemsToKotAsync(int kotId, AddKotItemsDto dto)
        {
            using var transaction = await _db.Database.BeginTransactionAsync();
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();

                var kot = await _db.KotHeaders
                    .Include(k => k.KotItems)
                    .Where(k => k.Id == kotId && k.StoreId == storeId)
                    .FirstOrDefaultAsync();

                if (kot == null)
                    return Fail($"KOT with ID {kotId} not found.");

                if (kot.Status == KotStatus.Billed || kot.Status == KotStatus.Cancelled)
                    return Fail($"Cannot add items to a KOT with status '{kot.Status}'.");

                if (dto.Items == null || dto.Items.Count == 0)
                    return Fail("At least one item is required.");

                // Determine the next batch number
                int lastBatchNum = kot.KotItems
                    .Where(i => i.KotBatch != null && i.KotBatch.StartsWith($"{kot.KotNo}-"))
                    .Select(i => int.TryParse(i.KotBatch!.Split('-').Last(), out var n) ? n : 0)
                    .DefaultIfEmpty(0)
                    .Max();
                string newBatch = $"{kot.KotNo}-{lastBatchNum + 1}";

                // Load Item entities for SalesInclusive fallback
                var addItemIds = dto.Items.Select(i => i.ItemId).Distinct().ToList();
                var addDbItemMap = await _db.Items.Where(i => addItemIds.Contains(i.Id)).ToDictionaryAsync(i => i.Id);

                var newItems = dto.Items.Select(item => {
                    var dbItem = addDbItemMap.GetValueOrDefault(item.ItemId);
                    var effectiveRate = (item.VariantId.HasValue && item.VariantId.Value > 0)
                        ? item.Rate
                        : (dbItem?.SalesRate ?? item.Rate);
                    var isInclusive = "Inclusive".Equals(item.GstType, StringComparison.OrdinalIgnoreCase)
                        || (string.IsNullOrEmpty(item.GstType) && (
                            "Inclusive".Equals(dbItem?.GSTType, StringComparison.OrdinalIgnoreCase)
                            || (dbItem?.SalesInclusive == true)));
                    var resolvedGstType = isInclusive ? "Inclusive" : "Exclusive";
                    var grossAmount = effectiveRate * item.Quantity;
                    decimal baseAmount = isInclusive ? grossAmount / (1 + item.Tax / 100m) : grossAmount;
                    var discountAmount = baseAmount * ((item.DiscountPercent ?? 0m) / 100m);
                    var taxableAmount = baseAmount - discountAmount;
                    var tax = Math.Round(taxableAmount * item.Tax / 100m, 2);
                    var amount = Math.Round(taxableAmount + tax, 2);
                    return new KotItem
                {
                    KotHeaderId = kotId,
                    ItemId = item.ItemId,
                    Quantity = item.Quantity,
                    Rate = effectiveRate,
                    DiscountPercent = item.DiscountPercent ?? 0m,
                    TaxPercent = item.Tax,
                    Tax = tax,
                    Amount = amount,
                    GstType = resolvedGstType,
                    VariantId = item.VariantId.HasValue && item.VariantId.Value > 0 ? item.VariantId : null,
                    Multiplier = item.Multiplier ?? 1m,
                    Note = item.Note,
                    KotBatch = newBatch,
                    Status = kot.GenerateBillStatus ? KotItemStatus.Served : KotItemStatus.Pending,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                }).ToList();

                _db.KotItems.AddRange(newItems);

                // Update KOT note if provided
                if (!string.IsNullOrWhiteSpace(dto.KotNote))
                    kot.KotNote = dto.KotNote;

                // Re-open KOT if it was Completed so kitchen sees the new items
                if (kot.Status == KotStatus.Completed)
                    kot.Status = KotStatus.Pending;

                // Recalculate totals from all items (EF fixup already added newItems to kot.KotItems)
                var previousTotal = kot.Total;
                kot.Subtotal = kot.KotItems.Sum(i => i.Amount);
                kot.Tax = kot.KotItems.Sum(i => i.Tax);
                kot.Total = kot.Subtotal + kot.Tax;
                kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                await _db.SaveChangesAsync();

                if (kot.GuestCheckInId.HasValue)
                {
                    var addedAmount = kot.Total - previousTotal;
                    if (addedAmount > 0)
                    {
                        var checkIn = await _db.GuestCheckIns.FindAsync(kot.GuestCheckInId.Value);
                        if (checkIn != null && checkIn.Status == CheckInStatus.CheckedIn)
                        {
                            checkIn.BalanceAmount += addedAmount;
                            checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                            await _db.SaveChangesAsync();
                        }
                    }
                }

                await transaction.CommitAsync();

                return new KotResultDto
                {
                    Success = true,
                    Message = $"{newItems.Count} item(s) added to {kot.KotNo} successfully.",
                    KotId = kot.Id,
                    KotNo = kot.KotNo,
                    Total = kot.Total
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return Fail(ex.Message);
            }
        }

        /// <summary>
        /// Cancel a KOT item partially or fully.
        /// Partial: reduces quantity by cancelQuantity, recalculates amount and KOT totals.
        /// Full (cancelQuantity >= item quantity): marks item as Cancelled (status = Cancelled, quantity zeroed).
        /// </summary>
        public async Task<CancelKotItemResultDto> CancelKotItemAsync(int kotItemId, CancelKotItemDto dto)
        {
            if (dto.CancelQuantity <= 0)
                return new CancelKotItemResultDto { Success = false, Message = "CancelQuantity must be greater than 0." };

            var kotItem = await _db.KotItems
                .Include(i => i.KotHeader)
                .Include(i => i.Item)
                .FirstOrDefaultAsync(i => i.Id == kotItemId);

            if (kotItem == null)
                return new CancelKotItemResultDto { Success = false, Message = $"KOT item {kotItemId} not found." };

            var kot = kotItem.KotHeader;

            if (kot.Status == KotStatus.Billed)
                return new CancelKotItemResultDto { Success = false, Message = "Cannot cancel items on a billed KOT." };

            if (kot.Status == KotStatus.Cancelled)
                return new CancelKotItemResultDto { Success = false, Message = "Cannot cancel items on a cancelled KOT." };

            if (kotItem.Status == KotItemStatus.Cancelled)
                return new CancelKotItemResultDto { Success = false, Message = "This item is already cancelled." };

            if (dto.CancelQuantity > kotItem.Quantity)
                return new CancelKotItemResultDto { Success = false, Message = $"Cancel quantity ({dto.CancelQuantity}) exceeds item quantity ({kotItem.Quantity})." };

            bool fullCancel = dto.CancelQuantity >= kotItem.Quantity;

            if (fullCancel)
            {
                // Full cancel — mark as cancelled, zero out
                kotItem.CancelledQuantity = kotItem.Quantity;
                kotItem.CancelReason = dto.Reason;
                kotItem.Quantity = 0;
                kotItem.Amount = 0;
                kotItem.Tax = 0;
                kotItem.Status = KotItemStatus.Cancelled;
            }
            else
            {
                // Partial cancel — reduce quantity and recalculate amount
                kotItem.CancelledQuantity += dto.CancelQuantity;
                kotItem.CancelReason = dto.Reason;
                kotItem.Quantity -= dto.CancelQuantity;

                var discounted = kotItem.Rate * kotItem.Quantity * (1 - kotItem.DiscountPercent / 100m);
                kotItem.Amount = discounted;
                kotItem.Tax = discounted * kotItem.TaxPercent / 100m;
            }

            // Recalculate KOT totals from all non-cancelled items
            var previousTotal = kot.Total;
            var allItems = await _db.KotItems
                .Where(i => i.KotHeaderId == kot.Id)
                .ToListAsync();

            kot.Subtotal = allItems.Where(i => i.Status != KotItemStatus.Cancelled).Sum(i => i.Amount);
            kot.Tax = allItems.Where(i => i.Status != KotItemStatus.Cancelled).Sum(i =>
            {
                var discounted = i.Rate * i.Quantity * (1 - i.DiscountPercent / 100m);
                return discounted * i.TaxPercent / 100m;
            });
            kot.Total = kot.Subtotal + kot.Tax;
            kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // If all items are cancelled, cancel the entire KOT
            if (allItems.All(i => i.Status == KotItemStatus.Cancelled))
            {
                kot.Status = KotStatus.Cancelled;

                if (kot.GenerateBillStatus && kot.SalesHeaderId.HasValue)
                {
                    var draftSale = await _db.SalesHeaders
                        .Include(s => s.SalesItems)
                        .FirstOrDefaultAsync(s => s.Id == kot.SalesHeaderId.Value && s.PaymentStatus == PaymentStatus.Unpaid);
                    if (draftSale != null)
                    {
                        _db.SalesItems.RemoveRange(draftSale.SalesItems);
                        _db.SalesHeaders.Remove(draftSale);
                    }
                }
                kot.GenerateBillStatus = false;
                kot.SalesHeaderId = null;
            }
            // If all remaining (non-cancelled) items are Served, mark KOT as Completed
            else if (allItems.Where(i => i.Status != KotItemStatus.Cancelled).All(i => i.Status == KotItemStatus.Served))
            {
                kot.Status = KotStatus.Completed;
            }

            var cancelledAmount = dto.CancelQuantity * kotItem.Rate;
            _db.CancellationLogs.Add(new CancellationLog
            {
                StoreId = kot.StoreId,
                BranchId = kot.BranchId,
                Type = "KotItemCancel",
                KotNo = kot.KotNo,
                ItemName = kotItem.Item?.ItemName,
                CancelQuantity = dto.CancelQuantity,
                Amount = cancelledAmount,
                Reason = dto.Reason,
                CancelledByUserId = _tenantService.GetCurrentUserId(),
                CancelledAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            });

            await _db.SaveChangesAsync();

            if (kot.GuestCheckInId.HasValue)
            {
                var reducedAmount = previousTotal - kot.Total;
                if (reducedAmount > 0)
                {
                    var checkIn = await _db.GuestCheckIns.FindAsync(kot.GuestCheckInId.Value);
                    if (checkIn != null)
                    {
                        checkIn.BalanceAmount -= reducedAmount;
                        checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                        await _db.SaveChangesAsync();
                    }
                }
            }

            return new CancelKotItemResultDto
            {
                Success = true,
                Message = fullCancel
                    ? $"Item fully cancelled from {kot.KotNo}."
                    : $"Cancelled {dto.CancelQuantity} qty from item. Remaining: {kotItem.Quantity}.",
                KotItemId = kotItemId,
                KotId = kot.Id,
                KotNo = kot.KotNo,
                RemainingQuantity = kotItem.Quantity,
                CancelledQuantity = kotItem.CancelledQuantity,
                ItemRemoved = fullCancel,
                KotSubtotal = kot.Subtotal,
                KotTax = kot.Tax,
                KotTotal = kot.Total
            };
        }

        /// <summary>
        /// Permanently delete a KOT and all its items. Only allowed if the KOT is not Billed or linked to a sale.
        /// </summary>
        public async Task<KotStatusResultDto> DeleteKotAsync(int kotId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var kot = await _db.KotHeaders
                .Include(k => k.KotItems)
                .FirstOrDefaultAsync(k => k.Id == kotId && k.StoreId == storeId);

            if (kot == null)
                return new KotStatusResultDto { Success = false, Message = $"KOT with ID {kotId} not found." };

            if (kot.Status == KotStatus.Billed)
                return new KotStatusResultDto { Success = false, Message = "Cannot delete a billed KOT." };

            if (kot.SalesHeaderId.HasValue)
                return new KotStatusResultDto { Success = false, Message = "Cannot delete a KOT linked to a sale." };

            var kotNo = kot.KotNo;
            var kotTotal = kot.Total;
            var guestCheckInId = kot.GuestCheckInId;

            _db.CancellationLogs.Add(new CancellationLog
            {
                StoreId = kot.StoreId,
                BranchId = kot.BranchId,
                Type = "KotDelete",
                KotNo = kotNo,
                Amount = kotTotal,
                CancelledByUserId = _tenantService.GetCurrentUserId(),
                CancelledAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            });

            _db.KotItems.RemoveRange(kot.KotItems);
            _db.KotHeaders.Remove(kot);
            await _db.SaveChangesAsync();

            if (guestCheckInId.HasValue && kotTotal > 0)
            {
                var checkIn = await _db.GuestCheckIns.FindAsync(guestCheckInId.Value);
                if (checkIn != null)
                {
                    checkIn.BalanceAmount -= kotTotal;
                    checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                    await _db.SaveChangesAsync();
                }
            }

            return new KotStatusResultDto
            {
                Success = true,
                Message = $"KOT {kotNo} and all its items have been permanently deleted.",
                KotId = kotId,
                KotNo = kotNo,
                Status = "Deleted"
            };
        }

        /// <summary>
        /// Merge multiple KOTs into one. The first KOT in the list becomes the primary.
        /// Secondary KOTs are logically merged (MergedIntoKotId set to primary).
        /// The primary KOT's InvoiceStatus becomes "Merged".
        /// </summary>
        public async Task<MergeKotsResultDto> MergeKotsAsync(MergeKotsDto dto)
        {
            if (dto.KotIds == null || dto.KotIds.Count < 2)
                return new MergeKotsResultDto { Success = false, Message = "At least 2 KOT IDs are required for merging." };

            var storeId = _tenantService.GetCurrentStoreId();

            var kots = await _db.KotHeaders
                .Include(k => k.KotItems)
                .Where(k => k.StoreId == storeId && dto.KotIds.Contains(k.Id))
                .ToListAsync();

            if (kots.Count != dto.KotIds.Count)
                return new MergeKotsResultDto { Success = false, Message = "One or more KOTs not found." };

            foreach (var kot in kots)
            {
                if (kot.Status == KotStatus.Billed)
                    return new MergeKotsResultDto { Success = false, Message = $"KOT {kot.KotNo} is already billed and cannot be merged." };
                if (kot.Status == KotStatus.Cancelled)
                    return new MergeKotsResultDto { Success = false, Message = $"KOT {kot.KotNo} is cancelled and cannot be merged." };
                if (kot.PaymentStatus == PaymentStatus.Paid)
                    return new MergeKotsResultDto { Success = false, Message = $"KOT {kot.KotNo} is already paid and cannot be merged." };
                if (kot.MergedIntoKotId.HasValue)
                    return new MergeKotsResultDto { Success = false, Message = $"KOT {kot.KotNo} is already merged into another KOT." };
                if (kot.InvoiceStatus == "Merged")
                    return new MergeKotsResultDto { Success = false, Message = $"KOT {kot.KotNo} is already a merged KOT. Unmerge it first." };
            }

            // Order by the input list order; first becomes primary
            var orderedKots = dto.KotIds.Select(id => kots.First(k => k.Id == id)).ToList();
            var primaryKot = orderedKots[0];
            var secondaryKots = orderedKots.Skip(1).ToList();

            var allKotNos = orderedKots.Select(k => k.KotNo).ToList();

            // Mark secondary KOTs
            foreach (var secondaryKot in secondaryKots)
            {
                secondaryKot.MergedIntoKotId = primaryKot.Id;
                secondaryKot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }

            // Mark primary KOT as merged
            primaryKot.InvoiceStatus = "Merged";
            primaryKot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Recalculate primary KOT totals (sum of all merged KOTs)
            var allActiveItems = orderedKots
                .SelectMany(k => k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled))
                .ToList();

            primaryKot.Subtotal = allActiveItems.Sum(i => i.Rate * i.Quantity);
            primaryKot.Tax = allActiveItems.Sum(i => i.Tax);
            primaryKot.Total = allActiveItems.Sum(i => i.Amount);

            await _db.SaveChangesAsync();

            return new MergeKotsResultDto
            {
                Success = true,
                Message = $"KOTs merged successfully into {primaryKot.KotNo}.",
                PrimaryKotId = primaryKot.Id,
                PrimaryKotNo = primaryKot.KotNo,
                MergedKotNos = allKotNos
            };
        }

        /// <summary>
        /// Unmerge a previously merged KOT. Restores all secondary KOTs to individual status.
        /// </summary>
        public async Task<MergeKotsResultDto> UnmergeKotsAsync(int kotId)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var primaryKot = await _db.KotHeaders
                .Include(k => k.KotItems)
                .FirstOrDefaultAsync(k => k.Id == kotId && k.StoreId == storeId);

            if (primaryKot == null)
                return new MergeKotsResultDto { Success = false, Message = "KOT not found." };

            if (primaryKot.InvoiceStatus != "Merged")
                return new MergeKotsResultDto { Success = false, Message = "This KOT is not a merged KOT." };

            if (primaryKot.PaymentStatus == PaymentStatus.Paid)
                return new MergeKotsResultDto { Success = false, Message = "Cannot unmerge a paid KOT." };

            // Find all secondary KOTs merged into this primary
            var secondaryKots = await _db.KotHeaders
                .Include(k => k.KotItems)
                .Where(k => k.MergedIntoKotId == primaryKot.Id && k.StoreId == storeId)
                .ToListAsync();

            var allKotNos = new List<string> { primaryKot.KotNo };
            allKotNos.AddRange(secondaryKots.Select(k => k.KotNo));

            // Restore secondary KOTs
            foreach (var secondaryKot in secondaryKots)
            {
                secondaryKot.MergedIntoKotId = null;
                secondaryKot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                // Recalculate secondary KOT totals from its own items
                var secActiveItems = secondaryKot.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).ToList();
                secondaryKot.Subtotal = secActiveItems.Sum(i => i.Rate * i.Quantity);
                secondaryKot.Tax = secActiveItems.Sum(i => i.Tax);
                secondaryKot.Total = secActiveItems.Sum(i => i.Amount);
            }

            // Restore primary KOT
            primaryKot.InvoiceStatus = "individual";
            primaryKot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Recalculate primary KOT totals from its own items only
            var primaryActiveItems = primaryKot.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).ToList();
            primaryKot.Subtotal = primaryActiveItems.Sum(i => i.Rate * i.Quantity);
            primaryKot.Tax = primaryActiveItems.Sum(i => i.Tax);
            primaryKot.Total = primaryActiveItems.Sum(i => i.Amount);

            await _db.SaveChangesAsync();

            return new MergeKotsResultDto
            {
                Success = true,
                Message = $"KOT {primaryKot.KotNo} has been unmerged. {secondaryKots.Count} KOTs restored.",
                PrimaryKotId = primaryKot.Id,
                PrimaryKotNo = primaryKot.KotNo,
                MergedKotNos = allKotNos
            };
        }

        private static KotItemStatusResultDto FailItem(string message) => new() { Success = false, Message = message };

        private static KotResultDto Fail(string message) => new() { Success = false, Message = message };

        /// <summary>
        /// Settle KOT bill(s) — cash counter settles generated bills.
        /// Supports removing items (food issues), recalculates totals, processes payment via PosService,
        /// and returns full details (KOTs, billed items, removed items, payment info).
        /// </summary>
        public async Task<KotSettleResultDto> SettleBillAsync(KotSettleBillDto dto)
        {
            if (dto.KotIds == null || dto.KotIds.Count == 0)
                return FailSettle("At least one KotId is required.");

            if (string.IsNullOrWhiteSpace(dto.PaymentMethod))
                return FailSettle("PaymentMethod is required.");

            // Default BillDates to current IST time if not provided (DateTime default = 0001-01-01)
            if (dto.BillDates == default)
                dto.BillDates = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var storeId = _tenantService.GetCurrentStoreId();
            int? branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

            // 1. Load all requested KOTs with items and related data
            var kots = await _db.KotHeaders
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Item)
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Variant)
                .Where(k => k.StoreId == storeId
                    && dto.KotIds.Contains(k.Id))
                .ToListAsync();

            if (kots.Count == 0)
                return FailSettle("No KOTs found for the given IDs.");

            if (kots.Count != dto.KotIds.Count)
            {
                var foundIds = kots.Select(k => k.Id).ToList();
                var missingIds = dto.KotIds.Except(foundIds).ToList();
                return FailSettle($"KOT(s) not found: {string.Join(", ", missingIds)}");
            }

            // 2. Validate all KOTs are eligible for settlement
            foreach (var kot in kots)
            {
                if (kot.Status == KotStatus.Billed && kot.PaymentStatus == PaymentStatus.Paid)
                    return FailSettle($"KOT {kot.KotNo} is already billed and paid.");

                if (kot.Status == KotStatus.Cancelled)
                    return FailSettle($"KOT {kot.KotNo} is cancelled and cannot be settled.");

                if (kot.PaymentStatus == PaymentStatus.Paid)
                    return FailSettle($"KOT {kot.KotNo} is already paid.");
            }

            // 3. Process item removals if any (food issues)
            var removedItems = new List<RemovedItemDto>();

            if (dto.RemoveItems != null && dto.RemoveItems.Count > 0)
            {
                var allKotItems = kots.SelectMany(k => k.KotItems).ToList();

                foreach (var removeDto in dto.RemoveItems)
                {
                    var kotItem = allKotItems.FirstOrDefault(i => i.Id == removeDto.KotItemId);
                    if (kotItem == null)
                        return FailSettle($"KOT item {removeDto.KotItemId} not found.");

                    if (kotItem.Status == KotItemStatus.Cancelled)
                        return FailSettle($"KOT item {removeDto.KotItemId} is already cancelled.");

                    var kotHeader = kots.First(k => k.Id == kotItem.KotHeaderId);
                    decimal originalQty = kotItem.Quantity;
                    decimal removeQty = removeDto.Quantity ?? kotItem.Quantity;

                    if (removeQty > kotItem.Quantity)
                        return FailSettle($"Remove quantity ({removeQty}) exceeds item quantity ({kotItem.Quantity}) for KOT item {removeDto.KotItemId}.");

                    bool fullRemoval = removeQty >= kotItem.Quantity;

                    if (fullRemoval)
                    {
                        kotItem.CancelledQuantity = originalQty;
                        kotItem.CancelReason = removeDto.Reason ?? "Removed at settlement";
                        kotItem.Quantity = 0;
                        kotItem.Amount = 0;
                        kotItem.Tax = 0;
                        kotItem.Status = KotItemStatus.Cancelled;
                    }
                    else
                    {
                        kotItem.CancelledQuantity += removeQty;
                        kotItem.CancelReason = removeDto.Reason ?? "Partially removed at settlement";
                        kotItem.Quantity -= removeQty;
                        var discounted = kotItem.Rate * kotItem.Quantity * (1 - kotItem.DiscountPercent / 100m);
                        kotItem.Amount = discounted;
                        kotItem.Tax = discounted * kotItem.TaxPercent / 100m;
                    }

                    removedItems.Add(new RemovedItemDto
                    {
                        KotItemId = kotItem.Id,
                        KotNo = kotHeader.KotNo,
                        ItemId = kotItem.ItemId,
                        ItemName = kotItem.Item?.ItemName ?? string.Empty,
                        VariantName = kotItem.VariantName ?? kotItem.Variant?.Name,
                        RemovedQuantity = removeQty,
                        OriginalQuantity = originalQty,
                        Reason = removeDto.Reason
                    });
                }

                // Recalculate KOT totals after removals
                foreach (var kot in kots)
                {
                    var activeItems = kot.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).ToList();
                    kot.Subtotal = activeItems.Sum(i => i.Amount);
                    kot.Tax = activeItems.Sum(i =>
                    {
                        var discounted = i.Rate * i.Quantity * (1 - i.DiscountPercent / 100m);
                        return discounted * i.TaxPercent / 100m;
                    });
                    kot.Total = kot.Subtotal + kot.Tax;
                    kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }

                await _db.SaveChangesAsync();
            }

            // 4. Aggregate all remaining non-cancelled items for the sale
            var activeKotItems = kots
                .SelectMany(k => k.KotItems)
                .Where(i => i.Status != KotItemStatus.Cancelled)
                .ToList();

            if (activeKotItems.Count == 0)
                return FailSettle("No active items remaining after removals. Cannot settle an empty bill.");

            var saleItems = activeKotItems
                .Select(i => new SaleItemDto
                {
                    ItemId = i.ItemId,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    Tax = i.TaxPercent,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    VariantId = i.VariantId,
                    Multiplier = i.Multiplier
                })
                .ToList();

            // 5. Build SaleDto and process via PosService
            // Use already-correct Tax and Amount from KotItems (handles inclusive/exclusive properly)
            var tax = Math.Round(activeKotItems.Sum(i => i.Tax), 2);
            var total = Math.Round(activeKotItems.Sum(i => i.Amount), 2);
            var subtotal = Math.Round(total - tax, 2);

            if (dto.InvoiceDiscountPercent.HasValue && dto.InvoiceDiscountPercent.Value > 0)
            {
                var discountAmount = Math.Round(total * dto.InvoiceDiscountPercent.Value / 100m, 2);
                total -= discountAmount;
            }

            var saleDto = new SaleDto
            {
                CustomerId = dto.CustomerId ?? kots.Find(k => k.CustomerId.HasValue)?.CustomerId,
                BranchId = branchId,
                Items = saleItems,
                PaymentMethod = dto.PaymentMethod,
                PaymentDetails = dto.PaymentDetails?.Select(p => new PaymentDetailDto
                {
                    PaymentMethod = p.PaymentMethod,
                    Amount = p.Amount
                }).ToList(),
                Subtotal = subtotal,
                Tax = tax,
                Total = total,
                CashGiven = dto.CashGiven,
                BillDates = dto.BillDates,
                TaxType = dto.TaxType ?? kots[0].TaxType ?? "GST",
                InvoiceDiscountPercent = dto.InvoiceDiscountPercent
            };

            // Check if KOTs already have draft SalesHeaders from generate-bill
            var existingSalesIds = kots
                .Where(k => k.SalesHeaderId.HasValue)
                .Select(k => k.SalesHeaderId!.Value)
                .Distinct()
                .ToList();

            // Save original BillNo from draft so the customer sees the same invoice number
            string? draftBillNo = null;
            if (existingSalesIds.Count > 0)
            {
                var draftHeader = await _db.SalesHeaders
                    .AsNoTracking()
                    .FirstOrDefaultAsync(s => s.Id == existingSalesIds.First());
                draftBillNo = draftHeader?.BillNo;

                // Delete ALL draft SalesHeaders (they had no stock deduction or journal entries)
                var draftHeaders = await _db.SalesHeaders
                    .Include(s => s.SalesItems)
                    .Where(s => existingSalesIds.Contains(s.Id))
                    .ToListAsync();

                foreach (var h in draftHeaders)
                {
                    if (h.SalesItems != null)
                        _db.SalesItems.RemoveRange(h.SalesItems);
                    _db.SalesHeaders.Remove(h);
                }

                // Clear SalesHeaderId on KOTs before saving
                foreach (var kot in kots)
                    kot.SalesHeaderId = null;

                await _db.SaveChangesAsync();
            }

            // Process sale fresh via PosService (stock deduction, FIFO, journal entries, payment)
            var saleResult = await _posService.ProcessSaleAsync(saleDto);

            if (!saleResult.Success)
            {
                // If ProcessSaleAsync failed and we deleted draft SalesHeaders, recreate them
                if (!string.IsNullOrEmpty(draftBillNo))
                {
                    var restoredHeader = new Domain.Models.SalesHeader
                    {
                        CustomerId = saleDto.CustomerId,
                        Subtotal = subtotal,
                        Tax = tax,
                        Total = subtotal + tax,
                        TaxType = saleDto.TaxType ?? "GST",
                        InvoiceNumber = draftBillNo,
                        BillNo = draftBillNo,
                        BillDates = saleDto.BillDates,
                        InvoiceDate = saleDto.BillDates,
                        PaymentStatus = PaymentStatus.Unpaid,
                        PaidAmount = 0m,
                        BalanceAmount = subtotal + tax,
                        StoreId = storeId,
                        BranchId = branchId,
                        CreatedByUserId = _tenantService.GetCurrentUserId(),
                        UpdatedByUserId = _tenantService.GetCurrentUserId(),
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        SalesItems = activeKotItems.Select(i => new Domain.Models.SalesItem
                        {
                            ItemId = i.ItemId,
                            Quantity = i.Quantity,
                            Rate = i.Rate,
                            DiscountPercent = i.DiscountPercent,
                            TaxPercent = i.TaxPercent,
                            Tax = i.Rate * i.Quantity * (1 - i.DiscountPercent / 100m) * i.TaxPercent / 100m,
                            Amount = i.Amount,
                            GstType = i.GstType ?? "Exclusive",
                            VariantId = i.VariantId,
                            Multiplier = i.Multiplier,
                            VariantName = i.VariantName ?? i.Variant?.Name
                        }).ToList()
                    };
                    _db.SalesHeaders.Add(restoredHeader);
                    await _db.SaveChangesAsync();

                    foreach (var kot in kots)
                        kot.SalesHeaderId = restoredHeader.Id;
                    await _db.SaveChangesAsync();
                }

                return FailSettle(saleResult.Message);
            }

            // Restore original BillNo from draft so the invoice number stays the same
            if (!string.IsNullOrEmpty(draftBillNo))
            {
                var newHeader = await _db.SalesHeaders.FindAsync(saleResult.SaleId);
                if (newHeader != null)
                {
                    newHeader.BillNo = draftBillNo;
                    newHeader.InvoiceNumber = draftBillNo;
                    await _db.SaveChangesAsync();
                    saleResult.BillNo = draftBillNo;
                }
            }

            // 6. Link sale to KOT(s) and update statuses
            foreach (var kot in kots)
            {
                kot.SalesHeaderId = saleResult.SaleId;
                kot.Status = KotStatus.Billed;
                kot.PaymentMethod = dto.PaymentMethod;
                kot.PaymentStatus = PaymentStatus.Paid;
                kot.CashGiven = saleResult.CashGiven;
                kot.BalanceGiven = saleResult.BalanceGiven;
                kot.InvoiceDiscountPercent = dto.InvoiceDiscountPercent ?? 0m;
                kot.Discount = dto.InvoiceDiscountPercent.HasValue ? (kot.Subtotal + kot.Tax) * dto.InvoiceDiscountPercent.Value / 100m : 0m;
                kot.GenerateBillStatus = true;
                kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }

            // Also mark any secondary merged KOTs as Billed/Paid
            var settledKotIds = kots.Select(k => k.Id).ToList();
            var secondaryMergedKots = await _db.KotHeaders
                .Where(k => k.MergedIntoKotId.HasValue && settledKotIds.Contains(k.MergedIntoKotId.Value)
                    && k.Status != KotStatus.Billed && k.PaymentStatus != PaymentStatus.Paid)
                .ToListAsync();

            foreach (var secKot in secondaryMergedKots)
            {
                secKot.SalesHeaderId = saleResult.SaleId;
                secKot.Status = KotStatus.Billed;
                secKot.PaymentMethod = dto.PaymentMethod;
                secKot.PaymentStatus = PaymentStatus.Paid;
                secKot.GenerateBillStatus = true;
                secKot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }

            await _db.SaveChangesAsync();

            // 7. Build rich response with all details
            // Resolve order type names
            var orderTypeIds = kots.Where(k => k.OrderTypeId.HasValue).Select(k => k.OrderTypeId!.Value).Distinct().ToList();
            var orderTypeMap = orderTypeIds.Count > 0
                ? await _db.Set<Domain.Models.OrderType>()
                    .Where(o => orderTypeIds.Contains(o.Id))
                    .ToDictionaryAsync(o => o.Id, o => o.Name)
                : new Dictionary<int, string>();

            // Resolve waiter names
            var waiterIds = kots.Where(k => !string.IsNullOrEmpty(k.CreatedByUserId)).Select(k => k.CreatedByUserId!).Distinct().ToList();
            var waiterMap = waiterIds.Count > 0
                ? await _db.Users
                    .Where(u => waiterIds.Contains(u.Id))
                    .ToDictionaryAsync(u => u.Id, u => u.FullName ?? u.UserName ?? string.Empty)
                : new Dictionary<string, string>();

            // Resolve customer name
            string? customerName = kots.FirstOrDefault(k => !string.IsNullOrEmpty(k.CustomerName))?.CustomerName;
            if (string.IsNullOrEmpty(customerName) && saleDto.CustomerId.HasValue)
            {
                var customer = await _db.Customers.FindAsync(saleDto.CustomerId.Value);
                customerName = customer?.Name;
            }

            var settledKots = kots.Select(k => new SettledKotDto
            {
                KotId = k.Id,
                KotNo = k.KotNo,
                TableNo = k.TableNo,
                OrderTypeId = k.OrderTypeId,
                OrderTypeName = k.OrderTypeId.HasValue && orderTypeMap.TryGetValue(k.OrderTypeId.Value, out var otName) ? otName : null,
                WaiterName = !string.IsNullOrEmpty(k.CreatedByUserId) && waiterMap.TryGetValue(k.CreatedByUserId, out var wName) ? wName : null,
                KotNote = k.KotNote,
                CreatedAt = k.CreatedAt
            }).ToList();

            var billedItems = activeKotItems.Select(i =>
            {
                var kotHeader = kots.First(k => k.Id == i.KotHeaderId);
                return new SettledItemDto
                {
                    KotItemId = i.Id,
                    KotNo = kotHeader.KotNo,
                    ItemId = i.ItemId,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    VariantName = i.VariantName ?? i.Variant?.Name,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    Note = i.Note
                };
            }).ToList();

            var kotNos = string.Join(", ", kots.Select(k => k.KotNo));
            return new KotSettleResultDto
            {
                Success = true,
                Message = removedItems.Count > 0
                    ? $"Bill settled for {kotNos}. {removedItems.Count} item(s) removed."
                    : $"Bill settled successfully for {kotNos}",
                SaleId = saleResult.SaleId,
                BillNo = saleResult.BillNo,
                Subtotal = subtotal,
                Tax = tax,
                Total = saleResult.Total,
                Discount = dto.InvoiceDiscountPercent.HasValue ? (subtotal + tax) * dto.InvoiceDiscountPercent.Value / 100m : 0m,
                CashGiven = saleResult.CashGiven,
                BalanceGiven = saleResult.BalanceGiven,
                PaymentMethod = dto.PaymentMethod,
                CustomerId = saleDto.CustomerId,
                CustomerName = customerName,
                Kots = settledKots,
                BilledItems = billedItems,
                RemovedItems = removedItems
            };
        }

        private static KotSettleResultDto FailSettle(string message) => new() { Success = false, Message = message };

        public async Task<List<QuickBillListDto>> GetAllQuickBillsAsync(int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            int? currentBranch = branchId ?? _tenantService.GetCurrentBranchId();

            var query = _db.KotHeaders
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Item)
                        .ThenInclude(item => item!.Category)
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Variant)
                .Where(k => k.StoreId == storeId
                    && k.Status == KotStatus.Billed
                    && k.SalesHeaderId != null
                    && k.TakeawayStatus == "Pending");

            if (currentBranch.HasValue)
                query = query.Where(k => k.BranchId == currentBranch.Value);

            var kots = await query.OrderByDescending(k => k.CreatedAt).ToListAsync();

            // Fetch InvoiceNumber from linked SalesHeaders
            var saleIds = kots.Where(k => k.SalesHeaderId.HasValue).Select(k => k.SalesHeaderId!.Value).Distinct().ToList();
            var invoiceNoMap = await _db.SalesHeaders
                .Where(s => saleIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.InvoiceNumber);

            // Fetch OrderType names
            var orderTypeIds = kots.Where(k => k.OrderTypeId.HasValue).Select(k => k.OrderTypeId!.Value).Distinct().ToList();
            var orderTypeMap = await _db.OrderTypes
                .Where(o => orderTypeIds.Contains(o.Id))
                .ToDictionaryAsync(o => o.Id, o => o.Name);

            return kots.Select(k => new QuickBillListDto
            {
                Id = k.Id,
                KotNo = k.KotNo,
                BranchId = k.BranchId,
                CustomerId = k.CustomerId,
                CustomerName = k.CustomerName,
                OrderTypeId = k.OrderTypeId,
                OrderTypeName = k.OrderTypeId.HasValue && orderTypeMap.TryGetValue(k.OrderTypeId.Value, out var otName) ? otName : null,
                KotNote = k.KotNote,
                TaxType = k.TaxType,
                Subtotal = k.Subtotal,
                Tax = k.Tax,
                Total = k.Total,
                DeliveryCharge = k.DeliveryCharge,
                InvoiceDiscountPercent = k.InvoiceDiscountPercent,
                Discount = k.Discount,
                PaymentMethod = k.PaymentMethod,
                PaymentStatus = k.PaymentStatus.ToString(),
                CashGiven = k.CashGiven,
                BalanceGiven = k.BalanceGiven,
                SalesHeaderId = k.SalesHeaderId,
                InvoiceNumber = k.SalesHeaderId.HasValue && invoiceNoMap.TryGetValue(k.SalesHeaderId.Value, out var invNo) ? invNo : null,
                BillDates = k.BillDates,
                TakeawayStatus = k.TakeawayStatus,
                CreatedAt = k.CreatedAt,
                Items = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).Select(i => new KotItemDetailDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    KotBatch = i.KotBatch,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    CategoryId = i.Item?.CategoryId,
                    CategoryName = i.Item?.Category?.CategoryName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    VariantId = i.VariantId,
                    VariantName = i.VariantName ?? i.Variant?.Name,
                    Multiplier = i.Multiplier,
                    Note = i.Note,
                    Status = i.Status.ToString()
                }).ToList()
            }).ToList();
        }

        public async Task<List<QuickBillListDto>> GetAllQuickBillsTakeawayAsync(int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            int? currentBranch = branchId ?? _tenantService.GetCurrentBranchId();

            // Get the OrderType Id for "Takeaway"
            var takeawayOrderTypeId = await _db.OrderTypes
                .Where(o => o.StoreId == storeId && o.Name == "Takeaway")
                .Select(o => o.Id)
                .FirstOrDefaultAsync();

            var query = _db.KotHeaders
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Item)
                        .ThenInclude(item => item!.Category)
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Variant)
                .Where(k => k.StoreId == storeId
                    && k.Status == KotStatus.Billed
                    && k.SalesHeaderId != null
                    && k.TakeawayStatus == "Pending"
                    && k.OrderTypeId == takeawayOrderTypeId);

            if (currentBranch.HasValue)
                query = query.Where(k => k.BranchId == currentBranch.Value);

            var kots = await query.OrderByDescending(k => k.CreatedAt).ToListAsync();

            // Fetch InvoiceNumber from linked SalesHeaders
            var saleIds = kots.Where(k => k.SalesHeaderId.HasValue).Select(k => k.SalesHeaderId!.Value).Distinct().ToList();
            var invoiceNoMap = await _db.SalesHeaders
                .Where(s => saleIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.InvoiceNumber);

            return kots.Select(k => new QuickBillListDto
            {
                Id = k.Id,
                KotNo = k.KotNo,
                BranchId = k.BranchId,
                CustomerId = k.CustomerId,
                CustomerName = k.CustomerName,
                OrderTypeId = k.OrderTypeId,
                OrderTypeName = "Takeaway",
                KotNote = k.KotNote,
                TaxType = k.TaxType,
                Subtotal = k.Subtotal,
                Tax = k.Tax,
                Total = k.Total,
                DeliveryCharge = k.DeliveryCharge,
                InvoiceDiscountPercent = k.InvoiceDiscountPercent,
                Discount = k.Discount,
                PaymentMethod = k.PaymentMethod,
                PaymentStatus = k.PaymentStatus.ToString(),
                CashGiven = k.CashGiven,
                BalanceGiven = k.BalanceGiven,
                SalesHeaderId = k.SalesHeaderId,
                InvoiceNumber = k.SalesHeaderId.HasValue && invoiceNoMap.TryGetValue(k.SalesHeaderId.Value, out var invNo) ? invNo : null,
                BillDates = k.BillDates,
                TakeawayStatus = k.TakeawayStatus,
                CreatedAt = k.CreatedAt,
                Items = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).Select(i => new KotItemDetailDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    KotBatch = i.KotBatch,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    CategoryId = i.Item?.CategoryId,
                    CategoryName = i.Item?.Category?.CategoryName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    VariantId = i.VariantId,
                    VariantName = i.VariantName ?? i.Variant?.Name,
                    Multiplier = i.Multiplier,
                    Note = i.Note,
                    Status = i.Status.ToString()
                }).ToList()
            }).ToList();
        }

        public async Task<QuickBillListDto?> GetQuickBillTakeawayByIdAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var k = await _db.KotHeaders
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Item)
                        .ThenInclude(item => item!.Category)
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Variant)
                .Where(k => k.Id == id && k.StoreId == storeId)
                .FirstOrDefaultAsync();

            if (k == null) return null;

            string? invoiceNumber = null;
            if (k.SalesHeaderId.HasValue)
            {
                invoiceNumber = await _db.SalesHeaders
                    .Where(s => s.Id == k.SalesHeaderId.Value)
                    .Select(s => s.InvoiceNumber)
                    .FirstOrDefaultAsync();
            }

            string? orderTypeName = null;
            if (k.OrderTypeId.HasValue)
            {
                orderTypeName = await _db.OrderTypes
                    .Where(o => o.Id == k.OrderTypeId.Value)
                    .Select(o => o.Name)
                    .FirstOrDefaultAsync();
            }

            return new QuickBillListDto
            {
                Id = k.Id,
                KotNo = k.KotNo,
                BranchId = k.BranchId,
                CustomerId = k.CustomerId,
                CustomerName = k.CustomerName,
                OrderTypeId = k.OrderTypeId,
                OrderTypeName = orderTypeName,
                KotNote = k.KotNote,
                TaxType = k.TaxType,
                Subtotal = k.Subtotal,
                Tax = k.Tax,
                Total = k.Total,
                DeliveryCharge = k.DeliveryCharge,
                InvoiceDiscountPercent = k.InvoiceDiscountPercent,
                Discount = k.Discount,
                PaymentMethod = k.PaymentMethod,
                PaymentStatus = k.PaymentStatus.ToString(),
                CashGiven = k.CashGiven,
                BalanceGiven = k.BalanceGiven,
                SalesHeaderId = k.SalesHeaderId,
                InvoiceNumber = invoiceNumber,
                BillDates = k.BillDates,
                TakeawayStatus = k.TakeawayStatus,
                CreatedAt = k.CreatedAt,
                Items = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).Select(i => new KotItemDetailDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    KotBatch = i.KotBatch,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    CategoryId = i.Item?.CategoryId,
                    CategoryName = i.Item?.Category?.CategoryName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    VariantId = i.VariantId,
                    VariantName = i.VariantName ?? i.Variant?.Name,
                    Multiplier = i.Multiplier,
                    Note = i.Note,
                    Status = i.Status.ToString()
                }).ToList()
            };
        }

        public async Task<List<QuickBillListDto>> GetAllQuickBillsDeliveryAsync(int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            int? currentBranch = branchId ?? _tenantService.GetCurrentBranchId();

            var deliveryOrderTypeId = await _db.OrderTypes
                .Where(o => o.StoreId == storeId && o.Name == "Delivery")
                .Select(o => o.Id)
                .FirstOrDefaultAsync();

            var query = _db.KotHeaders
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Item)
                        .ThenInclude(item => item!.Category)
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Variant)
                .Where(k => k.StoreId == storeId
                    && k.Status == KotStatus.Billed
                    && k.PaymentStatus == PaymentStatus.Unpaid
                    && k.TakeawayStatus == "Pending"
                    && k.OrderTypeId == deliveryOrderTypeId);

            if (currentBranch.HasValue)
                query = query.Where(k => k.BranchId == currentBranch.Value);

            var kots = await query.OrderByDescending(k => k.CreatedAt).ToListAsync();

            var saleIds = kots.Where(k => k.SalesHeaderId.HasValue).Select(k => k.SalesHeaderId!.Value).Distinct().ToList();
            var invoiceNoMap = await _db.SalesHeaders
                .Where(s => saleIds.Contains(s.Id))
                .ToDictionaryAsync(s => s.Id, s => s.InvoiceNumber);

            return kots.Select(k => new QuickBillListDto
            {
                Id = k.Id,
                KotNo = k.KotNo,
                BranchId = k.BranchId,
                CustomerId = k.CustomerId,
                CustomerName = k.CustomerName,
                OrderTypeId = k.OrderTypeId,
                OrderTypeName = "Delivery",
                KotNote = k.KotNote,
                TaxType = k.TaxType,
                Subtotal = k.Subtotal,
                Tax = k.Tax,
                Total = k.Total,
                DeliveryCharge = k.DeliveryCharge,
                InvoiceDiscountPercent = k.InvoiceDiscountPercent,
                Discount = k.Discount,
                PaymentMethod = k.PaymentMethod,
                PaymentStatus = k.PaymentStatus.ToString(),
                CashGiven = k.CashGiven,
                BalanceGiven = k.BalanceGiven,
                SalesHeaderId = k.SalesHeaderId,
                InvoiceNumber = k.SalesHeaderId.HasValue && invoiceNoMap.TryGetValue(k.SalesHeaderId.Value, out var invNo) ? invNo : null,
                BillDates = k.BillDates,
                DeliveryStatus = k.TakeawayStatus,
                CreatedAt = k.CreatedAt,
                Items = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).Select(i => new KotItemDetailDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    KotBatch = i.KotBatch,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    CategoryId = i.Item?.CategoryId,
                    CategoryName = i.Item?.Category?.CategoryName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    VariantId = i.VariantId,
                    VariantName = i.VariantName ?? i.Variant?.Name,
                    Multiplier = i.Multiplier,
                    Note = i.Note,
                    Status = i.Status == KotItemStatus.Served ? "Completed" : i.Status.ToString()
                }).ToList()
            }).ToList();
        }

        public async Task<QuickBillListDto?> GetQuickBillDeliveryByIdAsync(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var k = await _db.KotHeaders
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Item)
                        .ThenInclude(item => item!.Category)
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Variant)
                .Where(k => k.Id == id && k.StoreId == storeId)
                .FirstOrDefaultAsync();

            if (k == null) return null;

            string? invoiceNumber = null;
            if (k.SalesHeaderId.HasValue)
            {
                invoiceNumber = await _db.SalesHeaders
                    .Where(s => s.Id == k.SalesHeaderId.Value)
                    .Select(s => s.InvoiceNumber)
                    .FirstOrDefaultAsync();
            }

            string? orderTypeName = null;
            if (k.OrderTypeId.HasValue)
            {
                orderTypeName = await _db.OrderTypes
                    .Where(o => o.Id == k.OrderTypeId.Value)
                    .Select(o => o.Name)
                    .FirstOrDefaultAsync();
            }

            return new QuickBillListDto
            {
                Id = k.Id,
                KotNo = k.KotNo,
                BranchId = k.BranchId,
                CustomerId = k.CustomerId,
                CustomerName = k.CustomerName,
                OrderTypeId = k.OrderTypeId,
                OrderTypeName = orderTypeName,
                KotNote = k.KotNote,
                TaxType = k.TaxType,
                Subtotal = k.Subtotal,
                Tax = k.Tax,
                Total = k.Total,
                DeliveryCharge = k.DeliveryCharge,
                InvoiceDiscountPercent = k.InvoiceDiscountPercent,
                Discount = k.Discount,
                PaymentMethod = k.PaymentMethod,
                PaymentStatus = k.PaymentStatus.ToString(),
                CashGiven = k.CashGiven,
                BalanceGiven = k.BalanceGiven,
                SalesHeaderId = k.SalesHeaderId,
                InvoiceNumber = invoiceNumber,
                BillDates = k.BillDates,
                DeliveryStatus = k.TakeawayStatus,
                CreatedAt = k.CreatedAt,
                Items = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).Select(i => new KotItemDetailDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    KotBatch = i.KotBatch,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    CategoryId = i.Item?.CategoryId,
                    CategoryName = i.Item?.Category?.CategoryName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    VariantId = i.VariantId,
                    VariantName = i.VariantName ?? i.Variant?.Name,
                    Multiplier = i.Multiplier,
                    Note = i.Note,
                    Status = i.Status == KotItemStatus.Served ? "Completed" : i.Status.ToString()
                }).ToList()
            };
        }

        public async Task<KotDetailDto?> GetByKotNoAsync(string kotNo)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var kot = await _db.KotHeaders
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Item)
                        .ThenInclude(item => item!.Category)
                .Include(k => k.KotItems)
                    .ThenInclude(i => i.Variant)
                .Include(k => k.GuestCheckIn)
                    .ThenInclude(g => g!.Room)
                .Where(k => k.StoreId == storeId && k.KotNo == kotNo)
                .FirstOrDefaultAsync();

            if (kot == null)
                return null;

            // Resolve waiter info from the user who created the KOT
            string? waiterName = null;
            if (!string.IsNullOrEmpty(kot.CreatedByUserId))
            {
                var user = await _db.Users.FirstOrDefaultAsync(u => u.Id == kot.CreatedByUserId);
                waiterName = user?.FullName ?? user?.UserName;
            }

            return new KotDetailDto
            {
                Id = kot.Id,
                KotNo = kot.KotNo,
                BranchId = kot.BranchId,
                CustomerId = kot.CustomerId,
                CustomerName = kot.CustomerName,
                OrderTypeId = kot.OrderTypeId,
                TableNo = kot.TableNo,
                KotNote = kot.KotNote,
                TaxType = kot.TaxType,
                Subtotal = kot.Subtotal,
                Tax = kot.Tax,
                Total = kot.Total,
                InvoiceDiscountPercent = kot.InvoiceDiscountPercent,
                Discount = kot.Discount,
                Status = kot.Status.ToString(),
                PaymentMethod = kot.PaymentMethod,
                PaymentStatus = kot.PaymentStatus.ToString(),
                CashGiven = kot.CashGiven,
                BalanceGiven = kot.BalanceGiven,
                SalesHeaderId = kot.SalesHeaderId,
                GuestCheckInId = kot.GuestCheckInId,
                RoomNo = kot.GuestCheckIn?.Room?.RoomNo,
                BillDates = kot.BillDates,
                CreatedByUserId = kot.CreatedByUserId,
                WaiterId = kot.CreatedByUserId,
                WaiterName = waiterName,
                CreatedAt = kot.CreatedAt,
                UpdatedAt = kot.UpdatedAt,
                Items = kot.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).Select(i => new KotItemDetailDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    KotBatch = i.KotBatch,
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    CategoryId = i.Item?.CategoryId,
                    CategoryName = i.Item?.Category?.CategoryName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    DiscountPercent = i.DiscountPercent,
                    TaxPercent = i.TaxPercent,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    GstType = i.GstType,
                    VariantId = i.VariantId,
                    VariantName = i.VariantName ?? i.Variant?.Name,
                    Multiplier = i.Multiplier,
                    Note = i.Note,
                    Status = i.Status.ToString()
                }).ToList()
            };
        }

        public async Task<EditKotItemPriceResultDto> EditKotItemPriceAsync(EditKotItemPriceDto dto)
        {
            if (dto.Items == null || dto.Items.Count == 0)
                return new EditKotItemPriceResultDto { Success = false, Message = "Items list is required." };

            if (dto.Items.Any(i => i.NewRate < 0))
                return new EditKotItemPriceResultDto { Success = false, Message = "Rate cannot be negative." };

            var itemIds = dto.Items.Select(i => i.KotItemId).ToList();
            var kotItems = await _db.KotItems
                .Include(i => i.KotHeader)
                .Where(i => itemIds.Contains(i.Id))
                .ToListAsync();

            if (kotItems.Count != itemIds.Count)
            {
                var found = kotItems.Select(i => i.Id).ToHashSet();
                var missing = itemIds.Where(id => !found.Contains(id)).ToList();
                return new EditKotItemPriceResultDto { Success = false, Message = $"KOT item(s) not found: {string.Join(", ", missing)}" };
            }

            var kotIds = kotItems.Select(i => i.KotHeaderId).Distinct().ToList();
            if (kotIds.Count > 1)
                return new EditKotItemPriceResultDto { Success = false, Message = "All items must belong to the same KOT." };

            var kot = kotItems.First().KotHeader;

            if (kot.Status == KotStatus.Billed)
                return new EditKotItemPriceResultDto { Success = false, Message = "Cannot edit price on a billed KOT." };

            if (kot.Status == KotStatus.Cancelled)
                return new EditKotItemPriceResultDto { Success = false, Message = "Cannot edit price on a cancelled KOT." };

            var cancelledItems = kotItems.Where(i => i.Status == KotItemStatus.Cancelled).Select(i => i.Id).ToList();
            if (cancelledItems.Any())
                return new EditKotItemPriceResultDto { Success = false, Message = $"Cannot edit price of cancelled item(s): {string.Join(", ", cancelledItems)}" };

            var rateMap = dto.Items.ToDictionary(i => i.KotItemId, i => i.NewRate);
            var updatedEntries = new List<EditKotItemPriceResultEntry>();

            foreach (var kotItem in kotItems)
            {
                var newRate = rateMap[kotItem.Id];
                var oldRate = kotItem.Rate;
                kotItem.Rate = newRate;

                var discounted = kotItem.Rate * kotItem.Quantity * (1 - kotItem.DiscountPercent / 100m);
                kotItem.Amount = discounted;
                kotItem.Tax = discounted * kotItem.TaxPercent / 100m;

                updatedEntries.Add(new EditKotItemPriceResultEntry
                {
                    KotItemId = kotItem.Id,
                    OldRate = oldRate,
                    NewRate = newRate,
                    NewAmount = kotItem.Amount
                });
            }

            var allItems = await _db.KotItems
                .Where(i => i.KotHeaderId == kot.Id)
                .ToListAsync();

            kot.Subtotal = allItems.Where(i => i.Status != KotItemStatus.Cancelled).Sum(i => i.Amount);
            kot.Tax = allItems.Where(i => i.Status != KotItemStatus.Cancelled).Sum(i =>
            {
                var d = i.Rate * i.Quantity * (1 - i.DiscountPercent / 100m);
                return d * i.TaxPercent / 100m;
            });
            kot.Total = kot.Subtotal + kot.Tax;
            kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _db.SaveChangesAsync();

            return new EditKotItemPriceResultDto
            {
                Success = true,
                Message = $"{updatedEntries.Count} item price(s) updated in {kot.KotNo}.",
                KotId = kot.Id,
                KotNo = kot.KotNo,
                UpdatedItems = updatedEntries,
                KotSubtotal = kot.Subtotal,
                KotTax = kot.Tax,
                KotTotal = kot.Total
            };
        }
    }
}
