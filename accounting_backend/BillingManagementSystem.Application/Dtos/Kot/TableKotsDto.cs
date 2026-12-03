namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class TableKotsDto
    {
        public string TableNo { get; set; } = string.Empty;
        public string? TableName { get; set; }
        public int? BranchId { get; set; }
        public int TotalKots { get; set; }
        public List<TableKotDetailDto> Kots { get; set; } = new();
    }

    public class GenerateBillRequestDto
    {
        public int KotId { get; set; }
        public bool GenerateBillStatus { get; set; }
    }

    public class GenerateBillResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public bool GenerateBillStatus { get; set; }

        // Invoice/Bill details (populated when GenerateBillStatus = true)
        public int? SaleId { get; set; }
        public string? BillNo { get; set; }
        public string? PaymentStatus { get; set; }
        public string? CustomerName { get; set; }
        public int? CustomerId { get; set; }
        public string? TableNo { get; set; }
        public int? OrderTypeId { get; set; }
        public string? OrderTypeName { get; set; }
        public string? WaiterName { get; set; }
        public string? KotNote { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public decimal InvoiceDiscountPercent { get; set; }
        public decimal Discount { get; set; }
        public DateTime? BillDates { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<GenerateBillItemDto> Items { get; set; } = new();
    }

    public class GenerateBillItemDto
    {
        public int KotItemId { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? GstType { get; set; }
        public string? Note { get; set; }
        public string? KotBatch { get; set; }
    }

    public class GeneratedBillsDto
    {
        public int? BranchId { get; set; }
        public int TotalBills { get; set; }
        public List<TableKotDetailDto> Bills { get; set; } = new();
    }

    public class UnbilledKotsDto
    {
        public int? BranchId { get; set; }
        public int TotalKots { get; set; }
        public List<TableKotDetailDto> Kots { get; set; } = new();
    }

    public class TableKotDetailDto
    {
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public string? TableNo { get; set; }
        public string? TableName { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? KotNote { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int? OrderTypeId { get; set; }
        public string? OrderTypeName { get; set; }
        public string? WaiterName { get; set; }
        public DateTime CreatedAt { get; set; }
        public int MinutesElapsed { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public string KotType { get; set; } = string.Empty;
        public string PaymentStatus { get; set; } = string.Empty;
        public string? PaymentMethod { get; set; }
        public bool GenerateBillStatus { get; set; }
        public string? InvoiceNumber { get; set; }
        public string InvoiceStatus { get; set; } = "individual";
        public List<string>? MergedKot { get; set; }
        public List<TableKotItemDto> Items { get; set; } = new();
    }

    public class TableKotItemDto
    {
        public int KotItemId { get; set; }
        public int ItemId { get; set; }
        public int? CategoryId { get; set; }
        public string? Kotbatch { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? VariantName { get; set; }
        public string? Note { get; set; }
        public string Status { get; set; } = "Pending";
        public DateTime CreatedAt { get; set; }
    }
}
