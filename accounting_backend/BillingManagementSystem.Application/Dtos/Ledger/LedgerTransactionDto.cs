namespace BillingManagementSystem.Application.Dtos.Ledger
{
    public class LedgerTransactionDto
    {
        public int No { get; set; }
        public DateTime InvoiceDate { get; set; }
        public string Particular { get; set; } = string.Empty;
        public string InvoiceType { get; set; } = string.Empty;
        public string InvoiceNumber { get; set; } = string.Empty;
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public decimal BalanceAmount { get; set; }
    }

    public class LedgerTransactionResponse
    {
        public int LedgerId { get; set; }
        public string LedgerTitle { get; set; } = string.Empty;
        public string AccountGroupName { get; set; } = string.Empty;
        public decimal OpeningBalance { get; set; }
        public decimal ClosingBalance { get; set; }
        public List<LedgerTransactionDto> Transactions { get; set; } = new();
    }
}
