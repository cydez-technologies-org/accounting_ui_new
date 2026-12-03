using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class ConvertToPurchaseDto
    {
        [Required]
        [MaxLength(50)]
        public string PaymentType { get; set; } = "Cash"; // Cash / Credit / Bank / UPI

        [Required]
        [MaxLength(20)]
        public string TaxType { get; set; } = "GST"; // GST / IGST / NonTax
    }
}
