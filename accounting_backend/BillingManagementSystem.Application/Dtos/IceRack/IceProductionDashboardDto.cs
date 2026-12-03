using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.IceRack
{
    public class IceProductionDashboardDto
    {
        public int RackId { get; set; }
        public int? BranchId { get; set; }
        public string RackName { get; set; } = string.Empty;
        public List<DashboardSubRackDto> SubRacks { get; set; } = new();
    }

    public class DashboardSubRackDto
    {
        public int SubRackId { get; set; }
        public string SubRackName { get; set; } = string.Empty;
        public string SubRackColor { get; set; } = string.Empty;
        public string SubRackStatus { get; set; } = string.Empty;
        public int Stage { get; set; }

        // Remaining time until half production; null once half production is reached.
        [JsonPropertyName("halfProductionwaitingHour")]
        public string? HalfProductionWaitingHour { get; set; }

        // Remaining time until full production; null once full production is reached.
        [JsonPropertyName("fullProductionwaitingHour")]
        public string? FullProductionWaitingHour { get; set; }
    }
}
