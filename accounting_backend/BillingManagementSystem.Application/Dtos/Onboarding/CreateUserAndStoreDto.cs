using System.ComponentModel.DataAnnotations;
using BillingManagementSystem.Application.Dtos.Store;
using Microsoft.AspNetCore.Http;

namespace BillingManagementSystem.Application.Dtos.Onboarding
{
    /// <summary>
    /// Combined payload to create a user (admin/manager) and set up their store in one call.
    /// Flow: Fill fields → send OTP to email → enter OTP + password → submit.
    /// </summary>
    public class CreateUserAndStoreDto
    {
        // ── User fields ──

        [Required]
        [MaxLength(200)]
        public string FullName { get; set; } = string.Empty;

        [Phone]
        public string? Phone { get; set; }

        public string? CountryCode { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? State { get; set; }

        [Required]
        public string Role { get; set; } = "Administrator";

        /// <summary>
        /// OTP received on email (6-digit). Must be verified before account creation.
        /// </summary>
        [Required]
        [MaxLength(6)]
        public string Otp { get; set; } = string.Empty;

        [Required]
        [MinLength(6, ErrorMessage = "Password must be at least 6 characters")]
        public string Password { get; set; } = string.Empty;

        [Required]
        [Compare("Password", ErrorMessage = "Passwords do not match")]
        public string ConfirmPassword { get; set; } = string.Empty;

        // Optional referral/invite code from a dealer
        public string? ReferralCode { get; set; }

        /// <summary>
        /// ISO 3166-1 alpha-2 country code e.g. "IN", "AE", "GB". Defaults to "IN" if not provided.
        /// </summary>
        public string? Country { get; set; }

        // ── Store fields (all optional – defaults applied server-side) ──

        public IFormFile? Logo { get; set; }

        /// <summary>
        /// If not provided, defaults to FullName.
        /// </summary>
        [MaxLength(200)]
        public string? StoreName { get; set; }

        [MaxLength(100)]
        public string? BusinessType { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? StorePhone { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? StoreEmail { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [MaxLength(15)]
        public string? GSTIN { get; set; }

        [Required]
        [MinLength(1, ErrorMessage = "At least one branch is required")]
        public List<StoreBranchDto> Branches { get; set; } = new();
    }
}