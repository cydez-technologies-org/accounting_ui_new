using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class QuotationHeader
    {
        [Key]
        public int QuotationId { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        [Required]
        [MaxLength(100)]
        public required string QuotationNo { get; set; }

        [Required]
        public DateTime QuotationDate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SubTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GrandTotal { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        // Optional transport/delivery details
        [MaxLength(100)]
        public string? TransportMode { get; set; }
        [MaxLength(50)]
        public string? VehicleNumber { get; set; }
        [MaxLength(255)]
        public string? DeliveryLocation { get; set; }
        public DateTime? DeliveryDate { get; set; }

        public DateTime CreatedDate { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        // User audit fields
        public string? CreatedByUserId { get; set; }
        [ForeignKey("CreatedByUserId")]
        public ApplicationUser? CreatedByUser { get; set; }

        public string? UpdatedByUserId { get; set; }
        [ForeignKey("UpdatedByUserId")]
        public ApplicationUser? UpdatedByUser { get; set; }

        // Conversion tracking
        /// <summary>
        /// Whether this quotation has been converted to a sale.
        /// </summary>
        public bool IsConvertedToSale { get; set; } = false;

        /// <summary>
        /// The SalesHeader Id of the sale created from this quotation.
        /// </summary>
        public int? ConvertedSaleId { get; set; }

        /// <summary>
        /// The timestamp when this quotation was converted to a sale.
        /// </summary>
        public DateTime? ConvertedAt { get; set; }

        public bool OpticalMode { get; set; } = false;

        // Navigation property for quotation items
        public ICollection<QuotationItem> QuotationItems { get; set; } = new List<QuotationItem>();

        // Optical module fields (nullable — only populated when opticalModule is enabled)
        [Column(TypeName = "decimal(18,2)")]
        public decimal? EyeRightSph { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal? EyeRightCyl { get; set; }
        public int? EyeRightAxis { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal? EyeRightAdd { get; set; }
        [MaxLength(100)]
        public string? EyeRightPrism { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal? EyeRightPd { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? EyeLeftSph { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal? EyeLeftCyl { get; set; }
        public int? EyeLeftAxis { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal? EyeLeftAdd { get; set; }
        [MaxLength(100)]
        public string? EyeLeftPrism { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal? EyeLeftPd { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? ReadingAddition { get; set; }
        [Column(TypeName = "decimal(18,2)")]
        public decimal? TotalPd { get; set; }

        // Advance payment
        [Column(TypeName = "decimal(18,2)")]
        public decimal? AdvancePaymentAmount { get; set; }
        [MaxLength(100)]
        public string? AdvancePaymentMethod { get; set; }
        public ICollection<QuotationAdvancePayment> AdvancePayments { get; set; } = new List<QuotationAdvancePayment>();
    }
}
