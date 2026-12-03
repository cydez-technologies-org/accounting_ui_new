namespace BillingManagementSystem.Application.Dtos.StatementOfAccount
{
    public class StatementOfAccountTransactionDto
    {
        public int No { get; set; }
        public DateTime TransactionDate { get; set; }
        public string Particulars { get; set; } = string.Empty;
        public string VoucherType { get; set; } = string.Empty;
        public string VoucherNo { get; set; } = string.Empty;
        public string? Narration { get; set; }
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public decimal BalanceAmount { get; set; }
    }

    public class StatementOfAccountResponse
    {
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int? VendorId { get; set; }
        public string? VendorName { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public decimal OpeningBalance { get; set; }
        public decimal TotalDebit { get; set; }
        public decimal TotalCredit { get; set; }
        public decimal ClosingBalance { get; set; }
        public List<StatementOfAccountTransactionDto> Transactions { get; set; } = new();
    }
}
