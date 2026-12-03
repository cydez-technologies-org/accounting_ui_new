using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class CreateAdminManagerDto
    {
        [Required]
        public string FullName { get; set; } = string.Empty;

        [Phone]
        public string? Phone { get; set; }

        public string? CountryCode { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [Required]
        public string Role { get; set; } = "Administrator"; // Administrator or Manager

        [Required]
        public string Password { get; set; } = string.Empty;

        public string? State { get; set; }

        /// <summary>
        /// Optional referral/invite code of the user who referred this new user
        /// </summary>
        public string? ReferralCode { get; set; }
    }
}
