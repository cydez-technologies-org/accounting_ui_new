using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Room;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IRoomService
    {
        // Room Types
        Task<IEnumerable<RoomTypeDto>> GetAllRoomTypesAsync();
        Task<RoomTypeDto?> GetRoomTypeByIdAsync(int id);
        Task<RoomTypeDto> CreateRoomTypeAsync(CreateRoomTypeDto dto);
        Task<RoomTypeDto?> UpdateRoomTypeAsync(int id, UpdateRoomTypeDto dto);
        Task<bool> DeleteRoomTypeAsync(int id);

        // Rooms
        Task<PaginatedResult<RoomDto>> GetAllRoomsAsync(int page, int pageSize, int? branchId = null, RoomStatus? status = null, int? roomTypeId = null, string? floor = null, string? search = null, DateTime? fromDate = null, DateTime? toDate = null);
        Task<RoomDto?> GetRoomByIdAsync(int id);
        Task<RoomDto> CreateRoomAsync(CreateRoomDto dto);
        Task<IEnumerable<RoomDto>> BulkCreateRoomsAsync(BulkCreateRoomDto dto);
        Task<RoomDto?> UpdateRoomAsync(int id, UpdateRoomDto dto);
        Task<RoomDto?> UpdateRoomStatusAsync(int id, UpdateRoomStatusDto dto);
        Task<bool> DeleteRoomAsync(int id);
        Task<IEnumerable<string>> GetFloorsAsync(int? branchId = null);
    }
}
