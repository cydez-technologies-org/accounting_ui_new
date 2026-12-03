namespace BillingManagementSystem.Application.Dtos.Item
{
    public class AutoBarcodeSetupResultDto
    {
        public int BranchId { get; set; }
        public int TotalItems { get; set; }
        public int UpdatedItems { get; set; }
        public int SkippedItems { get; set; }
        public string BarcodePrefix { get; set; } = "BAR";
        public int NextStartingNumber { get; set; }
    }
}