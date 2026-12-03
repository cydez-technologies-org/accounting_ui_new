using BillingManagementSystem.Application.Dtos.Pos;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IRentalSaleService
    {
        Task<RentalSaleResultDto> CreateRentalSaleAsync(RentalSaleDto dto);
        Task<IEnumerable<RentalSaleListDto>> GetRentalSalesAsync(int? branchId, DateTime? fromDate, DateTime? toDate);
        Task<RentalSalePagedResult> GetRentalSalesPendingAsync(int? branchId, int page, int pageSize);
        Task<RentalSalePagedResult> GetRentalSalesCompletedAsync(int? branchId, int page, int pageSize);
        Task<IEnumerable<RentalSaleListDto>> GetRentalSaleInvoicesAsync(int? branchId, DateTime? fromDate, DateTime? toDate);
        Task<RentalSaleDetailDto?> GetRentalSaleByReferenceNoAsync(string referenceNo, int? branchId = null);
        Task<RentalSaleResultDto> UpdateRentalSaleAsync(int id, RentalSaleDto dto);
    }
}
