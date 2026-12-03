using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.GuestCheckIn;
using BillingManagementSystem.Application.Dtos.Kot;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class GuestCheckInService : IGuestCheckInService
    {
        private readonly IGuestCheckInRepository _repository;
        private readonly IRoomRepository _roomRepository;
        private readonly ITenantService _tenantService;
        private readonly IWebHostEnvironment _env;
        private readonly ApplicationDbContext _db;
        private readonly IKotSaleService _kotSaleService;

        private const string SALES_ACCOUNT_GROUP = "Sales";
        private const string CASH_ACCOUNT_GROUP = "Cash";
        private const string BANK_ACCOUNT_GROUP = "Bank";

        public GuestCheckInService(
            IGuestCheckInRepository repository,
            IRoomRepository roomRepository,
            ITenantService tenantService,
            IWebHostEnvironment env,
            ApplicationDbContext db,
            IKotSaleService kotSaleService)
        {
            _repository = repository;
            _roomRepository = roomRepository;
            _tenantService = tenantService;
            _env = env;
            _db = db;
            _kotSaleService = kotSaleService;
        }

        public async Task<PaginatedResult<GuestCheckInDto>> GetAllAsync(int page, int pageSize, CheckInStatus? status = null, int? branchId = null, string? search = null, int? roomId = null)
        {
            var (checkIns, totalCount) = await _repository.GetAllAsync(page, pageSize, status, branchId, search, roomId);
            var dtos = new List<GuestCheckInDto>();
            foreach (var c in checkIns)
                dtos.Add(await MapToDtoAsync(c));
            return new PaginatedResult<GuestCheckInDto>
            {
                Data = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<GuestCheckInDto?> GetByIdAsync(int id)
        {
            var checkIn = await _repository.GetByIdAsync(id);
            return checkIn == null ? null : await MapToDtoAsync(checkIn);
        }

        public async Task<GuestCheckInDto?> GetByRoomIdAsync(int roomId)
        {
            var checkIn = await _repository.GetByRoomIdAsync(roomId);
            return checkIn == null ? null : await MapToDtoAsync(checkIn);
        }

        public async Task<GuestCheckInDto?> GetByCheckInNoAsync(string checkInNo)
        {
            var checkIn = await _repository.GetByCheckInNoAsync(checkInNo);
            return checkIn == null ? null : await MapToDtoAsync(checkIn);
        }

        public async Task<GuestCheckInDto> CreateAsync(CreateGuestCheckInDto dto)
        {
            var room = await _roomRepository.GetRoomByIdAsync(dto.RoomId);
            if (room == null)
                throw new ArgumentException("Room not found");

            // For advance bookings (future check-in date), check date-based availability
            // For immediate check-ins, check current room status
            if (dto.CheckInDate.Date > DateTimeHelper.Now(_tenantService.GetCountryCode()).Date)
            {
                var overlapping = await _roomRepository.GetOverlappingCheckInsAsync(
                    new[] { dto.RoomId }, dto.CheckInDate, dto.ExpectedCheckOutDate);
                if (overlapping.Any())
                    throw new ArgumentException("Room is not available for the selected dates");
            }
            else
            {
                if (room.Status != RoomStatus.Available)
                    throw new ArgumentException("Room is not available for check-in");
            }

            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId() ?? room.BranchId;
            var userId = _tenantService.GetCurrentUserId();

            decimal roomRate;
            decimal totalAmount;
            if (dto.BookingType == "Hour")
            {
                roomRate = room.RateOverride ?? room.RoomType?.HourRate ?? 0;
                var hours = (int)Math.Ceiling((dto.ExpectedCheckOutDate - dto.CheckInDate).TotalHours);
                if (hours <= 0) hours = 1;
                totalAmount = roomRate * hours;
            }
            else
            {
                roomRate = room.RateOverride ?? room.RoomType?.BaseRate ?? 0;
                var nights = (dto.ExpectedCheckOutDate.Date - dto.CheckInDate.Date).Days;
                if (nights <= 0) nights = 1;
                totalAmount = roomRate * nights;
            }

            var advanceAmount = dto.Payments.Sum(p => p.Amount);

            string? idProofImageUrl = null;
            string? guestPhotoUrl = null;

            if (dto.IdProofImage != null)
                idProofImageUrl = await SaveImageAsync(dto.IdProofImage);

            if (dto.GuestPhoto != null)
                guestPhotoUrl = await SaveImageAsync(dto.GuestPhoto);

            var checkInNo = await _repository.GenerateCheckInNoAsync();

            var checkIn = new GuestCheckIn
            {
                StoreId = storeId,
                BranchId = branchId,
                CheckInNo = checkInNo,
                RoomId = dto.RoomId,
                GuestName = dto.GuestName.Trim(),
                GuestPhone = dto.GuestPhone.Trim(),
                GuestAddress = dto.GuestAddress,
                IdProofType = dto.IdProofType,
                IdProofNumber = dto.IdProofNumber,
                IdProofImageUrl = idProofImageUrl,
                GuestPhotoUrl = guestPhotoUrl,
                NumberOfGuests = dto.NumberOfGuests,
                CheckInDate = dto.CheckInDate,
                ExpectedCheckOutDate = dto.ExpectedCheckOutDate,
                BookingType = dto.BookingType,
                RoomRate = roomRate,
                TotalAmount = totalAmount,
                AdvanceAmount = advanceAmount,
                BalanceAmount = totalAmount - advanceAmount,
                Status = CheckInStatus.CheckedIn,
                Notes = dto.Notes,
                CreatedByUserId = userId,
                Payments = dto.Payments.Select(p => new GuestCheckInPayment
                {
                    PaymentMethod = p.PaymentMethod,
                    Amount = p.Amount,
                    PaymentType = p.PaymentType
                }).ToList()
            };

            if (dto.AdditionalGuests != null)
            {
                foreach (var ag in dto.AdditionalGuests)
                {
                    string? agIdProofUrl = null;
                    string? agPhotoUrl = null;
                    if (ag.IdProofImage != null)
                        agIdProofUrl = await SaveImageAsync(ag.IdProofImage);
                    if (ag.GuestPhoto != null)
                        agPhotoUrl = await SaveImageAsync(ag.GuestPhoto);

                    checkIn.AdditionalGuests.Add(new GuestCheckInGuest
                    {
                        GuestName = ag.GuestName.Trim(),
                        GuestPhone = ag.GuestPhone.Trim(),
                        GuestAddress = ag.GuestAddress,
                        IdProofType = ag.IdProofType,
                        IdProofNumber = ag.IdProofNumber,
                        IdProofImageUrl = agIdProofUrl,
                        GuestPhotoUrl = agPhotoUrl
                    });
                }
            }

            await _repository.AddAsync(checkIn);

            if (checkIn.Payments.Any())
            {
                foreach (var payment in checkIn.Payments)
                {
                    await CreatePaymentJournalEntryAsync(checkIn, payment.PaymentMethod, payment.Amount, storeId, branchId);
                }
            }

            // Only mark room as Occupied for immediate check-ins, not advance bookings
            if (dto.CheckInDate.Date <= DateTimeHelper.Now(_tenantService.GetCountryCode()).Date)
            {
                room.Status = RoomStatus.Occupied;
                room.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                await _roomRepository.UpdateRoomAsync(room);
            }

            var created = await _repository.GetByIdAsync(checkIn.Id);
            return await MapToDtoAsync(created!);
        }

        public async Task<GuestCheckInDto?> UpdateAsync(int id, UpdateGuestCheckInDto dto)
        {
            var checkIn = await _repository.GetByIdAsync(id);
            if (checkIn == null) return null;

            if (checkIn.Status != CheckInStatus.CheckedIn)
                throw new ArgumentException("Cannot update a checked-out or cancelled check-in");

            checkIn.GuestName = dto.GuestName.Trim();
            checkIn.GuestPhone = dto.GuestPhone.Trim();
            checkIn.GuestAddress = dto.GuestAddress;
            checkIn.IdProofType = dto.IdProofType;
            checkIn.IdProofNumber = dto.IdProofNumber;
            checkIn.NumberOfGuests = dto.NumberOfGuests;
            checkIn.CheckInDate = dto.CheckInDate;
            checkIn.ExpectedCheckOutDate = dto.ExpectedCheckOutDate;
            checkIn.BookingType = dto.BookingType;
            checkIn.Notes = dto.Notes;

            if (dto.IdProofImage != null)
            {
                DeleteImage(checkIn.IdProofImageUrl);
                checkIn.IdProofImageUrl = await SaveImageAsync(dto.IdProofImage);
            }

            if (dto.GuestPhoto != null)
            {
                DeleteImage(checkIn.GuestPhotoUrl);
                checkIn.GuestPhotoUrl = await SaveImageAsync(dto.GuestPhoto);
            }

            if (dto.AdditionalGuests != null)
            {
                var existingGuests = checkIn.AdditionalGuests.ToDictionary(g => g.Id);
                var incomingIds = dto.AdditionalGuests.Where(ag => ag.Id.HasValue).Select(ag => ag.Id!.Value).ToHashSet();

                var removedGuests = checkIn.AdditionalGuests.Where(g => !incomingIds.Contains(g.Id)).ToList();
                foreach (var removed in removedGuests)
                {
                    DeleteImage(removed.IdProofImageUrl);
                    DeleteImage(removed.GuestPhotoUrl);
                }
                _db.GuestCheckInGuests.RemoveRange(removedGuests);
                checkIn.AdditionalGuests.Clear();

                foreach (var ag in dto.AdditionalGuests)
                {
                    string? agIdProofUrl = null;
                    string? agPhotoUrl = null;

                    if (ag.Id.HasValue && existingGuests.TryGetValue(ag.Id.Value, out var existingGuest))
                    {
                        if (ag.IdProofImage != null)
                        {
                            DeleteImage(existingGuest.IdProofImageUrl);
                            agIdProofUrl = await SaveImageAsync(ag.IdProofImage);
                        }
                        else
                        {
                            agIdProofUrl = existingGuest.IdProofImageUrl;
                        }

                        if (ag.GuestPhoto != null)
                        {
                            DeleteImage(existingGuest.GuestPhotoUrl);
                            agPhotoUrl = await SaveImageAsync(ag.GuestPhoto);
                        }
                        else
                        {
                            agPhotoUrl = existingGuest.GuestPhotoUrl;
                        }
                    }
                    else
                    {
                        if (ag.IdProofImage != null)
                            agIdProofUrl = await SaveImageAsync(ag.IdProofImage);
                        if (ag.GuestPhoto != null)
                            agPhotoUrl = await SaveImageAsync(ag.GuestPhoto);
                    }

                    checkIn.AdditionalGuests.Add(new GuestCheckInGuest
                    {
                        GuestName = ag.GuestName.Trim(),
                        GuestPhone = ag.GuestPhone.Trim(),
                        GuestAddress = ag.GuestAddress,
                        IdProofType = ag.IdProofType,
                        IdProofNumber = ag.IdProofNumber,
                        IdProofImageUrl = agIdProofUrl,
                        GuestPhotoUrl = agPhotoUrl
                    });
                }
            }

            if (checkIn.BookingType == "Hour")
            {
                var hours = (int)Math.Ceiling((checkIn.ExpectedCheckOutDate - checkIn.CheckInDate).TotalHours);
                if (hours <= 0) hours = 1;
                checkIn.TotalAmount = checkIn.RoomRate * hours;
            }
            else
            {
                var nights = (checkIn.ExpectedCheckOutDate.Date - checkIn.CheckInDate.Date).Days;
                if (nights <= 0) nights = 1;
                checkIn.TotalAmount = checkIn.RoomRate * nights;
            }
            checkIn.BalanceAmount = checkIn.TotalAmount - checkIn.AdvanceAmount;
            checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _repository.UpdateAsync(checkIn);

            var updated = await _repository.GetByIdAsync(checkIn.Id);
            return await MapToDtoAsync(updated!);
        }

        public async Task<GuestCheckInDto?> AddPaymentAsync(int id, AddPaymentDto dto)
        {
            var checkIn = await _repository.GetByIdAsync(id);
            if (checkIn == null) return null;

            if (checkIn.Status != CheckInStatus.CheckedIn)
                throw new ArgumentException("Cannot add payment to a checked-out or cancelled check-in");

            checkIn.Payments.Add(new GuestCheckInPayment
            {
                PaymentMethod = dto.PaymentMethod,
                Amount = dto.Amount,
                PaymentType = dto.PaymentType
            });

            checkIn.AdvanceAmount = checkIn.Payments.Sum(p => p.Amount);
            checkIn.BalanceAmount = checkIn.TotalAmount - checkIn.AdvanceAmount;
            checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _repository.UpdateAsync(checkIn);

            await CreatePaymentJournalEntryAsync(checkIn, dto.PaymentMethod, dto.Amount, checkIn.StoreId, checkIn.BranchId);

            var updated = await _repository.GetByIdAsync(checkIn.Id);
            return await MapToDtoAsync(updated!);
        }

        public async Task<GuestCheckInDto?> CheckoutAsync(int id, CheckoutDto? dto = null)
        {
            var checkIn = await _repository.GetByIdAsync(id);
            if (checkIn == null) return null;

            if (checkIn.Status != CheckInStatus.CheckedIn)
                throw new ArgumentException("Guest is not currently checked in");

            // Auto-settle unbilled KOTs if payment is provided
            if (dto?.PaymentMethod != null && dto.PaymentDetails != null && dto.PaymentDetails.Any())
            {
                // Find unbilled KOTs (use AsNoTracking to avoid EF conflicts with SettleBillAsync)
                var unbilledKots = await _db.KotHeaders
                    .AsNoTracking()
                    .Where(k => k.GuestCheckInId == checkIn.Id
                        && k.Status != KotStatus.Billed
                        && k.Status != KotStatus.Cancelled)
                    .Select(k => new { k.Id, k.BranchId })
                    .ToListAsync();

                if (unbilledKots.Any())
                {
                    var isSinglePayment = dto.PaymentDetails.Count == 1;
                    var totalPayment = dto.PaymentDetails.Sum(p => p.Amount);
                    var kotBranchId = unbilledKots.First().BranchId ?? checkIn.BranchId;

                    // Settle tax type follows the store's tax regime
                    var settleStoreId = _tenantService.GetCurrentStoreId();
                    var storeRegime = await _db.Stores
                        .Where(s => s.Id == settleStoreId)
                        .Select(s => s.TaxRegime)
                        .FirstOrDefaultAsync();
                    var settleTaxType = string.Equals(storeRegime, "VAT", StringComparison.OrdinalIgnoreCase) ? "VAT" : "GST";

                    // Settle each KOT individually
                    foreach (var kot in unbilledKots)
                    {
                        // Calculate actual item total for this KOT
                        var kotItemTotal = await _db.KotItems
                            .AsNoTracking()
                            .Where(ki => ki.KotHeaderId == kot.Id
                                && ki.Status != Domain.Enums.KotItemStatus.Cancelled)
                            .SumAsync(ki => ki.Amount);
                        kotItemTotal = Math.Round(kotItemTotal, 2);

                        KotSettleBillDto settleDto;

                        if (isSinglePayment)
                        {
                            var method = dto.PaymentDetails[0].PaymentMethod;
                            settleDto = new KotSettleBillDto
                            {
                                KotIds = new List<int> { kot.Id },
                                PaymentMethod = method,
                                CashGiven = method == "Cash" ? kotItemTotal : 0,
                                BranchId = kotBranchId,
                                BillDates = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                                TaxType = settleTaxType
                            };
                        }
                        else
                        {
                            // Split payment: proportionally split based on this KOT's item total
                            var ratio = totalPayment > 0 ? kotItemTotal / totalPayment : 0;
                            var kotPaymentDetails = dto.PaymentDetails.Select(p => new KotPaymentDetailDto
                            {
                                PaymentMethod = p.PaymentMethod,
                                Amount = Math.Round(p.Amount * ratio, 2)
                            }).ToList();

                            var kotPaymentSum = kotPaymentDetails.Sum(p => p.Amount);
                            if (kotPaymentSum != kotItemTotal && kotPaymentDetails.Count > 0)
                                kotPaymentDetails.Last().Amount += (kotItemTotal - kotPaymentSum);

                            settleDto = new KotSettleBillDto
                            {
                                KotIds = new List<int> { kot.Id },
                                PaymentMethod = dto.PaymentMethod ?? "Split Payment",
                                PaymentDetails = kotPaymentDetails,
                                BranchId = kotBranchId,
                                BillDates = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                                TaxType = settleTaxType
                            };
                        }

                        var settleResult = await _kotSaleService.SettleBillAsync(settleDto);
                        if (!settleResult.Success)
                            throw new ArgumentException($"Failed to auto-settle KOT {kot.Id}: {settleResult.Message}");
                    }
                }

                // Reload checkIn to get fresh state after settle
                checkIn = (await _repository.GetByIdAsync(id))!;

                // Add checkout payment to check-in payments
                foreach (var pd in dto.PaymentDetails)
                {
                    checkIn.Payments.Add(new GuestCheckInPayment
                    {
                        GuestCheckInId = checkIn.Id,
                        PaymentMethod = pd.PaymentMethod,
                        Amount = pd.Amount,
                        PaymentType = "Checkout",
                        PaidAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    });
                }
            }

            checkIn.Status = CheckInStatus.CheckedOut;
            checkIn.ActualCheckOutDate = DateTimeHelper.Now(_tenantService.GetCountryCode());
            checkIn.InvoiceNo = await GenerateInvoiceNoAsync();
            checkIn.AdvanceAmount = checkIn.Payments.Sum(p => p.Amount);
            checkIn.BalanceAmount = checkIn.TotalAmount - checkIn.AdvanceAmount;
            if (checkIn.BalanceAmount < 0) checkIn.BalanceAmount = 0;
            checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _repository.UpdateAsync(checkIn);

            // Force-mark any remaining unbilled KOTs as Billed (fallback if settle had issues)
            var stillUnbilledKots = await _db.KotHeaders
                .Where(k => k.GuestCheckInId == id
                    && k.Status != KotStatus.Billed
                    && k.Status != KotStatus.Cancelled)
                .ToListAsync();
            foreach (var kot in stillUnbilledKots)
            {
                kot.Status = KotStatus.Billed;
                kot.PaymentStatus = PaymentStatus.Paid;
                kot.PaymentMethod = dto?.PaymentMethod ?? "Cash";
                kot.GenerateBillStatus = true;
                kot.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }
            if (stillUnbilledKots.Any())
                await _db.SaveChangesAsync();

            var room = await _roomRepository.GetRoomByIdAsync(checkIn.RoomId);
            if (room != null)
            {
                room.Status = RoomStatus.Available;
                room.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                await _roomRepository.UpdateRoomAsync(room);
            }

            var updated = await _repository.GetByIdAsync(checkIn.Id);
            return await MapToDtoAsync(updated!);
        }

        public async Task<GuestCheckInDto?> CancelAsync(int id)
        {
            var checkIn = await _repository.GetByIdAsync(id);
            if (checkIn == null) return null;

            if (checkIn.Status != CheckInStatus.CheckedIn)
                throw new ArgumentException("Guest is not currently checked in");

            checkIn.Status = CheckInStatus.Cancelled;
            checkIn.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _repository.UpdateAsync(checkIn);

            var room = await _roomRepository.GetRoomByIdAsync(checkIn.RoomId);
            if (room != null)
            {
                room.Status = RoomStatus.Available;
                room.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                await _roomRepository.UpdateRoomAsync(room);
            }

            var updated = await _repository.GetByIdAsync(checkIn.Id);
            return await MapToDtoAsync(updated!);
        }

        public async Task<string> GenerateCheckInNoAsync()
        {
            return await _repository.GenerateCheckInNoAsync();
        }

        public async Task<IEnumerable<GuestCheckInDto>> BulkCreateAsync(BulkCreateGuestCheckInDto dto)
        {
            if (dto.Rooms == null || !dto.Rooms.Any())
                throw new ArgumentException("At least one room is required");

            var primaryRoom = dto.Rooms.First();
            if (string.IsNullOrWhiteSpace(primaryRoom.GuestName))
                throw new ArgumentException("Guest name is required for the primary room");
            if (string.IsNullOrWhiteSpace(primaryRoom.GuestPhone))
                throw new ArgumentException("Guest phone is required for the primary room");
            if (string.IsNullOrWhiteSpace(primaryRoom.IdProofType))
                throw new ArgumentException("ID proof type is required for the primary room");
            if (string.IsNullOrWhiteSpace(primaryRoom.IdProofNumber))
                throw new ArgumentException("ID proof number is required for the primary room");

            var duplicateRoomIds = dto.Rooms.GroupBy(r => r.RoomId).Where(g => g.Count() > 1).Select(g => g.Key).ToList();
            if (duplicateRoomIds.Any())
                throw new ArgumentException($"Duplicate room IDs: {string.Join(", ", duplicateRoomIds)}");

            var rooms = new List<Room>();
            foreach (var r in dto.Rooms)
            {
                var room = await _roomRepository.GetRoomByIdAsync(r.RoomId);
                if (room == null)
                    throw new ArgumentException($"Room with ID {r.RoomId} not found");
                rooms.Add(room);
            }

            // Check date-based availability: a room may be currently occupied but available for future dates
            var roomIds = rooms.Select(r => r.Id).ToList();
            var overlappingCheckIns = await _roomRepository.GetOverlappingCheckInsAsync(roomIds, dto.CheckInDate, dto.ExpectedCheckOutDate);
            foreach (var room in rooms)
            {
                var hasOverlap = overlappingCheckIns.Any(c => c.RoomId == room.Id);
                if (hasOverlap)
                    throw new ArgumentException($"Room {room.RoomNo} is not available for check-in");
                // If check-in is for today and room is currently occupied (not a future booking), block it
                if (dto.CheckInDate.Date <= DateTimeHelper.Now(_tenantService.GetCountryCode()).Date && room.Status != RoomStatus.Available)
                    throw new ArgumentException($"Room {room.RoomNo} is not available for check-in");
            }

            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId() ?? rooms.First().BranchId;
            var userId = _tenantService.GetCurrentUserId();
            var groupId = await _repository.GenerateGroupIdAsync();

            var roomTotals = rooms.Select(room =>
            {
                if (dto.BookingType == "Hour")
                {
                    var rate = room.RateOverride ?? room.RoomType?.HourRate ?? 0;
                    var hours = (int)Math.Ceiling((dto.ExpectedCheckOutDate - dto.CheckInDate).TotalHours);
                    if (hours <= 0) hours = 1;
                    return rate * hours;
                }
                else
                {
                    var rate = room.RateOverride ?? room.RoomType?.BaseRate ?? 0;
                    var nights = (dto.ExpectedCheckOutDate.Date - dto.CheckInDate.Date).Days;
                    if (nights <= 0) nights = 1;
                    return rate * nights;
                }
            }).ToList();

            var grandTotal = roomTotals.Sum();
            var totalPayment = dto.Payments.Sum(p => p.Amount);

            var createdCheckIns = new List<GuestCheckIn>();
            var allocatedAdvance = 0m;

            for (int i = 0; i < dto.Rooms.Count; i++)
            {
                var roomDto = dto.Rooms[i];
                var room = rooms[i];
                var roomRate = dto.BookingType == "Hour"
                    ? (room.RateOverride ?? room.RoomType?.HourRate ?? 0)
                    : (room.RateOverride ?? room.RoomType?.BaseRate ?? 0);
                var roomTotal = roomTotals[i];
                var isLastRoom = i == dto.Rooms.Count - 1;

                var proportionalAdvance = grandTotal > 0
                    ? (isLastRoom
                        ? totalPayment - allocatedAdvance
                        : Math.Round(totalPayment * (roomTotal / grandTotal), 2))
                    : 0;
                allocatedAdvance += proportionalAdvance;

                var guestName = !string.IsNullOrWhiteSpace(roomDto.GuestName)
                    ? roomDto.GuestName.Trim()
                    : primaryRoom.GuestName!.Trim();
                var guestPhone = !string.IsNullOrWhiteSpace(roomDto.GuestPhone)
                    ? roomDto.GuestPhone.Trim()
                    : primaryRoom.GuestPhone!.Trim();

                var checkInNo = await _repository.GenerateCheckInNoAsync();

                var payments = new List<GuestCheckInPayment>();
                if (grandTotal > 0 && isLastRoom)
                {
                    var previousPayments = createdCheckIns.SelectMany(ci => ci.Payments).ToList();
                    foreach (var p in dto.Payments)
                    {
                        var alreadyAllocated = previousPayments.Where(pp => pp.PaymentMethod == p.PaymentMethod && pp.PaymentType == p.PaymentType).Sum(pp => pp.Amount);
                        var share = p.Amount - alreadyAllocated;
                        if (share > 0)
                        {
                            payments.Add(new GuestCheckInPayment
                            {
                                PaymentMethod = p.PaymentMethod,
                                Amount = share,
                                PaymentType = p.PaymentType
                            });
                        }
                    }
                }
                else if (grandTotal > 0)
                {
                    foreach (var p in dto.Payments)
                    {
                        var share = Math.Round(p.Amount * (roomTotal / grandTotal), 2);
                        if (share > 0)
                        {
                            payments.Add(new GuestCheckInPayment
                            {
                                PaymentMethod = p.PaymentMethod,
                                Amount = share,
                                PaymentType = p.PaymentType
                            });
                        }
                    }
                }

                string? idProofImageUrl = null;
                string? guestPhotoUrl = null;

                if (roomDto.IdProofImage != null)
                    idProofImageUrl = await SaveImageAsync(roomDto.IdProofImage);
                if (roomDto.GuestPhoto != null)
                    guestPhotoUrl = await SaveImageAsync(roomDto.GuestPhoto);

                var primaryCheckIn = i > 0 ? createdCheckIns.First() : null;

                var checkIn = new GuestCheckIn
                {
                    StoreId = storeId,
                    BranchId = branchId,
                    GroupId = groupId,
                    CheckInNo = checkInNo,
                    RoomId = roomDto.RoomId,
                    GuestName = guestName,
                    GuestPhone = guestPhone,
                    GuestAddress = roomDto.GuestAddress ?? primaryRoom.GuestAddress,
                    IdProofType = !string.IsNullOrWhiteSpace(roomDto.IdProofType) ? roomDto.IdProofType : primaryRoom.IdProofType,
                    IdProofNumber = !string.IsNullOrWhiteSpace(roomDto.IdProofNumber) ? roomDto.IdProofNumber : primaryRoom.IdProofNumber,
                    IdProofImageUrl = idProofImageUrl ?? primaryCheckIn?.IdProofImageUrl,
                    GuestPhotoUrl = guestPhotoUrl ?? primaryCheckIn?.GuestPhotoUrl,
                    NumberOfGuests = roomDto.NumberOfGuests > 0 ? roomDto.NumberOfGuests : dto.NumberOfGuests,
                    CheckInDate = dto.CheckInDate,
                    ExpectedCheckOutDate = dto.ExpectedCheckOutDate,
                    BookingType = dto.BookingType,
                    RoomRate = roomRate,
                    TotalAmount = roomTotal,
                    AdvanceAmount = proportionalAdvance,
                    BalanceAmount = roomTotal - proportionalAdvance,
                    Status = CheckInStatus.CheckedIn,
                    Notes = dto.Notes,
                    CreatedByUserId = userId,
                    Payments = payments
                };

                if (roomDto.AdditionalGuests != null)
                {
                    foreach (var ag in roomDto.AdditionalGuests)
                    {
                        string? agIdProofUrl = null;
                        string? agPhotoUrl = null;
                        if (ag.IdProofImage != null)
                            agIdProofUrl = await SaveImageAsync(ag.IdProofImage);
                        if (ag.GuestPhoto != null)
                            agPhotoUrl = await SaveImageAsync(ag.GuestPhoto);

                        checkIn.AdditionalGuests.Add(new GuestCheckInGuest
                        {
                            GuestName = ag.GuestName.Trim(),
                            GuestPhone = ag.GuestPhone.Trim(),
                            GuestAddress = ag.GuestAddress,
                            IdProofType = ag.IdProofType,
                            IdProofNumber = ag.IdProofNumber,
                            IdProofImageUrl = agIdProofUrl,
                            GuestPhotoUrl = agPhotoUrl
                        });
                    }
                }

                await _repository.AddAsync(checkIn);
                createdCheckIns.Add(checkIn);

                // Only mark room as Occupied if check-in is today or in the past
                if (dto.CheckInDate.Date <= DateTimeHelper.Now(_tenantService.GetCountryCode()).Date)
                {
                    room.Status = RoomStatus.Occupied;
                    room.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                    await _roomRepository.UpdateRoomAsync(room);
                }
            }

            foreach (var payment in dto.Payments)
            {
                await CreatePaymentJournalEntryAsync(createdCheckIns.First(), payment.PaymentMethod, payment.Amount, storeId, branchId);
            }

            var result = new List<GuestCheckInDto>();
            foreach (var ci in createdCheckIns)
            {
                var loaded = await _repository.GetByIdAsync(ci.Id);
                result.Add(await MapToDtoAsync(loaded!));
            }

            return result;
        }

        private async Task<string> SaveImageAsync(IFormFile image)
        {
            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "checkins");
            Directory.CreateDirectory(uploadsFolder);
            var uniqueFileName = $"{Guid.NewGuid()}_{image.FileName}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);
            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await image.CopyToAsync(fileStream);
            }
            return $"/uploads/checkins/{uniqueFileName}";
        }

        public async Task<PaginatedResult<GuestCheckInDto>> GetCheckInHistoryAsync(int branchId, DateTime? fromDate = null, DateTime? toDate = null, CheckInStatus? status = null, bool? advanceBooked = null, int page = 1, int pageSize = 20)
        {
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var query = _db.GuestCheckIns
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .Where(c => c.BranchId == branchId || c.BranchId == null)
                .AsQueryable();

            if (status.HasValue)
            {
                query = query.Where(c => c.Status == status.Value);
            }
            else
            {
                var activeStatuses = new[] { CheckInStatus.CheckedIn, CheckInStatus.CheckedOut };
                query = query.Where(c => activeStatuses.Contains(c.Status));
            }

            // Filter by advance booked (future check-in date) or current check-in
            if (advanceBooked == true)
                query = query.Where(c => c.CheckInDate > now);
            else if (advanceBooked == false)
                query = query.Where(c => c.CheckInDate <= now);

            if (fromDate.HasValue)
            {
                var from = fromDate.Value.Date;
                query = query.Where(c => c.CheckInDate >= from);
            }

            if (toDate.HasValue)
            {
                var to = toDate.Value.Date.AddDays(1);
                query = query.Where(c => c.CheckInDate < to);
            }

            var totalCount = await query.CountAsync();

            var checkIns = await query
                .OrderByDescending(c => c.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var dtos = new List<GuestCheckInDto>();
            foreach (var c in checkIns)
                dtos.Add(await MapToDtoAsync(c));

            return new Dtos.Common.PaginatedResult<GuestCheckInDto>
            {
                Data = dtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        private async Task<string> GenerateInvoiceNoAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var lastInvoice = await _db.GuestCheckIns
                .Where(c => c.StoreId == storeId && c.InvoiceNo != null)
                .OrderByDescending(c => c.Id)
                .FirstOrDefaultAsync();

            if (lastInvoice == null || string.IsNullOrEmpty(lastInvoice.InvoiceNo))
                return "RES01";

            var lastNo = lastInvoice.InvoiceNo.Replace("RES", "");
            if (int.TryParse(lastNo, out var num))
                return $"RES{(num + 1).ToString().PadLeft(2, '0')}";

            return $"RES{(_db.GuestCheckIns.Count(c => c.StoreId == storeId && c.InvoiceNo != null) + 1).ToString().PadLeft(2, '0')}";
        }

        public async Task<PaginatedResult<RoomInvoiceListDto>> GetRoomInvoicesAsync(int branchId, int page, int pageSize, string? search = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var query = _db.GuestCheckIns
                .Include(c => c.Room).ThenInclude(r => r!.RoomType)
                .Where(c => c.StoreId == storeId && c.BranchId == branchId && c.Status == CheckInStatus.CheckedOut && c.InvoiceNo != null);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var s = search.Trim().ToLower();
                query = query.Where(c => c.InvoiceNo!.ToLower().Contains(s) || c.GuestName.ToLower().Contains(s) || c.GuestPhone.Contains(s) || c.CheckInNo.ToLower().Contains(s));
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .OrderByDescending(c => c.ActualCheckOutDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(c => new RoomInvoiceListDto
                {
                    Id = c.Id,
                    InvoiceNo = c.InvoiceNo!,
                    CheckInNo = c.CheckInNo,
                    GuestName = c.GuestName,
                    GuestPhone = c.GuestPhone,
                    RoomNo = c.Room != null ? c.Room.RoomNo : string.Empty,
                    RoomTypeName = c.Room != null && c.Room.RoomType != null ? c.Room.RoomType.Name : string.Empty,
                    CheckInDate = c.CheckInDate,
                    ExpectedCheckOutDate = c.ExpectedCheckOutDate,
                    ActualCheckOutDate = c.ActualCheckOutDate,
                    BookingType = c.BookingType,
                    RoomRate = c.RoomRate,
                    TotalAmount = c.TotalAmount,
                    AdvanceAmount = c.AdvanceAmount,
                    GrandTotal = c.TotalAmount
                })
                .ToListAsync();

            return new PaginatedResult<RoomInvoiceListDto>
            {
                Data = items,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<GuestCheckInDto?> GetByInvoiceNoAsync(string invoiceNo)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            var checkIn = await _db.GuestCheckIns
                .Include(c => c.Room).ThenInclude(r => r!.RoomType)
                .Include(c => c.Branch)
                .Include(c => c.Payments)
                .Include(c => c.AdditionalGuests)
                .Where(c => c.StoreId == storeId && c.InvoiceNo == invoiceNo)
                .FirstOrDefaultAsync();

            return checkIn == null ? null : await MapToDtoAsync(checkIn);
        }

        private void DeleteImage(string? imageUrl)
        {
            if (string.IsNullOrEmpty(imageUrl)) return;
            var filePath = Path.Combine(_env.WebRootPath, imageUrl.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
            if (File.Exists(filePath))
                File.Delete(filePath);
        }

        private async Task<GuestCheckInDto> MapToDtoAsync(GuestCheckIn c)
        {
            // Look up branch name if navigation not loaded
            string? branchName = c.Branch?.BranchName;
            if (branchName == null && c.BranchId.HasValue)
            {
                branchName = await _db.Branches
                    .Where(b => b.Id == c.BranchId.Value)
                    .Select(b => b.BranchName)
                    .FirstOrDefaultAsync();
            }

            var dto = new GuestCheckInDto
            {
                Id = c.Id,
                BranchId = c.BranchId,
                BranchName = branchName,
                GroupId = c.GroupId,
                IsGroupBooking = !string.IsNullOrEmpty(c.GroupId),
                CheckInNo = c.CheckInNo,
                InvoiceNo = c.InvoiceNo,
                RoomId = c.RoomId,
                RoomNo = c.Room?.RoomNo ?? string.Empty,
                RoomTypeName = c.Room?.RoomType?.Name ?? string.Empty,
                GuestName = c.GuestName,
                GuestPhone = c.GuestPhone,
                GuestAddress = c.GuestAddress,
                IdProofType = c.IdProofType,
                IdProofNumber = c.IdProofNumber,
                IdProofImageUrl = c.IdProofImageUrl,
                GuestPhotoUrl = c.GuestPhotoUrl,
                NumberOfGuests = c.NumberOfGuests,
                CheckInDate = c.CheckInDate,
                ExpectedCheckOutDate = c.ExpectedCheckOutDate,
                ActualCheckOutDate = c.ActualCheckOutDate,
                RoomRate = c.RoomRate,
                TotalAmount = c.TotalAmount,
                AdvanceAmount = c.AdvanceAmount,
                BalanceAmount = c.BalanceAmount,
                BookingType = c.BookingType,
                Status = c.Status == CheckInStatus.CheckedIn && c.CheckInDate > DateTimeHelper.Now(_tenantService.GetCountryCode())
                    ? "Advance Booked"
                    : c.Status.ToString(),
                Notes = c.Notes,
                Payments = c.Payments.Select(p => new GuestCheckInPaymentDto
                {
                    Id = p.Id,
                    PaymentMethod = p.PaymentMethod,
                    Amount = p.Amount,
                    PaymentType = p.PaymentType,
                    PaidAt = p.PaidAt
                }).ToList(),
                AdditionalGuests = c.AdditionalGuests.Select(ag => new AdditionalGuestResponseDto
                {
                    Id = ag.Id,
                    GuestName = ag.GuestName,
                    GuestPhone = ag.GuestPhone,
                    GuestAddress = ag.GuestAddress,
                    IdProofType = ag.IdProofType,
                    IdProofNumber = ag.IdProofNumber,
                    IdProofImageUrl = ag.IdProofImageUrl,
                    GuestPhotoUrl = ag.GuestPhotoUrl
                }).ToList(),
                CreatedAt = c.CreatedAt,
                UpdatedAt = c.UpdatedAt
            };

            var kots = await _db.KotHeaders
                .Include(k => k.KotItems).ThenInclude(ki => ki.Item)
                .Where(k => k.GuestCheckInId == c.Id && k.Status != KotStatus.Cancelled)
                .OrderBy(k => k.CreatedAt)
                .ToListAsync();

            dto.KotBills = kots.Select(k => new GuestKotBillDto
            {
                KotId = k.Id,
                KotNo = k.KotNo,
                Subtotal = k.Subtotal,
                Tax = k.Tax,
                Total = k.Total,
                Status = k.Status.ToString(),
                CreatedAt = k.CreatedAt,
                Items = k.KotItems.Where(i => i.Status != KotItemStatus.Cancelled).Select(i => new GuestKotItemDto
                {
                    ItemName = i.Item?.ItemName ?? string.Empty,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    Amount = i.Amount
                }).ToList()
            }).ToList();

            dto.TotalKotAmount = kots.Sum(k => k.Total);
            dto.KotDue = kots.Where(k => k.Status != Domain.Enums.KotStatus.Billed).Sum(k => k.Total);
            dto.GrandTotal = c.TotalAmount + dto.TotalKotAmount;
            var advancePaid = c.Payments.Where(p => p.PaymentType == "Advance").Sum(p => p.Amount);
            var checkoutPaid = c.Payments.Where(p => p.PaymentType == "Checkout").Sum(p => p.Amount);
            var billedKotAmount = dto.TotalKotAmount - dto.KotDue;
            dto.AdvanceAmount = advancePaid;
            dto.CheckoutAmount = checkoutPaid;
            dto.BalanceAmount = dto.GrandTotal - advancePaid - checkoutPaid - billedKotAmount;
            if (dto.BalanceAmount < 0) dto.BalanceAmount = 0;

            if (!string.IsNullOrEmpty(c.GroupId))
            {
                var groupCheckIns = (await _repository.GetByGroupIdAsync(c.GroupId)).ToList();
                var primary = groupCheckIns.FirstOrDefault();
                if (primary != null)
                {
                    dto.GroupDetails = new GroupDetailDto
                    {
                        PrimaryGuestName = primary.GuestName,
                        PrimaryGuestPhone = primary.GuestPhone,
                        TotalGuests = primary.NumberOfGuests,
                        TotalRooms = groupCheckIns.Count,
                        Rooms = groupCheckIns.Select(g => new GroupRoomDto
                        {
                            CheckInId = g.Id,
                            CheckInNo = g.CheckInNo,
                            RoomId = g.RoomId,
                            RoomNo = g.Room?.RoomNo ?? string.Empty,
                            RoomTypeName = g.Room?.RoomType?.Name ?? string.Empty,
                            GuestName = g.GuestName,
                            GuestPhone = g.GuestPhone,
                            GuestAddress = g.GuestAddress,
                            IdProofType = g.IdProofType,
                            IdProofNumber = g.IdProofNumber,
                            IdProofImageUrl = g.IdProofImageUrl,
                            GuestPhotoUrl = g.GuestPhotoUrl,
                            NumberOfGuests = g.NumberOfGuests,
                            RoomRate = g.RoomRate,
                            TotalAmount = g.TotalAmount,
                            AdvanceAmount = g.AdvanceAmount,
                            BalanceAmount = g.BalanceAmount,
                            Status = g.Status.ToString(),
                            Payments = g.Payments.Select(p => new GuestCheckInPaymentDto
                            {
                                Id = p.Id,
                                PaymentMethod = p.PaymentMethod,
                                Amount = p.Amount,
                                PaymentType = p.PaymentType,
                                PaidAt = p.PaidAt
                            }).ToList(),
                            AdditionalGuests = g.AdditionalGuests.Select(ag => new AdditionalGuestResponseDto
                            {
                                Id = ag.Id,
                                GuestName = ag.GuestName,
                                GuestPhone = ag.GuestPhone,
                                GuestAddress = ag.GuestAddress,
                                IdProofType = ag.IdProofType,
                                IdProofNumber = ag.IdProofNumber,
                                IdProofImageUrl = ag.IdProofImageUrl,
                                GuestPhotoUrl = ag.GuestPhotoUrl
                            }).ToList()
                        }).ToList()
                    };
                }
            }

            return dto;
        }

        private async Task CreatePaymentJournalEntryAsync(GuestCheckIn checkIn, string paymentMethod, decimal amount, int? storeId, int? branchId)
        {
            var paymentLedger = await GetOrCreatePaymentLedgerAsync(paymentMethod, storeId, branchId);
            var revenueLedger = await GetOrCreateLedgerAsync("Room Revenue", SALES_ACCOUNT_GROUP, storeId, branchId);

            if (paymentLedger == null || revenueLedger == null)
                return;

            var voucherNo = await GenerateVoucherNoAsync(storeId, branchId);

            var journalEntry = new JournalEntry
            {
                StoreId = storeId,
                BranchId = branchId,
                VoucherNo = voucherNo,
                VoucherDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                Description = $"Room payment - {checkIn.CheckInNo} - {checkIn.GuestName}",
                ReferenceType = "RoomPayment",
                ReferenceId = checkIn.Id,
                CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = paymentLedger.Id,
                DebitAmount = amount,
                CreditAmount = 0,
                Narration = $"Room payment received - {paymentMethod} - {checkIn.CheckInNo}"
            });

            journalEntry.Details.Add(new JournalEntryDetail
            {
                LedgerId = revenueLedger.Id,
                DebitAmount = 0,
                CreditAmount = amount,
                Narration = $"Room Revenue - {checkIn.CheckInNo} - {checkIn.GuestName}"
            });

            _db.JournalEntries.Add(journalEntry);
            await _db.SaveChangesAsync();
        }

        private async Task<Ledger?> GetOrCreatePaymentLedgerAsync(string paymentMethod, int? storeId, int? branchId)
        {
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
                default:
                    ledgerTitle = paymentMethod;
                    accountGroupName = BANK_ACCOUNT_GROUP;
                    break;
            }

            return await GetOrCreateLedgerAsync(ledgerTitle, accountGroupName, storeId, branchId);
        }

        private async Task<Ledger?> GetOrCreateLedgerAsync(string title, string accountGroupName, int? storeId, int? branchId)
        {
            var ledger = await _db.Ledgers
                .Where(l => l.Title == title && l.AccountGroup != null && l.AccountGroup.StoreId == null && l.StoreId == storeId && l.BranchId == branchId)
                .FirstOrDefaultAsync();

            if (ledger != null)
                return ledger;

            var accountGroup = await _db.AccountGroups
                .FirstOrDefaultAsync(ag => ag.GroupName == accountGroupName && ag.StoreId == null);

            if (accountGroup == null)
                return null;

            var ledgerCode = await GenerateLedgerCodeAsync(storeId);

            ledger = new Ledger
            {
                StoreId = storeId,
                BranchId = branchId,
                Title = title,
                AccountGroupId = accountGroup.Id,
                LedgerCode = ledgerCode
            };

            _db.Ledgers.Add(ledger);
            await _db.SaveChangesAsync();

            return ledger;
        }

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
                    nextNumber = lastNumber + 1;
            }

            return $"JV-{nextNumber:D6}";
        }
    }
}
