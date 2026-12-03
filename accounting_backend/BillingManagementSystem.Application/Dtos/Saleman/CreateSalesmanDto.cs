using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Saleman
{
    public class CreateSalesmanDto
    {
        [Required]
        [MaxLength(200)]
        public string Name { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        public decimal TotalSales { get; set; }

        public decimal Commission { get; set; }
        
        [Required]
        public int BranchId { get; set; } // Required: Each salesman must belong to a specific branch
    }
}
