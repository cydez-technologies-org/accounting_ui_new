using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class Category
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [Required]
        [MaxLength(10)]
        public required string CategoryCode { get; set; }

        [Required]
        [MaxLength(200)]
        public required string CategoryName { get; set; }

        // Navigation property
        public ICollection<Item> Items { get; set; } = new List<Item>();
    }
}
