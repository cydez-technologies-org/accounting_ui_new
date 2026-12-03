using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.StockAdjustment
{
    public class StockAdjustmentDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public VariantType VariantType { get; set; }
        public decimal SystemStock { get; set; }
        public decimal PhysicalStock { get; set; }
        public decimal Difference => PhysicalStock - SystemStock;
        public string? Reason { get; set; }
    }

    public class StockAdjustmentListDto
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public VariantType VariantType { get; set; }
        public decimal SystemStock { get; set; }
    }

    public class SaveStockAdjustmentRequest
    {
        public List<StockAdjustmentItemDto> Items { get; set; } = new();
        public DateTime AdjustmentDate { get; set; }
    }

    public class StockAdjustmentItemDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal PhysicalStock { get; set; }
        public string Reason { get; set; } = string.Empty;
    }
}
