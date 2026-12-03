namespace BillingManagementSystem.Application.Dtos.Dealer
{
    public class DealerDto
    {
        public int Id { get; set; }
        public string? DealerId { get; set; } // Display ID like "DLR-001"
        public string DealerCompanyName { get; set; } = string.Empty;
        public string DealerAddress { get; set; } = string.Empty;
        public string Email { get; set; } = string.Empty;
        public string PhoneNumber { get; set; } = string.Empty;
        public string Region { get; set; } = string.Empty;
        public string LicenseNumber { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int BillexLicenses { get; set; } = 1;
        public string? InviteCode { get; set; }
        public int? DistributorId { get; set; }
        public string? DistributorName { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }
    }
}
