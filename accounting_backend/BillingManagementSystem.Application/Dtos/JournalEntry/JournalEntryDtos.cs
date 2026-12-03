namespace BillingManagementSystem.Application.Dtos.JournalEntry
{
    public class JournalEntryDetailDto
    {
        public int LedgerId { get; set; }
        public string LedgerName { get; set; } = string.Empty;
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public string? Narration { get; set; }
    }

    public class JournalEntryDto
    {
        public int Id { get; set; }
        public string VoucherNo { get; set; } = string.Empty;
        public DateTime VoucherDate { get; set; }
        public string? Description { get; set; }
        public string? ReferenceType { get; set; }
        public int? ReferenceId { get; set; }
        public List<JournalEntryDetailDto> Details { get; set; } = new();
    }

    public class CreateJournalEntryDetailDto
    {
        public int LedgerId { get; set; }
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public string? Narration { get; set; }
    }

    public class CreateJournalEntryDto
    {
        public DateTime VoucherDate { get; set; }
        public string? Description { get; set; }
        public string? ReferenceType { get; set; }
        public int? ReferenceId { get; set; }
        public List<CreateJournalEntryDetailDto> Details { get; set; } = new();
    }
}
