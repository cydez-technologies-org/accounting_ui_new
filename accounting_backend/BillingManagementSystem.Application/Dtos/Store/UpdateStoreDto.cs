using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace BillingManagementSystem.Application.Dtos.Store
{
    public class UpdateStoreDto
    {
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
        public string? State { get; set; }

        [MaxLength(15)]
        public string? GSTIN { get; set; }

        /// <summary>ISO 3166-1 alpha-2 country code e.g. "IN", "AE". If changed, TaxRegime and Currency are re-derived.</summary>
        [MaxLength(10)]
        public string? Country { get; set; }

        public IFormFile? Logo { get; set; }
    }
}
