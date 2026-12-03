using BillingManagementSystem.Application.Dtos.Subscription;

namespace BillingManagementSystem.Application.Dtos.Account
{
    public class LoginResponseDto
    {
        public required string Message { get; set; }
        public required string AccessToken { get; set; }
        public required string RefreshToken { get; set; }
        public required string UserId { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public required string Role { get; set; }
        public DateTime ExpiresAt { get; set; }
        public string? InviteCode { get; set; }
        public int ReferralCount { get; set; }

        // Branding info (from distributor)
        public string? CompanyName { get; set; }
        public string? LogoUrl { get; set; }

        // Branch-wise subscription info
        public List<BranchSubscriptionDto> BranchSubscriptions { get; set; } = new();
    }
}
