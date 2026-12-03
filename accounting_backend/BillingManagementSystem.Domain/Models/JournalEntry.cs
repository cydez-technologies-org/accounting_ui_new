namespace BillingManagementSystem.Domain.Models
{
    public class JournalEntry
    {
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public string VoucherNo { get; set; } = string.Empty;
        public DateTime VoucherDate { get; set; }
        public string? Description { get; set; }
        public string? ReferenceType { get; set; } // "Sales", "Purchase", "SalesReturn", "PurchaseReturn", "Payment", "Receipt", "Journal"
        public int? ReferenceId { get; set; } // ID of the sales/purchase/return record
        public DateTime CreatedDate { get; set; }
        public string? CreatedByUserId { get; set; }
        public DateTime? ModifiedDate { get; set; }
        public string? ModifiedByUserId { get; set; }

        // Navigation properties
        public Store? Store { get; set; }
        public Branch? Branch { get; set; }
        public ApplicationUser? CreatedByUser { get; set; }
        public ApplicationUser? ModifiedByUser { get; set; }
        public ICollection<JournalEntryDetail> Details { get; set; } = new List<JournalEntryDetail>();
    }
}
