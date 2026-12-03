namespace BillingManagementSystem.Application.Dtos.Account
{
    public class CustomerInviteCodeDto
    {
        public string UserId { get; set; } = string.Empty;
        public string? FullName { get; set; }
        public string? InviteCode { get; set; }
        public int ReferralCount { get; set; }
        public List<ReferralDto> Referrals { get; set; } = new();
    }

    public class ReferralDto
    {
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public DateTime JoinedAt { get; set; }
    }
}
