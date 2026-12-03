namespace BillingManagementSystem.Application.Dtos.KeyManagement
{
    public class KeyLedgerEntryDto
    {
        public int Id { get; set; }

        /// <summary>
        /// "topup" for key purchases, "deducted" for key usage/consumption
        /// </summary>
        public string Type { get; set; } = string.Empty;

        public DateTime DateTime { get; set; }

        /// <summary>
        /// Customer name for deductions, "—" for top-ups
        /// </summary>
        public string Customer { get; set; } = "—";

        /// <summary>
        /// Transaction ID (KT-XXXXX) for top-ups, or assignment reference for deductions
        /// </summary>
        public string ActivationId { get; set; } = string.Empty;

        /// <summary>
        /// Amount paid (top-up) or total cost (deduction)
        /// </summary>
        public decimal Amount { get; set; }

        /// <summary>
        /// Positive for top-ups, negative for deductions
        /// </summary>
        public int KeysDelta { get; set; }

        /// <summary>
        /// Running balance after this entry (0 if not computed)
        /// </summary>
        public int BalanceAfter { get; set; }

        public string Status { get; set; } = "Completed";

        public string Notes { get; set; } = string.Empty;

        /// <summary>
        /// Individual key codes associated with this ledger entry
        /// </summary>
        public List<string> KeyCodes { get; set; } = new();
    }
}
