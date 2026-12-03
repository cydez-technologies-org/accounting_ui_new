using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IRoomRepository
    {
        // Room Types
        Task<IEnumerable<RoomType>> GetAllRoomTypesAsync();
        Task<RoomType?> GetRoomTypeByIdAsync(int id);
        Task AddRoomTypeAsync(RoomType roomType);
        Task UpdateRoomTypeAsync(RoomType roomType);
        Task DeleteRoomTypeAsync(RoomType roomType);

        // Rooms
        Task<(IEnumerable<Room> Items, int TotalCount)> GetAllRoomsAsync(int page, int pageSize, int? branchId = null, RoomStatus? status = null, int? roomTypeId = null, string? floor = null, string? search = null);
        Task<IEnumerable<Room>> GetRoomsByBranchAsync(int? branchId = null, RoomStatus? status = null, int? roomTypeId = null);
        Task<Room?> GetRoomByIdAsync(int id);
        Task AddRoomAsync(Room room);
        Task UpdateRoomAsync(Room room);
        Task DeleteRoomAsync(Room room);
        Task<IEnumerable<string>> GetFloorsAsync(int? branchId = null);
        Task<IEnumerable<GuestCheckIn>> GetOverlappingCheckInsAsync(IEnumerable<int> roomIds, DateTime fromDate, DateTime toDate);
    }
}
