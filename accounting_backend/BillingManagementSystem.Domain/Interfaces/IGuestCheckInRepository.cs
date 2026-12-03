using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Domain.Interfaces
{
    public interface IGuestCheckInRepository
    {
        Task<(IEnumerable<GuestCheckIn> Items, int TotalCount)> GetAllAsync(int page, int pageSize, CheckInStatus? status = null, int? branchId = null, string? search = null, int? roomId = null);
        Task<GuestCheckIn?> GetByIdAsync(int id);
        Task<GuestCheckIn?> GetByRoomIdAsync(int roomId);
        Task<GuestCheckIn?> GetByCheckInNoAsync(string checkInNo);
        Task AddAsync(GuestCheckIn checkIn);
        Task UpdateAsync(GuestCheckIn checkIn);
        Task<string> GenerateCheckInNoAsync();
        Task<string> GenerateGroupIdAsync();
        Task<IEnumerable<GuestCheckIn>> GetByGroupIdAsync(string groupId);
    }
}
