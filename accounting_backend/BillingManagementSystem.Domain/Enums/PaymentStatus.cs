namespace BillingManagementSystem.Domain.Enums
{
    public enum PaymentStatus
    {
        Unpaid = 0,      // No payment received (default for Credit sales)
        Partial = 1,     // Partial payment received
        Paid = 2,        // Fully paid
        NotApplicable = 3 // Cash/Card/UPI sales - paid at point of sale
    }
}
