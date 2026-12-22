using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Api.Services
{
    /// <summary>
    /// Price, stock and GST of an online catalog item or variant, as the storefront shows them.
    /// One place for the product page (OnlineCatalogController) and checkout (StorefrontCheckoutController),
    /// so the price a shopper sees is the price they are quoted.
    /// Needs Item, Variants and Variants.ItemVariant loaded.
    /// </summary>
    public static class StorefrontPricing
    {
        /// <summary>
        /// Catalog variants the website may sell: switched on in the catalog, and still an active
        /// variant of the item. Renaming a variant in the item screen replaces it with a new one
        /// (variants are matched by name), so the catalog can point at a switched-off variant.
        /// </summary>
        public static IEnumerable<OnlineCatalogItemVariant> LiveVariants(OnlineCatalogItem c) =>
            c.Variants?.Where(v => v.IsAvailable && v.ItemVariant != null && v.ItemVariant.IsActive)
            ?? Enumerable.Empty<OnlineCatalogItemVariant>();

        private static bool FeatureVariants(OnlineCatalogItem c) =>
            c.Item?.HasVariants == true && c.Item.VariantType == VariantType.Feature;

        public static decimal Price(OnlineCatalogItem c) => c.OnlinePrice ?? c.Item?.SalesRate ?? 0;

        public static decimal? Mrp(OnlineCatalogItem c) => c.OnlineMrp ?? c.Item?.MRP;

        public static decimal Price(OnlineCatalogItemVariant v) => v.OnlinePrice ?? v.ItemVariant?.SaleRate ?? v.ItemVariant?.Price ?? 0;

        public static decimal? Mrp(OnlineCatalogItemVariant v) => v.OnlineMrp ?? v.ItemVariant?.MRP;

        /// <summary>Item without a variant: Feature-variant items add up their variants' stock; others use Item.Stock.</summary>
        public static decimal Stock(OnlineCatalogItem c) =>
            FeatureVariants(c)
                ? Math.Max(0, LiveVariants(c).Sum(v => v.ItemVariant!.Stock))
                : Math.Max(0, c.Item?.Stock ?? 0);

        /// <summary>Feature variants track stock per variant; Qty variants divide the shared Item.Stock by Multiplier.</summary>
        public static decimal Stock(OnlineCatalogItem c, OnlineCatalogItemVariant v) =>
            FeatureVariants(c)
                ? Math.Max(0, v.ItemVariant?.Stock ?? 0)
                : v.ItemVariant?.Multiplier > 0
                    ? (decimal)Math.Max(0, Math.Floor((double)(c.Item?.Stock ?? 0) / (double)v.ItemVariant.Multiplier))
                    : Math.Max(0, c.Item?.Stock ?? 0);

        /// <summary>A line with its own stock (a Feature variant); every other line takes from the shared Item.Stock.</summary>
        public static bool HasOwnStock(OnlineCatalogItem c, int? variantId) => variantId.HasValue && FeatureVariants(c);

        public static decimal TaxPercent(OnlineCatalogItem c) => c.Item?.Tax ?? 0;

        /// <summary>Same rule as the POS: the variant's own rate when set above 0, else the item's.</summary>
        public static decimal TaxPercent(OnlineCatalogItem c, OnlineCatalogItemVariant v) =>
            v.ItemVariant?.Tax > 0 ? v.ItemVariant.Tax.Value : c.Item?.Tax ?? 0;

        public static bool TaxInclusive(OnlineCatalogItem c) => c.Item?.SalesInclusive ?? false;

        public static string? UnitLabel(OnlineCatalogItem c) =>
            !string.IsNullOrWhiteSpace(c.UnitLabel) ? c.UnitLabel
            : !string.IsNullOrWhiteSpace(c.Item?.Unit) ? c.Item.Unit
            : c.Item?.BaseUnit;
    }
}
