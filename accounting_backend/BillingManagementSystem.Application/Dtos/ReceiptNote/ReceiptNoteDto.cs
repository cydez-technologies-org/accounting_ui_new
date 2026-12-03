namespace BillingManagementSystem.Application.Dtos.ReceiptNote
{
    public class ReceiptNoteDto
    {
        public int Id { get; set; }
        public string RNNumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string? Reason { get; set; }
        public string? Reference { get; set; }
        public int? LedgerId { get; set; }
        public string? LedgerTitle { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public List<ReceiptNoteItemDto> Items { get; set; } = new();
        public decimal GrandTotal { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class ReceiptNoteItemDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? ImageUrl { get; set; }
        public string? Unit { get; set; }
        public decimal ReceiptQty { get; set; }
        public decimal CurrentStock { get; set; }
        public decimal SalesRate { get; set; }
        public decimal TotalAmount { get; set; }
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
        public string? VariantName { get; set; }
    }

    public class ReceiptNoteReportDto
    {
        public int Id { get; set; }
        public string RNNumber { get; set; } = string.Empty;
        public DateTime Date { get; set; }
        public string? Reason { get; set; }
        public string? Reference { get; set; }
        public int? LedgerId { get; set; }
        public string? LedgerTitle { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public List<ReceiptNoteItemDto> Items { get; set; } = new();
        public decimal GrandTotal { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ReceiptNoteStockMovementDto
    {
        public int Id { get; set; }
        public DateTime Date { get; set; }
        public string RNNumber { get; set; } = string.Empty;
        public string? Reason { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? Unit { get; set; }
        public decimal ReceiptQty { get; set; }
        public decimal StockAfter { get; set; }
        public int? LedgerId { get; set; }
        public string? LedgerTitle { get; set; }
    }
}
