using BillingManagementSystem.Application.Dtos.Kot;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IKotSaleService
    {
        Task<KotResultDto> GenerateKotAsync(GenerateKotDto dto);
        Task<KotResultDto> QuickBillAsync(KotSaleDto dto);
        Task<KotResultDto> QuickBillDeliveryAsync(KotSaleDto dto);
        Task<KotDetailDto?> GetByKotNoAsync(string kotNo);
        Task<List<TableStatusDto>> GetTableStatusesAsync(int tableCount, int? branchId = null);
        Task<TableKotsDto> GetKotsByTableAsync(string tableNo, int? branchId = null);
        Task<KotItemStatusResultDto> UpdateKotItemStatusAsync(int kotItemId, string status);
        Task<KotStatusResultDto> UpdateKotStatusAsync(int kotId, string status, List<string>? kotBatch = null);
        Task<KotResultDto> AddItemsToKotAsync(int kotId, AddKotItemsDto dto);
        Task<CancelKotItemResultDto> CancelKotItemAsync(int kotItemId, CancelKotItemDto dto);
        Task<GenerateBillResultDto> GenerateBillAsync(GenerateBillRequestDto dto);
        Task<GeneratedBillsDto> GetGeneratedBillsAsync(int? branchId = null);
        Task<UnbilledKotsDto> GetUnbilledKotsAsync(int branchId, DateTime? fromDate = null, DateTime? toDate = null);
        Task<KotSettleResultDto> SettleBillAsync(KotSettleBillDto dto);
        Task<KotStatusResultDto> DeleteKotAsync(int kotId);
        Task<MergeKotsResultDto> MergeKotsAsync(MergeKotsDto dto);
        Task<MergeKotsResultDto> UnmergeKotsAsync(int kotId);
        Task<List<QuickBillListDto>> GetAllQuickBillsAsync(int? branchId = null);
        Task<List<QuickBillListDto>> GetAllQuickBillsTakeawayAsync(int? branchId = null);
        Task<QuickBillListDto?> GetQuickBillTakeawayByIdAsync(int id);
        Task<List<QuickBillListDto>> GetAllQuickBillsDeliveryAsync(int? branchId = null);
        Task<QuickBillListDto?> GetQuickBillDeliveryByIdAsync(int id);
        Task<TakeawayStatusResultDto> UpdateTakeawayStatusAsync(int kotId, string takeawayStatus);
        Task<DeliveryStatusResultDto> UpdateDeliveryStatusAsync(int kotId, string deliveryStatus);
        Task<ChangeKotTableResultDto> ChangeTableAsync(int kotId, ChangeKotTableDto dto);
        Task<EditKotItemPriceResultDto> EditKotItemPriceAsync(EditKotItemPriceDto dto);
    }
}
