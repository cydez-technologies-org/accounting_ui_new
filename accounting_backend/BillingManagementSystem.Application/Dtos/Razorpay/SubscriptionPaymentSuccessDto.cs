namespace BillingManagementSystem.Application.Dtos.Razorpay
{
    public class SubscriptionPaymentSuccessDto
    {
        public string OrderId { get; set; } = string.Empty;
        public string Status { get; set; } = "success";
    }
}
