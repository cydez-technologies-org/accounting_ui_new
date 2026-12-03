using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class RegisterDto
    {
        [Required]
        public string FullName { get; set; } = string.Empty;

        [Phone]
        public string? Phone { get; set; }

        public string? CountryCode { get; set; }

        [Required]
        [EmailAddress]
        public string Email { get; set; } = string.Empty;

        [DataType(DataType.Password)]
        public string? Password { get; set; }

        [DataType(DataType.Password)]
        [Compare("Password", ErrorMessage = "Passwords do not match.")]
        public string? ConfirmPassword { get; set; }

        [Required]
        public string Role { get; set; } = "Staff"; // Manager, Staff, Salesman or Waiter

        // Branch assignment for staff users (StoreId comes from authenticated admin's token)
        public int? BranchId { get; set; }

        public decimal IncentivePercentage { get; set; }

        // Optional referral/invite code from a dealer
        public string? ReferralCode { get; set; }
    }
}
