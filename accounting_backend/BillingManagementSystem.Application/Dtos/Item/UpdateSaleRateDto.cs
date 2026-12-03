namespace BillingManagementSystem.Application.Dtos.Item
{
    /// <summary>
    /// A single entry in the bulk sale rate update.
    /// Set itemId + variantId=null  → updates the base item's SalesRate.
    /// Set variantId + itemId=null  → updates the variant's SaleRate.
    /// </summary>
    public class BulkSaleRateEntryDto
    {
        public int? ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal SaleRate { get; set; }
    }

    /// <summary>
    /// Request body for bulk sale rate update
    /// </summary>
    public class BulkUpdateSaleRateDto
    {
        public List<BulkSaleRateEntryDto> Items { get; set; } = new();
        public string? PriceListName { get; set; }
    }

    /// <summary>
    /// Result entry for each row processed in the bulk update
    /// </summary>
    public class BulkSaleRateResultDto
    {
        public int? ItemId { get; set; }
        public int? VariantId { get; set; }
        public bool Success { get; set; }
        public string? Error { get; set; }
    }
}
