using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class OnlineCatalogItemHighlight
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int OnlineCatalogItemId { get; set; }

        /// <summary>
        /// Highlight key (e.g., "Health Benefits", "Pack Size", "Storage Tip")
        /// </summary>
        [Required]
        [MaxLength(100)]
        public required string Key { get; set; }

        /// <summary>
        /// Highlight value (e.g., "Vitamin C, Vitamin B6", "1 kg")
        /// </summary>
        [Required]
        [MaxLength(500)]
        public required string Value { get; set; }

        /// <summary>
        /// Display order
        /// </summary>
        public int DisplayOrder { get; set; } = 0;

        [ForeignKey("OnlineCatalogItemId")]
        public virtual OnlineCatalogItem? OnlineCatalogItem { get; set; }
    }
}
