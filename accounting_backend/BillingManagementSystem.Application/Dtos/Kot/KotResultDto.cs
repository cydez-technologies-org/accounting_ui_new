using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class KotResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public string? InvoiceNumber { get; set; }
        public int? SaleId { get; set; }
        public decimal Total { get; set; }
        public decimal CashGiven { get; set; }
        public decimal BalanceGiven { get; set; }
    }

    public class QuickBillListDto
    {
        public int Id { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int? OrderTypeId { get; set; }
        public string? OrderTypeName { get; set; }
        public string? KotNote { get; set; }
        public string? TaxType { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public decimal DeliveryCharge { get; set; }
        public decimal InvoiceDiscountPercent { get; set; }
        public decimal Discount { get; set; }
        public string? PaymentMethod { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public decimal CashGiven { get; set; }
        public decimal BalanceGiven { get; set; }
        public int? SalesHeaderId { get; set; }
        public string? InvoiceNumber { get; set; }
        public DateTime? BillDates { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? TakeawayStatus { get; set; }
        [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)]
        public string? DeliveryStatus { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<KotItemDetailDto> Items { get; set; } = new();
    }
}
