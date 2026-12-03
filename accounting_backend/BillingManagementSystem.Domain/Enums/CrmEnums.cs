namespace BillingManagementSystem.Domain.Enums
{
    public enum CrmLeadPriorityLevel
    {
        Cold = 1,
        Mild = 2,
        Hot = 3
    }

    public enum CrmLeadInteractionType
    {
        Call = 1,
        WhatsApp = 3,
        SMS = 4,
        Email = 5,
        Meeting = 6,
        OnSiteVisit = 7,
        GoogleMeet = 8,
        Other = 9
    }

    public enum CrmTaskType
    {
        Meeting = 1,
        OnSiteVisit = 2,
        Call = 3,
        GoogleMeet = 4,
        Other = 5
    }

    public enum CrmTaskStatus
    {
        Pending = 1,
        Completed = 2,
        Cancelled = 3,
        InProgress = 4
    }
}
