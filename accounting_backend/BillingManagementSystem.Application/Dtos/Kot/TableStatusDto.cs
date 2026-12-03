namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class TableStatusDto
    {
        /// <summary>BranchTable primary key</summary>
        public int Id { get; set; }

        /// <summary>Table label, e.g. "T1", "T5"</summary>
        public string TableNo { get; set; } = string.Empty;

        /// <summary>Table display name</summary>
        public string TableName { get; set; } = string.Empty;

        /// <summary>e.g. "Dine in", "VIP"</summary>
        public string TableType { get; set; } = "Dine in";

        /// <summary>Empty | Occupied | OrderDelay | OrderServed | BillGenerated</summary>
        public string Status { get; set; } = "Empty";

        /// <summary>Total number of active KOTs on this table</summary>
        public int TotalKots { get; set; }

        /// <summary>All active KOTs on this table (ordered by creation time)</summary>
        public List<TableKotInfoDto> Kots { get; set; } = new();
    }

    public class TableKotInfoDto
    {
        public string KotNo { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public string CustomerName { get; set; } = "Walk-in";
        public int MinutesElapsed { get; set; }
        public DateTime CreatedAt { get; set; }
    }
}
