namespace BillingManagementSystem.Application.Dtos.IceRack
{
    public class IceRackDto
    {
        public int RackId { get; set; }
        public int? BranchId { get; set; }
        public string RackName { get; set; } = string.Empty;
        public int SubRackCount { get; set; }
    }
}
