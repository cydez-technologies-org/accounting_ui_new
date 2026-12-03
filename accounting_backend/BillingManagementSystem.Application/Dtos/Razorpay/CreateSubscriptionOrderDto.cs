namespace BillingManagementSystem.Application.Dtos.Razorpay
{
    public class CreateSubscriptionOrderDto
    {
        public int Amount { get; set; }
        public string? Receipt { get; set; }
        public int? PlanId { get; set; }
        public int? BranchId { get; set; }
        public string? DeviceId { get; set; } // Required for Offline plan type
    }
}
