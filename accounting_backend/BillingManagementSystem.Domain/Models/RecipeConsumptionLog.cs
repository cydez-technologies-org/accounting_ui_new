using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// Logs raw material stock deductions caused by recipe-based sales.
    /// Used to show in movement history of raw material items.
    /// </summary>
    public class RecipeConsumptionLog
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// The raw material item whose stock was deducted
        /// </summary>
        public int RawItemId { get; set; }
        public virtual Item RawItem { get; set; } = null!;

        /// <summary>
        /// The finished item that was sold (e.g., Al Faham)
        /// </summary>
        public int SoldItemId { get; set; }
        public virtual Item SoldItem { get; set; } = null!;

        /// <summary>
        /// The variant that was sold (if any)
        /// </summary>
        public int? SoldVariantId { get; set; }

        /// <summary>
        /// Quantity of raw material deducted
        /// </summary>
        [Column(TypeName = "decimal(18,4)")]
        public decimal QuantityDeducted { get; set; }

        /// <summary>
        /// Unit of the raw material
        /// </summary>
        [MaxLength(20)]
        public string? Unit { get; set; }

        /// <summary>
        /// Reference to the sale (BillNo)
        /// </summary>
        [MaxLength(50)]
        public string? BillNo { get; set; }

        /// <summary>
        /// Reference to the SalesHeader
        /// </summary>
        public int? SalesHeaderId { get; set; }

        public DateTime ConsumedAt { get; set; }

        // Multi-tenant
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
    }
}
