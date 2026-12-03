namespace BillingManagementSystem.Application.Dtos.Store
{
    public class StoreDto
    {
        public int Id { get; set; }
        public required string AdminId { get; set; }
        public required string StoreName { get; set; }
        public string? BusinessType { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? Address { get; set; }
        public string? State { get; set; }
        public string? GSTIN { get; set; }
        public string Country { get; set; } = "IN";
        public string TaxRegime { get; set; } = "GST";
        public string CurrencyCode { get; set; } = "INR";
        public string CurrencySymbol { get; set; } = "\u20b9";
        public string? Logo { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }
}
