using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class Distributor
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)]
        public required string UserId { get; set; }

        [ForeignKey("UserId")]
        public ApplicationUser? User { get; set; }

        [Required]
        [MaxLength(200)]
        public required string CompanyName { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? PhoneNumber { get; set; }

        [MaxLength(100)]
        public string? Location { get; set; }

        [MaxLength(100)]
        public string? ContactPersonName { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? ContactPersonEmail { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? ContactPersonPhone { get; set; }

        [MaxLength(100)]
        public string? BusinessType { get; set; }

        [MaxLength(15)]
        public string? GSTIN { get; set; }

        [MaxLength(500)]
        public string? LogoUrl { get; set; }

        /// <summary>Domain assigned to this distributor, e.g. "distributor-a.com". Used for multi-tenant routing.</summary>
        [MaxLength(253)]
        public string? Domain { get; set; }

        public DateTime CreatedDate { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedDate { get; set; } = DateTimeHelper.IndianNow;
    }
}
