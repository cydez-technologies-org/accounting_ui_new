namespace BillingManagementSystem.Domain.Enums
{
    /// <summary>
    /// Defines how item variants behave
    /// </summary>
    public enum VariantType
    {
        /// <summary>
        /// Simple item with no variants
        /// </summary>
        None = 0,

        /// <summary>
        /// Quantity-based variants (e.g., 250g, 500g, 1kg)
        /// Stock is shared, price = BasePrice × Multiplier
        /// </summary>
        Qty = 1,

        /// <summary>
        /// Feature-based variants (e.g., Small, Medium, Large for shirts)
        /// Each variant has separate stock, price can be same or different
        /// </summary>
        Feature = 2
    }
}
