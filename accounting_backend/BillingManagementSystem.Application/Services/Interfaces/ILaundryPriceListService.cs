using BillingManagementSystem.Application.Dtos.LaundryPriceList;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ILaundryPriceListService
    {
        Task<LaundryPriceListDto> CreateAsync(CreateLaundryPriceListDto dto);
        Task<List<LaundryPriceListDto>> GetByBranchAsync(int branchId);
        Task<List<LaundryPriceListNameDto>> GetPriceListNamesAsync(int branchId);
        Task<bool> DeleteAsync(int id);
    }
}
