namespace BillingManagementSystem.Application.Dtos.Reports
{
    public class CancellationReportItemDto
    {
        public DateTime Date { get; set; }
        public string Type { get; set; } = string.Empty;
        public string? InvoiceNumber { get; set; }
        public string? KotNo { get; set; }
        public string? ItemName { get; set; }
        public decimal CancelQuantity { get; set; }
        public decimal Amount { get; set; }
        public string? Reason { get; set; }
        public string? CancelledBy { get; set; }
    }
}
