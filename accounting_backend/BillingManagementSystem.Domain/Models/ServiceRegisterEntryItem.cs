using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterEntryItem
    {
        [Key]
        public int Id { get; set; }

        public int EntryId { get; set; }

        public int ItemId { get; set; }

        [Required]
        [MaxLength(200)]
        public required string ItemName { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        /// <summary>GST percentage for this item (e.g. 9 = 9%). Used when generating invoice.</summary>
        [Column(TypeName = "decimal(5,2)")]
        public decimal Tax { get; set; } = 0m;

        /// <summary>
        /// Selected serial numbers stored as JSON array string.
        /// </summary>
        public string? SerialNumbersJson { get; set; }

        // Navigation
        public ServiceRegisterEntry Entry { get; set; } = null!;
    }
}
