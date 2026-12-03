using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.PurchaseReturn
{
    public class CreatePurchaseReturnDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        public int PurchaseId { get; set; }

        [Required]
        public DateTime ReturnDate { get; set; }

        [Required]
        public int VendorId { get; set; }

        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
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

        [Required]
        [MinLength(1, ErrorMessage = "At least one return item is required")]
        public List<CreatePurchaseReturnItemDto> PurchaseReturnItems { get; set; } = new();
    }

    public class CreatePurchaseReturnItemDto
    {
        /// <summary>
        /// Optional: Specific purchase item ID for exact line item matching (required when same item has multiple variants)
        /// </summary>
        public int? PurchaseItemId { get; set; }

        [Required]
        public int ItemId { get; set; }

        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "Quantity must be greater than 0")]
        public decimal Quantity { get; set; }

        /// <summary>
        /// Serial numbers being returned (optional, validated against purchase serial numbers)
        /// </summary>
        public List<string>? SerialNumbers { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }
    }
}
