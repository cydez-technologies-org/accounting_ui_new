using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Branch
{
    public class CreateBranchDto
    {
        public int? StoreId { get; set; }

        [MaxLength(100)]
        public string? AdminId { get; set; }

        [MaxLength(200)]
        public string? BranchName { get; set; }

        [MaxLength(50)]
        public string? Status { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [MaxLength(100)]
        public string? State { get; set; }

        [MaxLength(10)]
        public string? Pincode { get; set; }

        /// <summary>
        /// Regional language code (e.g., en, hi, ml, ta)
        /// </summary>
        [MaxLength(10)]
        public string? RegionalLanguage { get; set; }

        /// <summary>
        /// Invoice prefix (e.g., "INV", "FAST", "BILL"). Defaults to "INV" if not provided.
        /// </summary>
        [MaxLength(20)]
        public string? InvoicePrefix { get; set; }

        /// <summary>
        /// Last invoice number used. Next invoice will be lastNumber + 1. Defaults to 0 if not provided.
        /// </summary>
        public int? InvoiceLastNumber { get; set; }

        [MaxLength(20)]
        public string? LocalSalesInvoicePrefix { get; set; }
        public int? LocalSalesInvoiceLastNumber { get; set; }

        /// <summary>
        /// Number of tables in this branch (for KOT/restaurant mode). Defaults to 0.
        /// </summary>
        public int? TableCount { get; set; }
    }
}
