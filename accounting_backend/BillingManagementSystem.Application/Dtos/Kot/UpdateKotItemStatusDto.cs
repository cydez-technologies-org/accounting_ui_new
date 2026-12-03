namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class UpdateKotItemStatusDto
    {
        /// <summary>Allowed values: "Pending", "Served"</summary>
        public string Status { get; set; } = string.Empty;
    }

    public class KotItemStatusResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int KotItemId { get; set; }
        public int KotId { get; set; }
        public string KotNo { get; set; } = string.Empty;
        public string KotStatus { get; set; } = string.Empty;
        public bool AllItemsServed { get; set; }
    }
}
