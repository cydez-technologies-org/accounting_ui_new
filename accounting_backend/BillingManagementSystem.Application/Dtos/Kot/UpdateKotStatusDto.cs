namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class UpdateKotStatusDto
    {
        /// <summary>
        /// Optional. Filter which KOT batches to update (e.g., ["KOT4-1", "KOT4-2"]).
        /// If empty or null, all batches in the KOT are updated.
        /// </summary>
        public List<string>? KotBatch { get; set; }

        /// <summary>Allowed values: "Pending", "InProgress", "Completed", "Cancelled"</summary>
        public string Status { get; set; } = string.Empty;
    }

    public class KotStatusResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
    }

    public class UpdateTakeawayStatusDto
    {
        /// <summary>Allowed values: "Pending", "Completed"</summary>
        public string TakeawayStatus { get; set; } = string.Empty;
    }

    public class TakeawayStatusResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public string TakeawayStatus { get; set; } = string.Empty;
    }

    public class UpdateDeliveryStatusDto
    {
        /// <summary>Allowed values: "Pending", "Completed"</summary>
        public string DeliveryStatus { get; set; } = string.Empty;
    }

    public class DeliveryStatusResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public string DeliveryStatus { get; set; } = string.Empty;
    }

    public class ChangeKotTableDto
    {
        /// <summary>New table number(s) to assign (e.g., ["T5"] or ["T5", "T6"])</summary>
        public required List<string> NewTableNo { get; set; }
    }

    public class ChangeKotTableResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public string? OldTableNo { get; set; }
        public string? NewTableNo { get; set; }
    }
}