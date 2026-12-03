using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class PurchaseReturn
    {
        [Key]
        public int PurchaseReturnId { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        [Required]
        public int PurchaseId { get; set; }
        public PurchaseHeader? PurchaseHeader { get; set; }

        [Required]
        [MaxLength(100)]
        public required string ReturnNumber { get; set; }

        [Required]
        public DateTime ReturnDate { get; set; }

        [Required]
        public int VendorId { get; set; }
        public Vendor? Vendor { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SubTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GrandTotal { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        /// <summary>
        /// Payment type: Cash / Credit
        /// </summary>
        [MaxLength(50)]
        public string PaymentType { get; set; } = "Cash";

        /// <summary>
        /// Tax type: GST / IGST / NonTax
        /// </summary>
        [MaxLength(20)]
        public string TaxType { get; set; } = "GST";

        public DateTime CreatedDate { get; set; } = DateTimeHelper.IndianNow;

        // Navigation property for return items
        public ICollection<PurchaseReturnItem> PurchaseReturnItems { get; set; } = new List<PurchaseReturnItem>();
    }
}
