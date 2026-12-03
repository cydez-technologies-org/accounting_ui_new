using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Dealer
{
    public class CreateDealerDto
    {
        [Required]
        [MaxLength(200)]
        public string DealerCompanyName { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        public string DealerAddress { get; set; } = string.Empty;

        [Required]
        [EmailAddress]
        [MaxLength(150)]
        public string Email { get; set; } = string.Empty;

        [Required]
        [Phone]
        [MaxLength(20)]
        public string PhoneNumber { get; set; } = string.Empty;

        [Required]
        [MaxLength(100)]
        public string Region { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? LicenseNumber { get; set; }

        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = "pending";
        
        public int BillexLicenses { get; set; } = 1;

        public int? DistributorId { get; set; }
    }
}
