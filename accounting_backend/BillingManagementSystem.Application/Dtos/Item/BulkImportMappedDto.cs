namespace BillingManagementSystem.Application.Dtos.Item
{
    public class BulkImportMappedDto
    {
        public List<int> BranchIds { get; set; } = new();
        public List<BulkImportItemDto> Items { get; set; } = new();
    }

    public class BulkImportItemDto
    {
        public string? ItemName { get; set; }
        public string? HsnCode { get; set; }
        public string? Barcode { get; set; }
        public string? RegionalName { get; set; }
        public string? Category { get; set; }
        public string? Manufacturer { get; set; }
        public string? Unit { get; set; }
        public string? Rack { get; set; }
        public decimal PurchaseRate { get; set; }
        public decimal SalesRate { get; set; }
        public decimal MRP { get; set; }
        public decimal Quantity { get; set; }
        public decimal GST { get; set; }
        public bool PurchaseInclusive { get; set; }
        public bool SalesInclusive { get; set; }
    }
}
