using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Saleman
{
    public class SalesmanDto
    {
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string Name { get; set; }

        [Required]
        [MaxLength(100)]
        public string SalesmanId { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        public decimal TotalSales { get; set; }

        public decimal Commission { get; set; }
    }
}
