namespace BillingManagementSystem.Application.Dtos.Pos
{
    public class SerialNumberTrackingResponse
    {
        public bool Success { get; set; }
        public string? Message { get; set; }
        public List<SerialNumberTrackingDto> Data { get; set; } = new();
    }

    public class SerialNumberTrackingDto
    {
        public string SerialNumber { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string PartyName { get; set; } = string.Empty;
        public string OrderType { get; set; } = string.Empty; // "Purchase", "Sale", "Local Sale", "Purchase Return", "Sales Return"
        public string InvoiceNo { get; set; } = string.Empty;
        public string? DateOfPurchase { get; set; }
        public string? DateOfSale { get; set; }
        public string? DateOfPurchaseReturn { get; set; }
        public string? DateOfSaleReturn { get; set; }
        public decimal Amount { get; set; }
    }
}
