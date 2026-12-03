using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class PurchaseOrderHeader
    {
        [Key]
        public int PurchaseOrderId { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        [Required]
        public int VendorId { get; set; }
        public Vendor? Vendor { get; set; }

        [Required]
        [MaxLength(100)]
        public required string OrderNumber { get; set; }

        [Required]
        public DateTime OrderDate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SubTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GrandTotal { get; set; }

        [MaxLength(50)]
        public string? PaymentType { get; set; } // Cash / Credit (null until converted to purchase)

        /// <summary>
        /// Tax type: GST (CGST+SGST), IGST, or NonTax. Null until converted to purchase.
        /// </summary>
        [MaxLength(20)]
        public string? TaxType { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        public DateTime CreatedDate { get; set; } = DateTimeHelper.IndianNow;

        /// <summary>
        /// ID of the Purchase created from this order. Null if not yet converted.
        /// </summary>
        public int? ConvertedToPurchaseId { get; set; }

        // Navigation property for order items
        public ICollection<PurchaseOrderItem> PurchaseOrderItems { get; set; } = new List<PurchaseOrderItem>();
    }
}
