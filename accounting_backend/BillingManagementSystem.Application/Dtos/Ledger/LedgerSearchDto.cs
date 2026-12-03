namespace BillingManagementSystem.Application.Dtos.Ledger
{
    public class LedgerSearchDto
    {
        public int Id { get; set; }
        public string Title { get; set; } = string.Empty;
        public string? LedgerCode { get; set; }
        public string? AccountGroupName { get; set; }
    }
}
