using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class Recipe
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// The General item being sold (e.g., Al Faham)
        /// </summary>
        public int ItemId { get; set; }
        public virtual Item Item { get; set; } = null!;

        /// <summary>
        /// Optional: specific variant (e.g., Quarter, Half, Full).
        /// </summary>
        public int? VariantId { get; set; }
        public virtual ItemVariant? Variant { get; set; }

        /// <summary>
        /// How many finished items the batch produces
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal BatchSize { get; set; } = 1;

        /// <summary>
        /// Calculated: total cost to produce 1 item
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal CostPerItem { get; set; }

        /// <summary>
        /// Calculated: sum of all recipe item costs (per item)
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal RawMaterialCost { get; set; }

        public ICollection<RecipeItem> RecipeItems { get; set; } = new List<RecipeItem>();
        public ICollection<RecipeAdditionalCharge> AdditionalCharges { get; set; } = new List<RecipeAdditionalCharge>();

        // Multi-tenant fields
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
    }

    public class RecipeItem
    {
        [Key]
        public int Id { get; set; }

        public int RecipeId { get; set; }

        [ForeignKey("RecipeId")]
        public virtual Recipe Recipe { get; set; } = null!;

        /// <summary>
        /// The Raw material item (e.g., Rice, Chicken)
        /// </summary>
        public int RawItemId { get; set; }
        public virtual Item RawItem { get; set; } = null!;

        /// <summary>
        /// Quantity per 1 unit of finished item (after dividing by batchSize)
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal Quantity { get; set; }

        /// <summary>
        /// Original quantity entered by user (batch total before division)
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal OriginalQuantity { get; set; }

        /// <summary>
        /// Snapshot of raw material purchase rate at calculation time
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal PurchaseRate { get; set; }

        /// <summary>
        /// Calculated: quantity × purchaseRate
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal Cost { get; set; }

        /// <summary>
        /// Unit of measurement (e.g., g, kg, ml, pcs)
        /// </summary>
        [MaxLength(20)]
        public string? Unit { get; set; }
    }

    public class RecipeAdditionalCharge
    {
        [Key]
        public int Id { get; set; }

        public int RecipeId { get; set; }

        [ForeignKey("RecipeId")]
        public virtual Recipe Recipe { get; set; } = null!;

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = null!;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }
    }
}
