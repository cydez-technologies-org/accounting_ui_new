using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Room;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services
{
    public class RoomService : IRoomService
    {
        private readonly IRoomRepository _repository;
        private readonly ITenantService _tenantService;

        public RoomService(IRoomRepository repository, ITenantService tenantService)
        {
            _repository = repository;
            _tenantService = tenantService;
        }

        // Room Types
        public async Task<IEnumerable<RoomTypeDto>> GetAllRoomTypesAsync()
        {
            var roomTypes = await _repository.GetAllRoomTypesAsync();
            return roomTypes.Select(MapToRoomTypeDto);
        }

        public async Task<RoomTypeDto?> GetRoomTypeByIdAsync(int id)
        {
            var roomType = await _repository.GetRoomTypeByIdAsync(id);
            return roomType == null ? null : MapToRoomTypeDto(roomType);
        }

        public async Task<RoomTypeDto> CreateRoomTypeAsync(CreateRoomTypeDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new ArgumentException("Room type name is required");

            var storeId = _tenantService.GetCurrentStoreId();

            var existing = await _repository.GetAllRoomTypesAsync();
            if (existing.Any(rt => rt.Name.Equals(dto.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("A room type with this name already exists");

            var roomType = new RoomType
            {
                StoreId = storeId,
                Name = dto.Name.Trim(),
                BaseRate = dto.BaseRate,
                HourRate = dto.HourRate,
                MaxOccupancy = dto.MaxOccupancy,
                Description = dto.Description
            };

            await _repository.AddRoomTypeAsync(roomType);
            return MapToRoomTypeDto(roomType);
        }

        public async Task<RoomTypeDto?> UpdateRoomTypeAsync(int id, UpdateRoomTypeDto dto)
        {
            var roomType = await _repository.GetRoomTypeByIdAsync(id);
            if (roomType == null) return null;

            if (string.IsNullOrWhiteSpace(dto.Name))
                throw new ArgumentException("Room type name is required");

            var existing = await _repository.GetAllRoomTypesAsync();
            if (existing.Any(rt => rt.Id != id && rt.Name.Equals(dto.Name.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("A room type with this name already exists");

            roomType.Name = dto.Name.Trim();
            roomType.BaseRate = dto.BaseRate;
            roomType.HourRate = dto.HourRate;
            roomType.MaxOccupancy = dto.MaxOccupancy;
            roomType.Description = dto.Description;
            roomType.IsActive = dto.IsActive;
            roomType.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _repository.UpdateRoomTypeAsync(roomType);
            return MapToRoomTypeDto(roomType);
        }

        public async Task<bool> DeleteRoomTypeAsync(int id)
        {
            var roomType = await _repository.GetRoomTypeByIdAsync(id);
            if (roomType == null) return false;

            await _repository.DeleteRoomTypeAsync(roomType);
            return true;
        }

        // Rooms
        public async Task<PaginatedResult<RoomDto>> GetAllRoomsAsync(int page, int pageSize, int? branchId = null, RoomStatus? status = null, int? roomTypeId = null, string? floor = null, string? search = null, DateTime? fromDate = null, DateTime? toDate = null)
        {
            var (rooms, totalCount) = await _repository.GetAllRoomsAsync(page, pageSize, branchId, status, roomTypeId, floor, search);
            var roomDtos = rooms.Select(MapToRoomDto).ToList();

            if (fromDate.HasValue && toDate.HasValue)
            {
                var roomIds = rooms.Select(r => r.Id).ToList();
                var overlappingCheckIns = await _repository.GetOverlappingCheckInsAsync(roomIds, fromDate.Value, toDate.Value);
                var checkInsByRoom = overlappingCheckIns.GroupBy(c => c.RoomId).ToDictionary(g => g.Key, g => g.ToList());

                var totalDays = (toDate.Value.Date - fromDate.Value.Date).Days + 1;

                foreach (var dto in roomDtos)
                {
                    var roomCheckIns = checkInsByRoom.GetValueOrDefault(dto.Id, new List<GuestCheckIn>());

                    var dates = new List<RoomDateDto>();
                    for (int i = 0; i < totalDays; i++)
                    {
                        var date = fromDate.Value.Date.AddDays(i);
                        var occupyingCheckIn = roomCheckIns.FirstOrDefault(c =>
                            c.CheckInDate.Date <= date && c.ExpectedCheckOutDate.Date >= date);
                        dates.Add(new RoomDateDto
                        {
                            Date = date.ToString("yyyy-MM-dd"),
                            IsAvailable = occupyingCheckIn == null,
                            GuestName = occupyingCheckIn?.GuestName
                        });
                    }

                    var availableDays = dates.Count(d => d.IsAvailable);
                    var occupiedDays = dates.Count(d => !d.IsAvailable);

                    dto.Availability = availableDays == totalDays ? "Available"
                        : availableDays == 0 ? "Occupied"
                        : "PartiallyAvailable";
                    dto.AvailableDays = availableDays;
                    dto.OccupiedDays = occupiedDays;
                    dto.TotalDays = totalDays;
                    dto.Dates = dates;

                    dto.Bookings = roomCheckIns.Select(c =>
                    {
                        var overlapFrom = c.CheckInDate.Date < fromDate.Value.Date ? fromDate.Value.Date : c.CheckInDate.Date;
                        var overlapTo = c.ExpectedCheckOutDate.Date > toDate.Value.Date ? toDate.Value.Date : c.ExpectedCheckOutDate.Date;
                        return new RoomBookingDto
                        {
                            CheckInId = c.Id,
                            GuestName = c.GuestName,
                            GuestPhone = c.GuestPhone,
                            CheckInDate = c.CheckInDate,
                            ExpectedCheckOutDate = c.ExpectedCheckOutDate,
                            OccupiedFrom = overlapFrom.ToString("yyyy-MM-dd"),
                            OccupiedTo = overlapTo.ToString("yyyy-MM-dd")
                        };
                    }).ToList();

                    // Set CheckInNo from the first booking for this date range
                    var firstCheckIn = roomCheckIns.FirstOrDefault();
                    dto.CheckInNo = firstCheckIn?.CheckInNo;
                }
            }
            else
            {
                // No date range: populate CheckInNo for today's active check-ins
                var today = DateTimeHelper.Now(_tenantService.GetCountryCode());
                var roomIds = rooms.Select(r => r.Id).ToList();
                var todayCheckIns = await _repository.GetOverlappingCheckInsAsync(roomIds, today, today);
                var checkInsByRoom = todayCheckIns.GroupBy(c => c.RoomId).ToDictionary(g => g.Key, g => g.ToList());

                foreach (var dto in roomDtos)
                {
                    var roomCheckIns = checkInsByRoom.GetValueOrDefault(dto.Id, new List<GuestCheckIn>());
                    var activeCheckIn = roomCheckIns
                        .Where(c => c.CheckInDate.Date <= today.Date)
                        .OrderByDescending(c => c.CheckInDate)
                        .FirstOrDefault();
                    dto.CheckInNo = activeCheckIn?.CheckInNo;
                }
            }

            return new PaginatedResult<RoomDto>
            {
                Data = roomDtos,
                Page = page,
                PageSize = pageSize,
                TotalCount = totalCount
            };
        }

        public async Task<RoomDto?> GetRoomByIdAsync(int id)
        {
            var room = await _repository.GetRoomByIdAsync(id);
            return room == null ? null : MapToRoomDto(room);
        }

        public async Task<RoomDto> CreateRoomAsync(CreateRoomDto dto)
        {
            if (string.IsNullOrWhiteSpace(dto.RoomNo))
                throw new ArgumentException("Room number is required");

            ValidateFloor(dto.Floor);

            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

            var existing = await _repository.GetRoomsByBranchAsync(branchId, null, null);
            if (existing.Any(r => r.RoomNo.Equals(dto.RoomNo.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("A room with this number already exists in this branch");

            var room = new Room
            {
                StoreId = storeId,
                BranchId = branchId,
                RoomTypeId = dto.RoomTypeId,
                RoomNo = dto.RoomNo.Trim(),
                Floor = dto.Floor,
                RateOverride = dto.RateOverride
            };

            await _repository.AddRoomAsync(room);

            var created = await _repository.GetRoomByIdAsync(room.Id);
            return MapToRoomDto(created!);
        }

        public async Task<IEnumerable<RoomDto>> BulkCreateRoomsAsync(BulkCreateRoomDto dto)
        {
            ValidateFloor(dto.Floor);

            var storeId = _tenantService.GetCurrentStoreId();
            var branchId = dto.BranchId ?? _tenantService.GetCurrentBranchId();

            var existing = await _repository.GetRoomsByBranchAsync(branchId, null, null);
            var existingNos = existing.Select(r => r.RoomNo.ToLower()).ToHashSet();

            var createdRooms = new List<RoomDto>();
            var skipped = new List<string>();

            for (int i = 0; i < dto.Count; i++)
            {
                var roomNo = $"{dto.Prefix}-{dto.StartNumber + i}";

                if (existingNos.Contains(roomNo.ToLower()))
                {
                    skipped.Add(roomNo);
                    continue;
                }

                var room = new Room
                {
                    StoreId = storeId,
                    BranchId = branchId,
                    RoomTypeId = dto.RoomTypeId,
                    RoomNo = roomNo,
                    Floor = dto.Floor,
                    RateOverride = dto.RateOverride
                };

                await _repository.AddRoomAsync(room);

                var created = await _repository.GetRoomByIdAsync(room.Id);
                createdRooms.Add(MapToRoomDto(created!));
            }

            if (createdRooms.Count == 0 && skipped.Count > 0)
                throw new ArgumentException($"All room numbers already exist: {string.Join(", ", skipped)}");

            return createdRooms;
        }

        public async Task<RoomDto?> UpdateRoomAsync(int id, UpdateRoomDto dto)
        {
            var room = await _repository.GetRoomByIdAsync(id);
            if (room == null) return null;

            if (string.IsNullOrWhiteSpace(dto.RoomNo))
                throw new ArgumentException("Room number is required");

            ValidateFloor(dto.Floor);

            var branchId = dto.BranchId ?? room.BranchId;

            var existing = await _repository.GetRoomsByBranchAsync(branchId, null, null);
            if (existing.Any(r => r.Id != id && r.RoomNo.Equals(dto.RoomNo.Trim(), StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("A room with this number already exists in this branch");

            room.BranchId = branchId;
            room.RoomTypeId = dto.RoomTypeId;
            room.RoomNo = dto.RoomNo.Trim();
            room.Floor = dto.Floor;
            room.RateOverride = dto.RateOverride;
            room.IsActive = dto.IsActive;
            room.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _repository.UpdateRoomAsync(room);

            var updated = await _repository.GetRoomByIdAsync(room.Id);
            return MapToRoomDto(updated!);
        }

        public async Task<RoomDto?> UpdateRoomStatusAsync(int id, UpdateRoomStatusDto dto)
        {
            var room = await _repository.GetRoomByIdAsync(id);
            if (room == null) return null;

            if (!Enum.TryParse<RoomStatus>(dto.Status, true, out var status))
                throw new ArgumentException("Invalid status. Valid values: Available, Occupied, Maintenance, CheckoutPending");

            room.Status = status;
            room.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _repository.UpdateRoomAsync(room);

            var updated = await _repository.GetRoomByIdAsync(room.Id);
            return MapToRoomDto(updated!);
        }

        public async Task<bool> DeleteRoomAsync(int id)
        {
            var room = await _repository.GetRoomByIdAsync(id);
            if (room == null) return false;

            await _repository.DeleteRoomAsync(room);
            return true;
        }

        public async Task<IEnumerable<string>> GetFloorsAsync(int? branchId = null)
        {
            return await _repository.GetFloorsAsync(branchId);
        }

        private static void ValidateFloor(string? floor)
        {
            if (!string.IsNullOrWhiteSpace(floor) && !floor.Trim().All(char.IsDigit))
                throw new ArgumentException("Floor must contain only numbers (e.g., 1, 2, 3)");
        }

        private static RoomTypeDto MapToRoomTypeDto(RoomType rt) => new()
        {
            Id = rt.Id,
            Name = rt.Name,
            BaseRate = rt.BaseRate,
            HourRate = rt.HourRate,
            MaxOccupancy = rt.MaxOccupancy,
            Description = rt.Description,
            IsActive = rt.IsActive,
            CreatedAt = rt.CreatedAt,
            UpdatedAt = rt.UpdatedAt
        };

        private static RoomDto MapToRoomDto(Room r) => new()
        {
            Id = r.Id,
            BranchId = r.BranchId,
            BranchName = r.Branch?.BranchName,
            RoomTypeId = r.RoomTypeId,
            RoomTypeName = r.RoomType?.Name ?? string.Empty,
            RoomNo = r.RoomNo,
            Floor = r.Floor,
            Status = r.Status.ToString(),
            Rate = r.RateOverride ?? r.RoomType?.BaseRate ?? 0,
            RateOverride = r.RateOverride,
            IsActive = r.IsActive,
            CreatedAt = r.CreatedAt,
            UpdatedAt = r.UpdatedAt
        };
    }
}
