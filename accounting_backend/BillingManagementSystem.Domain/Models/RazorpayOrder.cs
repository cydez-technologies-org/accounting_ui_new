using System;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class RazorpayOrder
    {
        public int Id { get; set; }
        public string RazorpayOrderId { get; set; } = string.Empty;
        public int Amount { get; set; } // in paise
        public string Currency { get; set; } = "INR";
        public string? Receipt { get; set; }
        public string? Status { get; set; }
        public string? PaymentId { get; set; }
        public string? Signature { get; set; }
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime? PaidAt { get; set; }
        public string? UserId { get; set; }
        public int? StoreId { get; set; }
        public int? PlanId { get; set; }
        public int? BranchId { get; set; }
        public string? DeviceId { get; set; }
    }
}
