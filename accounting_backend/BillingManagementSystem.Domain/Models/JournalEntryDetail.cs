namespace BillingManagementSystem.Domain.Models
{
    public class JournalEntryDetail
    {
        public int Id { get; set; }
        public int JournalEntryId { get; set; }
        public int LedgerId { get; set; }
        public decimal DebitAmount { get; set; }
        public decimal CreditAmount { get; set; }
        public string? Narration { get; set; }

        // Navigation properties
        public JournalEntry JournalEntry { get; set; } = null!;
        public Ledger Ledger { get; set; } = null!;
    }
}
