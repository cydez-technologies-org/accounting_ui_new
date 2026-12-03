namespace BillingManagementSystem.Application.Dtos.DealerDashboard
{
    public class RecentActivityDto
    {
        public List<ActivityItem> Activities { get; set; } = new();
    }

    public class ActivityItem
    {
        /// <summary>
        /// Type of activity: "new_customer", "subscription_activated", "subscription_expired", "trial_started"
        /// </summary>
        public string Type { get; set; } = string.Empty;
        public string Message { get; set; } = string.Empty;
        public DateTime Timestamp { get; set; }
        public string? ExecutiveName { get; set; }
    }
}
