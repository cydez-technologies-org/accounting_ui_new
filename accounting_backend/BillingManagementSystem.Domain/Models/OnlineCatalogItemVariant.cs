using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class OnlineCatalogItemVariant
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int OnlineCatalogItemId { get; set; }

        [Required]
        public int ItemVariantId { get; set; }

        /// <summary>
        /// Online selling price override (null = use variant's calculated price)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? OnlinePrice { get; set; }

        /// <summary>
        /// MRP for showing discount (null = use variant's MRP)
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal? OnlineMrp { get; set; }

        /// <summary>
        /// Per-unit pricing label for this variant (e.g., "₹4/100 g")
        /// </summary>
        [MaxLength(50)]
        public string? UnitLabel { get; set; }

        /// <summary>
        /// Whether this variant is available online
        /// </summary>
        public bool IsAvailable { get; set; } = true;

        /// <summary>
        /// Display order
        /// </summary>
        public int DisplayOrder { get; set; } = 0;

        [ForeignKey("OnlineCatalogItemId")]
        public virtual OnlineCatalogItem? OnlineCatalogItem { get; set; }

        [ForeignKey("ItemVariantId")]
        public virtual ItemVariant? ItemVariant { get; set; }
    }
}
