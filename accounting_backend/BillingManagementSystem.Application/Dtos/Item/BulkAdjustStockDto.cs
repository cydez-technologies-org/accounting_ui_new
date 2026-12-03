namespace BillingManagementSystem.Application.Dtos.Item
{
    /// <summary>
    /// A single entry in a bulk stock adjustment request.
    /// Set itemId + variantId=null  → adjusts base item stock (simple / Qty variant items).
    /// Set variantId + itemId=null  → adjusts Feature variant stock.
    /// NewQuantity is the target stock value; the system computes the difference automatically.
    /// </summary>
    public class StockAdjustmentEntryDto
    {
        public int? ItemId { get; set; }
        public int? VariantId { get; set; }

        /// <summary>The new absolute stock value (0 or more).</summary>
        public decimal NewQuantity { get; set; }
    }

    /// <summary>Request body for bulk stock adjustment</summary>
    public class BulkAdjustStockDto
    {
        public List<StockAdjustmentEntryDto> Items { get; set; } = new();
    }

    /// <summary>Result entry for each row processed</summary>
    public class StockAdjustmentResultDto
    {
        public int? ItemId { get; set; }
        public int? VariantId { get; set; }
        public bool Success { get; set; }
        public decimal? NewStock { get; set; }
        public string? Error { get; set; }
    }
}
