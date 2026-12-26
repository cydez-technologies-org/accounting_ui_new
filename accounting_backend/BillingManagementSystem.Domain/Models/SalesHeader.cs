using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Enums;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class SalesHeader
    {
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }
        // Set instead of CustomerId when the sale is made to a vendor (POS vendor sale)
        public int? VendorId { get; set; }
        public string? PaymentMethod { get; set; }
        public decimal? Subtotal { get; set; }
        public decimal? Tax { get; set; }
        public decimal? Total { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal DeliveryCharge { get; set; } = 0; // Optional delivery charge included in Total
        [Column(TypeName = "decimal(18,2)")]
        public decimal ServiceCharge { get; set; } = 0; // Optional service charge, added to Total after discounts (bills saved before 2026-12-26 stored it for display only)
        [MaxLength(10)]
        public string? TaxType { get; set; } // "GST", "IGST" or "VAT"
        public decimal? CgstAmount { get; set; }
        public decimal? SgstAmount { get; set; }
        public decimal? IgstAmount { get; set; }
        
        // Discount and adjustments
        [Column(TypeName = "decimal(18,2)")]
        public decimal Discount { get; set; } = 0; // Invoice discount amount
        [Column(TypeName = "decimal(5,2)")]
        public decimal InvoiceDiscountPercent { get; set; } = 0; // Invoice discount percentage
        [Column(TypeName = "decimal(5,2)")]
        public decimal InvoiceItemsDiscountPercent { get; set; } = 0; // Invoice items discount percentage
        [Column(TypeName = "decimal(18,2)")]
        public decimal RoundOff { get; set; } = 0;
        [Column(TypeName = "decimal(18,2)")]
        public decimal CashDiscount { get; set; } = 0;
        
        // Cash transaction tracking
        [Column(TypeName = "decimal(18,2)")]
        public decimal CashGiven { get; set; } = 0;
        [Column(TypeName = "decimal(18,2)")]
        public decimal BalanceGiven { get; set; } = 0;
        
        [MaxLength(50)]
        public string? InvoiceNumber { get; set; }
        public DateTime? InvoiceDate { get; set; }
        [MaxLength(50)]
        public string? BillNo { get; set; }
        public DateTime? BillDates { get; set; }
        public InvoiceStatus Status { get; set; } = InvoiceStatus.Active;
        
        // Payment tracking for credit sales
        public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.NotApplicable;
        [Column(TypeName = "decimal(18,2)")]
        public decimal PaidAmount { get; set; } = 0;
        [Column(TypeName = "decimal(18,2)")]
        public decimal BalanceAmount { get; set; } = 0;
        public string? CreatedByUserId { get; set; }
        public virtual ApplicationUser? CreatedByUser { get; set; }
        public string? UpdatedByUserId { get; set; }
        public virtual ApplicationUser? UpdatedByUser { get; set; }
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(20)]
        public string? SaleType { get; set; } // "sale" or "localsale"

        // Comma-separated ice production sub-rack ids selected for this sale (e.g. "165,166,167")
        [MaxLength(1000)]
        public string? IceProductionRack { get; set; }

        // Optional transport/delivery details
        [MaxLength(100)]
        public string? TransportMode { get; set; }
        [MaxLength(50)]
        public string? VehicleNumber { get; set; }
        [MaxLength(255)]
        public string? DeliveryLocation { get; set; }
        public DateTime? DeliveryDate { get; set; }

        [MaxLength(450)]
        public string? StaffId { get; set; }
        [ForeignKey(nameof(StaffId))]
        public virtual ApplicationUser? Staff { get; set; }

        public virtual ICollection<SalesItem>? SalesItems { get; set; }
        public virtual ICollection<PaymentDetail>? PaymentDetails { get; set; }
    }

//updatedsvh
}
