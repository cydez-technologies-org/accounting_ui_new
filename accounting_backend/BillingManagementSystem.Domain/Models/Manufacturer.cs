using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class Manufacturer
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [MaxLength(50)]
        public required string Code { get; set; }

        [MaxLength(100)]
        public required string Name { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        [RegularExpression(@"^[a-zA-Z0-9._%+-]+@[a-zA-Z0-9.-]+\.[a-zA-Z]{2,}$", ErrorMessage = "Invalid email format.")]
        public string? Email { get; set; }

        [MaxLength(20)]
        public string? Phone { get; set; }
    }
}
