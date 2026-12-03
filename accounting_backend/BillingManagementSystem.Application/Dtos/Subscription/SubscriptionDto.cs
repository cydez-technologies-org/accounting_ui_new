namespace BillingManagementSystem.Application.Dtos.Subscription
{
    public class SubscriptionDto
    {
        public int Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string? UserName { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public int? PlanId { get; set; } // null for trial subscriptions
        public string? PlanName { get; set; }
        public string? PlanType { get; set; } // "Online" or "Offline"
        public string? RazorpayOrderId { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime StartDate { get; set; }
        public DateTime EndDate { get; set; }
        public int RemainingDays { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? ActivatedAt { get; set; }
        public DateTime? ExpiredAt { get; set; }
        public string? DeviceId { get; set; } // Populated for Offline plans
    }

    public class BranchSubscriptionDto
    {
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public bool HasActiveSubscription { get; set; }
        public SubscriptionDto? ActiveSubscription { get; set; }
        public SubscriptionDto? QueuedSubscription { get; set; }
        public bool IsExpiringSoon { get; set; }
        public int DaysUntilExpiry { get; set; }
    }

    public class SubscriptionStatusDto
    {
        public List<BranchSubscriptionDto> BranchSubscriptions { get; set; } = new();
    }
}
