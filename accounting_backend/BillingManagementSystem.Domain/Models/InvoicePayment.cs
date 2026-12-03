using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Tracks individual payment allocations against specific invoices
    /// </summary>
    public class InvoicePayment
    {
        [Key]
        public int Id { get; set; }

        // Multi-tenant
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        // Link to invoice
        public int InvoiceId { get; set; }
        [ForeignKey("InvoiceId")]
        public virtual SalesHeader? Invoice { get; set; }

        // Link to receipt voucher (JournalEntry)
        public int ReceiptVoucherId { get; set; }
        [ForeignKey("ReceiptVoucherId")]
        public virtual JournalEntry? ReceiptVoucher { get; set; }

        // Customer
        public int CustomerId { get; set; }
        [ForeignKey("CustomerId")]
        public virtual Customer? Customer { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        public DateTime PaymentDate { get; set; }

        [MaxLength(500)]
        public string? Narration { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public string? CreatedByUserId { get; set; }
        [ForeignKey("CreatedByUserId")]
        public virtual ApplicationUser? CreatedByUser { get; set; }
    }
}
