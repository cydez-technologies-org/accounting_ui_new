using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Branch
{
    public class BranchDto
    {
        public int Id { get; set; }

        public int? StoreId { get; set; }

        public string? BranchName { get; set; }

        public string? Status { get; set; }

        public string? Address { get; set; }

        public string? State { get; set; }

        public string? Pincode { get; set; }

        /// <summary>
        /// Regional language code (e.g., en, hi, ml, ta)
        /// </summary>
        public string? RegionalLanguage { get; set; }

        /// <summary>
        /// Invoice prefix (e.g., "INV", "FAST", "BILL")
        /// </summary>
        public string? InvoicePrefix { get; set; }

        /// <summary>
        /// Last invoice number used. Next invoice will be lastNumber + 1.
        /// </summary>
        public int? InvoiceLastNumber { get; set; }

        public string? LocalSalesInvoicePrefix { get; set; }
        public int? LocalSalesInvoiceLastNumber { get; set; }

        /// <summary>
        /// Number of tables in this branch. Defaults to 0.
        /// </summary>
        public int TableCount { get; set; }

        /// <summary>
        /// Invoice language from GeneralSettings: "English", "Arabic" or "English And Arabic".
        /// </summary>
        public string InvoiceLanguage { get; set; } = "English";

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
