using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Customer
{
    public class CustomerDto
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Name { get; set; }

        [MaxLength(100)]
        public string? CustomersId { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(200)]
        public string? Location { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        /// <summary>
        /// Outstanding amount the customer owes (from ledger: Debit - Credit)
        /// </summary>
        public decimal OutstandingBalance { get; set; }

        /// <summary>
        /// Available credit remaining (CreditLimit - OutstandingBalance). 0 if no credit limit set.
        /// </summary>
        public decimal AvailableCredit { get; set; }

        public decimal TotalPurchases { get; set; }

        public decimal CreditLimit { get; set; }

        public int? CreditDuedate { get; set; }

        public decimal OpeningBalance { get; set; }

        public int? BranchId { get; set; }

        [MaxLength(200)]
        public string? BranchName { get; set; }

        /// <summary>
        /// GST Identification Number
        /// </summary>
        [MaxLength(15)]
        public string? GSTIN { get; set; }
    }
}