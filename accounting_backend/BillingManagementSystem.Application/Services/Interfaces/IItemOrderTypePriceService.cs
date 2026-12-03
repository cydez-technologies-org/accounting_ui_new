using BillingManagementSystem.Application.Dtos.Kot;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IItemOrderTypePriceService
    {
        Task<BulkPriceUpdateResultDto> BulkUpdatePricesAsync(BulkUpdateItemOrderTypePriceDto dto);
        Task<BulkPriceUpdateResultDto> BulkUpdateAllItemsPriceAsync(BulkUpdateAllItemsPriceDto dto);
        Task<List<ItemOrderTypePriceDto>> GetPricesByOrderTypeAsync(int orderTypeId, int? branchId = null);
        Task<ItemOrderTypePriceDto?> GetPriceAsync(int itemId, int orderTypeId, int? branchId = null);
        Task<bool> DeletePriceAsync(int id);
        Task<bool> DeletePricesByOrderTypeAsync(int orderTypeId, int? branchId = null);
    }
}
