using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class OnlineCartItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int OnlineCartId { get; set; }

        [Required]
        public int OnlineCatalogItemId { get; set; }

        public int? OnlineCatalogItemVariantId { get; set; }

        [Range(1, 1000)]
        public int Quantity { get; set; } = 1;

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }

        public virtual OnlineCart? OnlineCart { get; set; }

        public virtual OnlineCatalogItem? OnlineCatalogItem { get; set; }

        public virtual OnlineCatalogItemVariant? OnlineCatalogItemVariant { get; set; }
    }
}
