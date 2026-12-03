namespace BillingManagementSystem.Application.Dtos.Item
{
    public class BulkLaundryRateEntryDto
    {
        public int? ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal LaundryRate { get; set; }
    }

    public class BulkUpdateLaundryRateDto
    {
        public List<BulkLaundryRateEntryDto> Items { get; set; } = new();
        public string? PriceListName { get; set; }
    }

    public class BulkLaundryRateResultDto
    {
        public int? ItemId { get; set; }
        public int? VariantId { get; set; }
        public bool Success { get; set; }
        public string? Error { get; set; }
    }
}
