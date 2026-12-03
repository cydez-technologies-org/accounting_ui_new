using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace BillingManagementSystem.Application.Dtos.Store
{
    public class CreateStoreDto
    {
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

        [Required]
        [MaxLength(100)]
        public string State { get; set; } = string.Empty;

        [MaxLength(15)]
        public string? GSTIN { get; set; }

        public IFormFile? Logo { get; set; }
    }
}
