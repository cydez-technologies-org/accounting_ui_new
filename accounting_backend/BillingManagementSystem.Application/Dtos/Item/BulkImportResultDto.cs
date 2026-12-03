namespace BillingManagementSystem.Application.Dtos.Item
{
    public class BulkImportResultDto
    {
        public int TotalRows { get; set; }
        public int Imported { get; set; }
        public int Skipped { get; set; }
        public int Errors { get; set; }
        public List<BulkImportRowDetail> Details { get; set; } = new();
    }

    public class BulkImportRowDetail
    {
        public int Row { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty; // "imported", "skipped", "error"
        public string? Reason { get; set; }
    }
}
