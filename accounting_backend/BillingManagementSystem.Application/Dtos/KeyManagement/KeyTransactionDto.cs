namespace BillingManagementSystem.Application.Dtos.KeyManagement
{
    public class KeyTransactionDto
    {
        public int Id { get; set; }
        public string? TransactionId { get; set; }
        public int DealerId { get; set; }
        public string DealerCompanyName { get; set; } = string.Empty;
        public int DistributorId { get; set; }
        public string DistributorCompanyName { get; set; } = string.Empty;
        public decimal AmountPaid { get; set; }
        public int KeysPurchased { get; set; }
        public string KeyType { get; set; } = "Commercial";
        public string? Notes { get; set; }
        public DateTime TransactionDate { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime? UpdatedAt { get; set; }

        /// <summary>
        /// Unique codes for each key issued in this transaction
        /// </summary>
        public List<string> KeyCodes { get; set; } = new();
    }
}
