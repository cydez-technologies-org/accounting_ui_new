using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class PurchaseHeader
    {
        [Key]
        public int PurchaseId { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        [Required]
        public int VendorId { get; set; }
        public Vendor? Vendor { get; set; }

        [Required]
        [MaxLength(100)]
        public required string InvoiceNumber { get; set; }

        [Required]
        public DateTime InvoiceDate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SubTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal InvoiceDiscountPercentage { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal GrandTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ReturnedQuantityTotal { get; set; } = 0m; // Tracks total quantity returned

        [Required]
        [MaxLength(50)]
        public required string PaymentType { get; set; } // Cash / Credit / Bank / UPI

        /// <summary>
        /// Tax type: GST (CGST+SGST), IGST, or NonTax
        /// </summary>
        [MaxLength(20)]
        public string TaxType { get; set; } = "GST"; // GST / IGST / VAT / NonTax

        /// <summary>
        /// Purchase type: "purchase" or "localpurchase"
        /// </summary>
        [MaxLength(20)]
        public string PurchaseType { get; set; } = "purchase";

        [Column(TypeName = "decimal(18,2)")]
        public decimal OtherCharges { get; set; } = 0m;

        [Column(TypeName = "decimal(18,2)")]
        public decimal FreightCharges { get; set; } = 0m;

        [MaxLength(500)]
        public string? Remarks { get; set; }

        [MaxLength(100)]
        public string? PurchaseNumber { get; set; }

        public string? CreatedByUserId { get; set; }
        public virtual ApplicationUser? CreatedByUser { get; set; }
        public string? UpdatedByUserId { get; set; }
        public virtual ApplicationUser? UpdatedByUser { get; set; }
        public DateTime CreatedDate { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        // Navigation property for purchase items
        public ICollection<PurchaseItem> PurchaseItems { get; set; } = new List<PurchaseItem>();

        // Navigation property for purchase returns
        public ICollection<PurchaseReturn> PurchaseReturns { get; set; } = new List<PurchaseReturn>();
    }
}
