using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// A single income or expense entry in the expense tracker.
    /// </summary>
    public class ExpenseTrackerEntry
    {
        [Key]
        public int Id { get; set; }

        /// <summary>"Income" or "Expense"</summary>
        [Required]
        [MaxLength(20)]
        public string Type { get; set; } = "Expense";

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        /// <summary>Date of the entry (date only, no time part)</summary>
        [Column(TypeName = "date")]
        public DateTime Date { get; set; }

        [MaxLength(500)]
        public string? Note { get; set; }

        /// <summary>"Cash" or "Bank"</summary>
        [Required]
        [MaxLength(20)]
        public string PaymentMethod { get; set; } = "Cash";

        /// <summary>
        /// "Actual" or "Planned". Planned entries are listed but do not affect totals or balance
        /// until they are changed to Actual.
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = "Actual";

        // Multi-tenant fields
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
