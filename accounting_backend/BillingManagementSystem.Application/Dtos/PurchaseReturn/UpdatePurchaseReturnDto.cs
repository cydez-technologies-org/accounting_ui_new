using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Dtos.PurchaseReturn
{
    public class UpdatePurchaseReturnDto
    {
        [Required]
        public int PurchaseId { get; set; }

        [Required]
        [MaxLength(100)]
        public string ReturnNumber { get; set; } = string.Empty;

        [Required]
        public DateTime ReturnDate { get; set; }

        [Required]
        public int VendorId { get; set; }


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
        [MinLength(1)]
        public List<CreatePurchaseReturnItemDto> PurchaseReturnItems { get; set; } = new();
    }
}
