using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Invoice
{
    public class InvoiceSettingsDto
    {
        /// <summary>
        /// Prefix for invoice numbers (e.g., "INV", "FAST", "BILL")
        /// </summary>
        public string Prefix { get; set; } = "INV";

        /// <summary>
        /// The last invoice number used (next will be lastNumber + 1)
        /// </summary>
        public int LastNumber { get; set; } = 0;
    }

    public class UpdateInvoiceSettingsDto
    {
        /// <summary>
        /// Prefix for invoice numbers (e.g., "INV", "FAST", "BILL")
        /// </summary>
        [Required]
        [MaxLength(20, ErrorMessage = "Prefix cannot exceed 20 characters")]
        public string Prefix { get; set; } = "INV";

        /// <summary>
        /// The last invoice number used (next will be lastNumber + 1)
        /// </summary>
        [Range(0, int.MaxValue, ErrorMessage = "Last number must be 0 or greater")]
        public int LastNumber { get; set; } = 0;
    }
}
