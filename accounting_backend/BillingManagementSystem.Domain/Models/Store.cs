using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class Store
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)]
        public required string AdminId { get; set; }

        [Required]
        [MaxLength(200)]
        public required string StoreName { get; set; }

        [MaxLength(100)]
        public string? BusinessType { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? Phone { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [MaxLength(100)]
        public string? City { get; set; }

        [Required]
        [MaxLength(100)]
        public string State { get; set; } = string.Empty;

        [MaxLength(15)]
        public string? GSTIN { get; set; }

        /// <summary>ISO 3166-1 alpha-2 country code e.g. "IN", "AE". Defaults to "IN".</summary>
        [MaxLength(10)]
        public string Country { get; set; } = "IN";

        /// <summary>"GST", "VAT", or "SST"</summary>
        [MaxLength(10)]
        public string TaxRegime { get; set; } = "GST";

        [MaxLength(10)]
        public string CurrencyCode { get; set; } = "INR";

        [MaxLength(10)]
        public string CurrencySymbol { get; set; } = "\u20b9";

        [MaxLength(500)]
        public string? Logo { get; set; } // Path to logo image

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
