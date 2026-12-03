using BillingManagementSystem.Application.Dtos.Pos;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ILaundryOrderService
    {
        Task<LaundryOrderResultDto> CreateLaundryOrderAsync(LaundryOrderDto dto);
        Task<IEnumerable<LaundryOrderListDto>> GetLaundryOrdersAsync(int? branchId, DateTime? fromDate, DateTime? toDate);
        Task<LaundryOrderDetailDto?> GetLaundryOrderByIdAsync(int id, int? branchId = null);
        Task<LaundryOrderResultDto> UpdateLaundryOrderAsync(int id, LaundryOrderDto dto);
        Task<LaundryOrderResultDto> UpdateStatusAsync(int id, string status);
        Task<LaundryOrderPagedResult> GetLaundryOrdersByStatusAsync(int? branchId, string[] statuses, int page, int pageSize);
        Task<LaundryOrderResultDto> DeleteLaundryOrderAsync(int id);
    }
}
