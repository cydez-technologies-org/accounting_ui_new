namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class CancelKotItemDto
    {
        public int CancelQuantity { get; set; }
        public string? Reason { get; set; }
    }

    public class CancelKotItemResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotItemId { get; set; }
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public decimal RemainingQuantity { get; set; }
        public decimal CancelledQuantity { get; set; }
        public bool ItemRemoved { get; set; }
        public decimal KotSubtotal { get; set; }
        public decimal KotTax { get; set; }
        public decimal KotTotal { get; set; }
    }
}
