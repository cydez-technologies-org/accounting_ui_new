namespace BillingManagementSystem.Domain.Enums
{
    public enum InvoiceStatus
    {
        Unknown = 0,          // Default/not set (for existing records)
        Active = 1,           // Invoice is active, no returns
        PartiallyReturned = 2, // Some items have been returned
        FullyReturned = 3,     // All items have been returned
        Cancelled = 4          // Invoice voided (e.g. online order cancelled after POS conversion)
    }
}
