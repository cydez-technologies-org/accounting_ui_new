using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Branch
{
    public class UpdateMultipleBranchesDto
    {
        public List<BranchUpdateItemDto> Branches { get; set; } = new();
    }

    public class BranchUpdateItemDto
    {
        [Required]
        public int Id { get; set; }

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
        /// Invoice prefix (e.g., "INV", "FAST", "BILL")
        /// </summary>
        [MaxLength(20)]
        public string? InvoicePrefix { get; set; }

        /// <summary>
        /// Last invoice number used. Next invoice will be lastNumber + 1.
        /// </summary>
        public int? InvoiceLastNumber { get; set; }

        [MaxLength(20)]
        public string? LocalSalesInvoicePrefix { get; set; }
        public int? LocalSalesInvoiceLastNumber { get; set; }

        /// <summary>
        /// Number of tables in this branch. Defaults to 0.
        /// </summary>
        public int? TableCount { get; set; }
    }
}
