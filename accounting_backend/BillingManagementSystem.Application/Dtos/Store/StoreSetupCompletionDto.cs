namespace BillingManagementSystem.Application.Dtos.Store
{
    public class StoreSetupCompletionDto
    {
        public int Percentage { get; set; }
        public int CompletedFields { get; set; }
        public int TotalFields { get; set; }
        public List<SetupFieldStatus> Fields { get; set; } = [];
    }

    public class SetupFieldStatus
    {
        public required string Name { get; set; }
        public bool Completed { get; set; }
    }
}
