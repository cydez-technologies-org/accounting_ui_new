using BillingManagementSystem.Application.Dtos.PriceList;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IPriceListService
    {
        Task<PriceListDto> CreateAsync(CreatePriceListDto dto);
        Task<List<PriceListDto>> GetByBranchAsync(int branchId);
        Task<List<PriceListNameDto>> GetPriceListNamesAsync(int branchId);
        Task<bool> DeleteAsync(int id);
    }
}
