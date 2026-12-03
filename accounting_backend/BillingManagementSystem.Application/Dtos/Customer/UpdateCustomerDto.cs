using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Customer
{
    public class UpdateCustomerDto
    {
        [Required]
        [MaxLength(200)]
        public string Name { get; set; }

        [MaxLength(100)]
        public string? CustomersId { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(200)]
        public string? Location { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        public decimal CreditLimit { get; set; }

        public int? CreditDuedate { get; set; }

        public decimal OpeningBalance { get; set; }

        /// <summary>
        /// GST Identification Number (optional for B2C, required for B2B)
        /// </summary>
        [MaxLength(15)]
        public string? GSTIN { get; set; }
    }
}