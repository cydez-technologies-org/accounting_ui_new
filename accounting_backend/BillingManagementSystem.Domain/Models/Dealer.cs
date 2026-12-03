using System.ComponentModel.DataAnnotations;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class Dealer
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public required string DealerCompanyName { get; set; }

        [Required]
        [MaxLength(500)]
        public required string DealerAddress { get; set; }

        [Required]
        [EmailAddress]
        [MaxLength(150)]
        public required string Email { get; set; }

        [Required]
        [Phone]
        [MaxLength(20)]
        public required string PhoneNumber { get; set; }

        [Required]
        [MaxLength(100)]
        public required string Region { get; set; }

        [MaxLength(50)]
        public string? LicenseNumber { get; set; }

        [Required]
        [MaxLength(20)]
        public required string Status { get; set; } = "pending"; // active, inactive, pending

        // Business fields
        public int BillexLicenses { get; set; } = 1;
        
        [MaxLength(20)]
        public string? DealerId { get; set; } // Display ID like "DLR-001"

        // Multi-tenant field - belongs to Distributor
        public int? DistributorId { get; set; }

        // Audit fields
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime? UpdatedAt { get; set; }
        public string? CreatedBy { get; set; }
        public string? UpdatedBy { get; set; }

        // Navigation properties
        public ICollection<Executive>? Executives { get; set; }
    }
}
