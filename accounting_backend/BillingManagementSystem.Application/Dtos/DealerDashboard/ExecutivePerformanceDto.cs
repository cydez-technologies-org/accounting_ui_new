namespace BillingManagementSystem.Application.Dtos.DealerDashboard
{
    public class ExecutivePerformanceDto
    {
        public List<ExecutivePerformanceRow> Executives { get; set; } = new();
        public TopExecutiveDto? TopExecutive { get; set; }
    }

    public class ExecutivePerformanceRow
    {
        public int ExecutiveId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string Initials { get; set; } = string.Empty;
        public string? City { get; set; }
        public int Customers { get; set; }
        public int Active { get; set; }
        public decimal SalesMtd { get; set; }
        public int Conversions { get; set; }
    }

    public class TopExecutiveDto
    {
        public string Name { get; set; } = string.Empty;
        public decimal SalesMtd { get; set; }
    }
}
