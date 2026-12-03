namespace BillingManagementSystem.Application.Dtos.KeyManagement
{
    public class DealerKeySummaryDto
    {
        public int DealerId { get; set; }
        public string DealerCompanyName { get; set; } = string.Empty;
        public string KeyId { get; set; } = string.Empty;
        public int TotalKeysPurchased { get; set; }
        public int TotalKeysUsed { get; set; }
        public int AvailableKeys { get; set; }
        public decimal TotalAmountPaid { get; set; }
        public int TotalTransactions { get; set; }
    }
}
