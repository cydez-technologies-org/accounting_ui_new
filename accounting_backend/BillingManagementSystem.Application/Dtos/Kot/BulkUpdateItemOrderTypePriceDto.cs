namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class BulkUpdateItemOrderTypePriceDto
    {
        public int OrderTypeId { get; set; }
        public int? BranchId { get; set; }
        public required List<ItemOrderTypePriceEntry> Items { get; set; }
    }

    public class ItemOrderTypePriceEntry
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal SalesRate { get; set; }
        public decimal MRP { get; set; }
        public decimal Tax { get; set; }
        public string? GSTType { get; set; }
        public bool SalesInclusive { get; set; }
    }

    public class BulkPriceUpdateResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int TotalItems { get; set; }
        public int Updated { get; set; }
        public int Created { get; set; }
        public int Errors { get; set; }
        public List<PriceUpdateDetail> Details { get; set; } = new();
    }

    public class PriceUpdateDetail
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty; // "created", "updated", "error"
        public string? Reason { get; set; }
    }

    public class BulkUpdateAllItemsPriceDto
    {
        public int OrderTypeId { get; set; }
        public int? BranchId { get; set; }

        /// <summary>
        /// Percentage to adjust the base SalesRate.
        /// E.g., 10 = +10% increase, -5 = 5% decrease, 0 = same as base price.
        /// </summary>
        public decimal AdjustmentPercent { get; set; }
    }

    public class ItemOrderTypePriceDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? VariantName { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public int OrderTypeId { get; set; }
        public string OrderTypeName { get; set; } = string.Empty;
        public decimal SalesRate { get; set; }
        public decimal MRP { get; set; }
        public decimal Tax { get; set; }
        public string? GSTType { get; set; }
        public bool SalesInclusive { get; set; }
        public decimal GstInSalesRate { get; set; }
        public decimal OriginalSalesRate { get; set; }
        public decimal OriginalMRP { get; set; }
    }
}
