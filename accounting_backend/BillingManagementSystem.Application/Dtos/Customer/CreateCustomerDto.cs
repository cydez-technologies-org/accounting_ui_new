using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Customer
{
    public class CreateCustomerDto
    {
        [Required]
        [MaxLength(200)]
        public string Name { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(200)]
        public string? Location { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        public decimal CreditLimit { get; set; } = 0;

        public int? CreditDuedate { get; set; }

        public decimal OpeningBalance { get; set; } = 0;

        /// <summary>
        /// GST Identification Number (optional for B2C, required for B2B)
        /// </summary>
        [MaxLength(15)]
        public string? GSTIN { get; set; }
        
        [Required]
        public int BranchId { get; set; } // Required: Each customer must belong to a specific branch
    }
}