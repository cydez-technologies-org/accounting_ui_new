namespace BillingManagementSystem.Application.Dtos.KeyManagement
{
    public class DistributorKeyLedgerEntryDto
    {
        public int Id { get; set; }

        /// <summary>
        /// Unique ledger key ID (e.g. "KL-001")
        /// </summary>
        public string KeyLedgerId { get; set; } = string.Empty;

        public DateTime DateTime { get; set; }

        /// <summary>
        /// "Issued" for key purchases/top-ups, "Consumed" for deductions, "Adjustment" for manual adjustments
        /// </summary>
        public string Type { get; set; } = string.Empty;

        /// <summary>
        /// Dealer company name
        /// </summary>
        public string DealerName { get; set; } = string.Empty;

        public int DealerId { get; set; }

        /// <summary>
        /// Customer name (for consumed entries), "—" for issued/adjustment
        /// </summary>
        public string CustomerName { get; set; } = "—";

        /// <summary>
        /// Customer's business/company name (for consumed entries)
        /// </summary>
        public string CustomerBusiness { get; set; } = string.Empty;

        /// <summary>
        /// Positive for issued/adjustment, negative for consumed
        /// </summary>
        public int KeysIssued { get; set; }

        /// <summary>
        /// Individual key codes associated with this ledger entry
        /// </summary>
        public List<string> KeyCodes { get; set; } = new();

        /// <summary>
        /// Key type: "Commercial" or "Promotional"
        /// </summary>
        public string KeyType { get; set; } = "Commercial";
    }
}
