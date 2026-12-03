using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.GuestCheckIn;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IGuestCheckInService
    {
        Task<PaginatedResult<GuestCheckInDto>> GetAllAsync(int page, int pageSize, CheckInStatus? status = null, int? branchId = null, string? search = null, int? roomId = null);
        Task<GuestCheckInDto?> GetByIdAsync(int id);
        Task<GuestCheckInDto?> GetByRoomIdAsync(int roomId);
        Task<GuestCheckInDto?> GetByCheckInNoAsync(string checkInNo);
        Task<GuestCheckInDto> CreateAsync(CreateGuestCheckInDto dto);
        Task<GuestCheckInDto?> UpdateAsync(int id, UpdateGuestCheckInDto dto);
        Task<GuestCheckInDto?> AddPaymentAsync(int id, AddPaymentDto dto);
        Task<GuestCheckInDto?> CheckoutAsync(int id, CheckoutDto? dto = null);
        Task<GuestCheckInDto?> CancelAsync(int id);
        Task<string> GenerateCheckInNoAsync();
        Task<IEnumerable<GuestCheckInDto>> BulkCreateAsync(BulkCreateGuestCheckInDto dto);
        Task<PaginatedResult<GuestCheckInDto>> GetCheckInHistoryAsync(int branchId, DateTime? fromDate = null, DateTime? toDate = null, CheckInStatus? status = null, bool? advanceBooked = null, int page = 1, int pageSize = 20);
        Task<PaginatedResult<RoomInvoiceListDto>> GetRoomInvoicesAsync(int branchId, int page, int pageSize, string? search = null);
        Task<GuestCheckInDto?> GetByInvoiceNoAsync(string invoiceNo);
    }
}
