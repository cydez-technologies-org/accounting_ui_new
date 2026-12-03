using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.SubRack
{
    public class RackSubRacksDto
    {
        public int RackId { get; set; }
        public int? BranchId { get; set; }
        public string RackName { get; set; } = string.Empty;
        public int SubRackCount { get; set; }
        public List<SubRackDto> SubRacks { get; set; } = new();
    }
}
