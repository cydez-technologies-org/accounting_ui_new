using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.Pos
{
    public class PosItemDto
    {
        public int Id { get; set; }
        public string Name { get; set; }
        public string Barcode { get; set; }
        public decimal Price { get; set; }
        public decimal Stock { get; set; }
        public bool SerialNumberAvailable { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant type: None, Qty, or Feature
        /// </summary>
        public VariantType VariantType { get; set; } = VariantType.None;

        /// <summary>
        /// Base unit for variants (e.g., "kg", "Pack", "Full")
        /// </summary>
        public string? BaseUnit { get; set; }

        /// <summary>
        /// Whether this item has variants
        /// </summary>
        public bool HasVariants { get; set; }

        /// <summary>
        /// List of variants for POS selection
        /// </summary>
        public List<PosVariantDto>? Variants { get; set; }
    }

    /// <summary>
    /// Simplified variant DTO for POS display
    /// </summary>
    public class PosVariantDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal Multiplier { get; set; } = 1;
        public decimal Price { get; set; }
        public decimal Stock { get; set; }
        public string? Barcode { get; set; }
    }
}