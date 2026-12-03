namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class KotDetailDto
    {
        public int Id { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; } = string.Empty;
        public int? OrderTypeId { get; set; }
        public string? TableNo { get; set; }
        public string? KotNote { get; set; }
        public string? TaxType { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public decimal InvoiceDiscountPercent { get; set; }
        public decimal Discount { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? PaymentMethod { get; set; }
        public string PaymentStatus { get; set; } = string.Empty;
        public decimal CashGiven { get; set; }
        public decimal BalanceGiven { get; set; }
        public int? SalesHeaderId { get; set; }
        public int? GuestCheckInId { get; set; }
        public string? RoomNo { get; set; }
        public DateTime? BillDates { get; set; }
        public string? CreatedByUserId { get; set; }
        public string? WaiterId { get; set; }
        public string? WaiterName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<KotItemDetailDto> Items { get; set; } = new();
    }

    public class KotItemDetailDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string? KotBatch { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public int? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? GstType { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Multiplier { get; set; }
        public string? Note { get; set; }
        public string Status { get; set; } = "Pending";
    }
}
