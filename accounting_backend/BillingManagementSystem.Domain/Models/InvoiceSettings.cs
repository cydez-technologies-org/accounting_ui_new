using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class InvoiceSettings
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        /// <summary>
        /// Prefix for invoice numbers (e.g., "INV", "FAST", "BILL")
        /// </summary>
        [MaxLength(20)]
        public string Prefix { get; set; } = "INV";

        /// <summary>
        /// The last invoice number used (next will be lastNumber + 1)
        /// </summary>
        public int LastNumber { get; set; } = 0;

        /// <summary>
        /// Prefix for local sales invoice numbers (e.g., "LS", "LOCAL")
        /// </summary>
        [MaxLength(20)]
        public string? LocalSalesInvoicePrefix { get; set; }

        /// <summary>
        /// The last local sales invoice number used (next will be lastNumber + 1)
        /// </summary>
        public int LocalSalesInvoiceLastNumber { get; set; } = 0;

        [MaxLength(50)]
        public string? PurchasePrefix { get; set; }

        public int PurchaseLastNumber { get; set; } = 0;

        [MaxLength(50)]
        public string? LocalPurchaseInvoicePrefix { get; set; }

        public int LocalPurchaseLastNumber { get; set; } = 0;

        /// <summary>
        /// Prefix for textile purchase barcodes (e.g., "BAR")
        /// </summary>
        [MaxLength(50)]
        public string? TextilePurchaseBarcodePrefix { get; set; }

        /// <summary>
        /// The last textile purchase barcode number used (next will be lastNumber + 1)
        /// </summary>
        public int TextilePurchaseBarcodeLastNumber { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }
    }
}
