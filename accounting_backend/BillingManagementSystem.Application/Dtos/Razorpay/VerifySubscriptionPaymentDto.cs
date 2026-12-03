namespace BillingManagementSystem.Application.Dtos.Razorpay
{
    public class VerifySubscriptionPaymentDto
    {
        public string OrderId { get; set; } = string.Empty;
        public string PaymentId { get; set; } = string.Empty;
        public string Signature { get; set; } = string.Empty;
    }
}
