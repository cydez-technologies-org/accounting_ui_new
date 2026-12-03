using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class OnlineCatalogItemImage
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int OnlineCatalogItemId { get; set; }

        /// <summary>
        /// Image URL or base64 data
        /// </summary>
        [Required]
        public required string ImageUrl { get; set; }

        /// <summary>
        /// Display order in carousel
        /// </summary>
        public int DisplayOrder { get; set; } = 0;

        [ForeignKey("OnlineCatalogItemId")]
        public virtual OnlineCatalogItem? OnlineCatalogItem { get; set; }
    }
}
