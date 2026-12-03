using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    /// <summary>
    /// Partial-update payload for an existing user (PATCH).
    /// Every property is optional; only non-null values are applied.
    /// </summary>
    public class UpdateUserDto
    {
        [StringLength(100, MinimumLength = 2)]
        public string? FullName { get; set; }

        [EmailAddress]
        public string? Email { get; set; }

        [Phone]
        public string? Phone { get; set; }

        [MaxLength(5)]
        public string? CountryCode { get; set; }

        [Range(0, 100)]
        public decimal? IncentivePercentage { get; set; }

        public bool? IsActive { get; set; }
    }
}
