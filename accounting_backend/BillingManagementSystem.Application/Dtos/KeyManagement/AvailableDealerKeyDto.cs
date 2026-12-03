namespace BillingManagementSystem.Application.Dtos.KeyManagement
{
    public class AvailableDealerKeyDto
    {
        public int Id { get; set; }
        public string KeyCode { get; set; } = string.Empty;
        public int? PlanId { get; set; }
        public string? PlanName { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
