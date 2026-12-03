using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace BillingManagementSystem.Application.Dtos.Store
{
    /// <summary>
    /// DTO for creating a store along with its branches in a single request
    /// </summary>
    public class CreateStoreWithBranchesDto
    {
        [Required]
        [MaxLength(450)]
        public required string AdminId { get; set; }

        /// <summary>
        /// Store logo image file
        /// </summary>
        public IFormFile? Logo { get; set; }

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

        /// <summary>ISO 3166-1 alpha-2 country code e.g. "IN", "AE". Defaults to "IN".</summary>
        [MaxLength(10)]
        public string? Country { get; set; }

        /// <summary>
        /// List of branches to create for this store
        /// </summary>
        [Required]
        [MinLength(1, ErrorMessage = "At least one branch is required")]
        public List<StoreBranchDto> Branches { get; set; } = new();
    }

    /// <summary>
    /// Branch details for store creation
    /// </summary>
    public class StoreBranchDto
    {
        [Required]
        [MaxLength(200)]
        public required string BranchName { get; set; }

        [MaxLength(50)]
        public string? BranchType { get; set; }

        [MaxLength(50)]
        public string Status { get; set; } = "Active";

        [MaxLength(500)]
        public string? Address { get; set; }

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(100)]
        public string? State { get; set; }

        [MaxLength(10)]
        public string? Pincode { get; set; }

        /// <summary>
        /// Regional language code (e.g., en, hi, ml, ta)
        /// </summary>
        [MaxLength(10)]
        public string? RegionalLanguage { get; set; }

        /// <summary>
        /// Invoice prefix (e.g., "INV", "FAST", "BILL"). Defaults to "INV" if not provided.
        /// </summary>
        [MaxLength(20)]
        public string? InvoicePrefix { get; set; }

        /// <summary>
        /// Last invoice number used. Next invoice will be lastNumber + 1. Defaults to 0 if not provided.
        /// </summary>
        public int? InvoiceLastNumber { get; set; }

        /// <summary>
        /// Number of tables in this branch. Defaults to 0 if not provided.
        /// </summary>
        public int? TableCount { get; set; }
    }

    /// <summary>
    /// Response DTO for store with branches creation
    /// </summary>
    public class StoreWithBranchesResponseDto
    {
        public int StoreId { get; set; }
        public string StoreName { get; set; } = string.Empty;
        public string Country { get; set; } = "IN";
        public string TaxRegime { get; set; } = "GST";
        public string CurrencyCode { get; set; } = "INR";
        public string CurrencySymbol { get; set; } = "\u20b9";
        public List<BranchResponseDto> Branches { get; set; } = new();
    }

    public class BranchResponseDto
    {
        public int Id { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string? Status { get; set; }
        public string? InvoicePrefix { get; set; }
        public int InvoiceLastNumber { get; set; }
        public int TableCount { get; set; }
    }
}
