namespace BillingManagementSystem.Application.Dtos.DeliveryItemNote
{
    public class DeliveryItemNoteDto
    {
        public int Id { get; set; }
        public string DINNumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string? Reason { get; set; }
        public string? Reference { get; set; }
        public int? LedgerId { get; set; }
        public string? LedgerTitle { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public List<DeliveryItemNoteItemDto> Items { get; set; } = new();
        public decimal GrandTotal { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class DeliveryItemNoteItemDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string? Unit { get; set; }
        public decimal WastageQty { get; set; }
        public decimal CurrentStock { get; set; }
        public decimal SalesRate { get; set; }
        public decimal TotalAmount { get; set; }
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
        public string? VariantName { get; set; }
    }

    public class DeliveryItemNoteReportDto
    {
        public int Id { get; set; }
        public string DINNumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string? Reason { get; set; }
        public string? Reference { get; set; }
        public int? LedgerId { get; set; }
        public string? LedgerTitle { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public List<DeliveryItemNoteItemDto> Items { get; set; } = new();
        public decimal GrandTotal { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class DeliveryItemNoteStockMovementDto
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public string DINNumber { get; set; } = string.Empty;
        public string? Reason { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public decimal WastageQty { get; set; }
        public decimal StockAfter { get; set; }
        public int? LedgerId { get; set; }
        public string? LedgerTitle { get; set; }
    }
}
