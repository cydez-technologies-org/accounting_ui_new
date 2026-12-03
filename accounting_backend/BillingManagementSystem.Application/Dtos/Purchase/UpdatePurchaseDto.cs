using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class UpdatePurchaseDto
    {
        [Required]
        public int VendorId { get; set; }

        [Required]
        [MaxLength(100)]
        public string InvoiceNumber { get; set; } = string.Empty;

        [Required]
        public DateTime InvoiceDate { get; set; }

        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal DiscountAmount { get; set; }

        /// <summary>
        /// Overall invoice-level discount percentage (distinct from per-item DiscountPercent)
        /// </summary>
        [Range(0, 100, ErrorMessage = "Invoice discount percent must be between 0 and 100")]
        public decimal InvoiceDiscountPercentage { get; set; } = 0m;

        public decimal GrandTotal { get; set; }

        [Required]
        [MaxLength(50)]
        public string PaymentType { get; set; } = "Cash"; // Cash / Credit / Bank / UPI

        /// <summary>
        /// Tax type: GST (CGST+SGST), IGST, or NonTax
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string TaxType { get; set; } = "GST"; // GST / IGST / VAT / NonTax

        /// <summary>
        /// Purchase type: "purchase" or "localpurchase"
        /// </summary>
        [MaxLength(20)]
        public string PurchaseType { get; set; } = "purchase";

        public decimal OtherCharges { get; set; } = 0m;
        public decimal FreightCharges { get; set; } = 0m;

        [MaxLength(500)]
        public string? Remarks { get; set; }

        [MaxLength(100)]
        public string? PurchaseNumber { get; set; }

        [Required]
        [MinLength(1, ErrorMessage = "At least one purchase item is required")]
        public List<CreatePurchaseItemDto> PurchaseItems { get; set; } = new();
    }
}
