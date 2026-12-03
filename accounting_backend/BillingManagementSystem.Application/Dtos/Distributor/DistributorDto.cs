namespace BillingManagementSystem.Application.Dtos.Distributor
{
    public class DistributorDto
    {
        public int Id { get; set; }
        public string CompanyName { get; set; } = string.Empty;
        public string? Address { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public string? Location { get; set; }
        public string? ContactPersonName { get; set; }
        public string? ContactPersonEmail { get; set; }
        public string? ContactPersonPhone { get; set; }
        public string? BusinessType { get; set; }
        public string? GSTIN { get; set; }
        public string? Domain { get; set; }
        public string? LogoUrl { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime UpdatedDate { get; set; }
        public int DealerCount { get; set; }
        public int CustomerCount { get; set; }
    }
}
