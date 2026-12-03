using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.OpeningStock
{
    public class OpeningStockDto
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public VariantType VariantType { get; set; }
        public decimal Quantity { get; set; }
        public decimal Cost { get; set; }
        public bool IsLocked { get; set; }
    }
}