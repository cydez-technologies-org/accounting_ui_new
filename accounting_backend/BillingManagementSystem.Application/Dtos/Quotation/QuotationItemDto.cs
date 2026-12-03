namespace BillingManagementSystem.Application.Dtos.Quotation
{
    public class QuotationItemDto
    {
        public int Id { get; set; }
        public int QuotationId { get; set; }
        public int ItemId { get; set; }
        public string? ItemName { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Multiplier { get; set; } = 1;
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public bool SerialNumberAvailable { get; set; }
        public List<string>? SerialNumbers { get; set; }
    }
}