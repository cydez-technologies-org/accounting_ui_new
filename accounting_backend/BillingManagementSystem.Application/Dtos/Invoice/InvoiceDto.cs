namespace BillingManagementSystem.Application.Dtos.Invoice
{
    public class InvoiceDto
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string InvoiceNumber { get; set; }
        public string Date { get; set; }
        public decimal TotalAmount { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public string? PaymentMethod { get; set; }
        public int? BranchId { get; set; }
        public int? KotId { get; set; }
        public string? TableName { get; set; }
        public string CreatedAt { get; set; } = string.Empty;
    }
}