using BillingManagementSystem.Application.Dtos.StockAdjustment;

namespace BillingManagementSystem.Application.Services.StockAdjustment
{
    public interface IStockAdjustmentService
    {
        Task<List<StockAdjustmentListDto>> GetStockListAsync(int? storeId, int? branchId);
        Task SaveAdjustmentAsync(SaveStockAdjustmentRequest request, int? storeId, int? branchId, int userId);
        Task<List<StockAdjustmentHistoryDto>> GetHistoryAsync(int? storeId, int? branchId, DateTime? fromDate, DateTime? toDate);
    }

    public class StockAdjustmentHistoryDto
    {
        public int Id { get; set; }
        public DateTime AdjustmentDate { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public decimal PreviousStock { get; set; }
        public decimal NewStock { get; set; }
        public decimal Difference => NewStock - PreviousStock;
        public string Reason { get; set; } = string.Empty;
        public string AdjustedBy { get; set; } = string.Empty;
    }
}
