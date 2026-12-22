using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    /// <summary>
    /// Storefront checkout: the shopper's cart (kept in the browser) plus their delivery choice.
    /// The server prices it from the catalog; prices sent by the browser are never trusted.
    /// </summary>
    public class StorefrontQuoteRequestDto
    {
        [Required]
        public int BranchId { get; set; }

        /// <summary>"Delivery" or "Pickup".</summary>
        [Required]
        [MaxLength(20)]
        public string Fulfilment { get; set; } = "Delivery";

        /// <summary>Delivery: one of the shopper's saved addresses.</summary>
        public int? AddressId { get; set; }

        /// <summary>Delivery: the delivery rule the shopper chose. Null: the cheapest one that covers the address.</summary>
        public int? DeliveryAreaId { get; set; }

        [Required]
        [MinLength(1)]
        [MaxLength(100)]
        public List<StorefrontQuoteLineRequestDto> Lines { get; set; } = new();
    }

    public class StorefrontQuoteLineRequestDto
    {
        [Required]
        public int CatalogItemId { get; set; }

        /// <summary>OnlineCatalogItemVariant.Id, for items sold in variants.</summary>
        public int? VariantId { get; set; }

        [Range(1, 999)]
        public int Quantity { get; set; }
    }

    public class StorefrontQuoteDto
    {
        public List<StorefrontQuoteLineDto> Lines { get; set; } = new();
        public int ItemCount { get; set; }
        /// <summary>Sum of MRP (or price, when no MRP) × quantity.</summary>
        public decimal MrpTotal { get; set; }
        public decimal SubTotal { get; set; }
        public decimal Savings { get; set; }
        /// <summary>GST added on top of tax-exclusive prices (part of the total).</summary>
        public decimal TaxAmount { get; set; }
        /// <summary>GST already inside tax-inclusive prices (not added again).</summary>
        public decimal TaxIncludedAmount { get; set; }
        public decimal DeliveryFee { get; set; }
        public decimal HandlingFee { get; set; }
        public decimal TotalAmount { get; set; }

        public string Fulfilment { get; set; } = "Delivery";
        public int? DeliveryAreaId { get; set; }
        public string? DeliveryMethod { get; set; }
        public string? DeliveryTimeText { get; set; }
        public BuyerDeliveryAddressDto? Address { get; set; }
        public StorefrontPickupDto? Pickup { get; set; }

        public decimal MinimumOrderAmount { get; set; }
        public bool AcceptCOD { get; set; }
        public bool AcceptOnlinePayment { get; set; }

        /// <summary>Things the shopper must fix before ordering (also per line in Lines[].Problem).</summary>
        public List<string> Problems { get; set; } = new();
        /// <summary>True when there are no problems at all.</summary>
        public bool IsValid { get; set; }
    }

    public class StorefrontQuoteLineDto
    {
        public int CatalogItemId { get; set; }
        public int? VariantId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? VariantLabel { get; set; }
        public string? UnitLabel { get; set; }
        public string? ImageUrl { get; set; }
        public decimal UnitPrice { get; set; }
        public decimal? Mrp { get; set; }
        public int Quantity { get; set; }
        public decimal LineTotal { get; set; }
        public decimal TaxPercent { get; set; }
        public bool TaxInclusive { get; set; }
        public decimal Stock { get; set; }
        /// <summary>Null when the line can be ordered; otherwise why not.</summary>
        public string? Problem { get; set; }

        /// <summary>
        /// Null when the line can be ordered. Unavailable, ChooseOption, NoPrice: price and stock are not known.
        /// OutOfStock, LowStock, TooMany: price and stock are current.
        /// </summary>
        public string? ProblemCode { get; set; }
    }

    public class StorefrontPickupDto
    {
        public string? BranchName { get; set; }
        public string Address { get; set; } = string.Empty;
        public string? ReadyText { get; set; }
    }
}
