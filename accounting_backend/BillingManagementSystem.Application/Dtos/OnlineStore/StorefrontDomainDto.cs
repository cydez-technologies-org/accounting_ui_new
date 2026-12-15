namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    /// <summary>
    /// Response of GET /api/OnlineStore/public/resolve?host=...: the shop a storefront host belongs to.
    /// Branch is set for a branch address; null for the store address, which shows the branch picker.
    /// </summary>
    public class ResolvedShopDto
    {
        public int StoreId { get; set; }
        public string StoreName { get; set; } = string.Empty;
        public string? LogoUrl { get; set; }
        public string? Description { get; set; }
        public string? BannerImageUrl { get; set; }
        public string? ContactPhone { get; set; }
        public ShopBranchDto? Branch { get; set; }
        /// <summary>The store's branches that are taking online orders and have a website address.</summary>
        public List<ShopBranchDto> Branches { get; set; } = new();
    }

    public class ShopBranchDto
    {
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string? City { get; set; }
        /// <summary>Subdomain label of the branch site, e.g. "kumarbakery-thrissur" (without the platform domain).</summary>
        public string Subdomain { get; set; } = string.Empty;
    }

    /// <summary>Website addresses of a store and its branches, for the admin panel.</summary>
    public class StorefrontAddressesDto
    {
        /// <summary>Platform domain the subdomains live under, e.g. "interface360.in".</summary>
        public string BaseDomain { get; set; } = string.Empty;
        public StorefrontAddressDto Store { get; set; } = new();
        public List<StorefrontAddressDto> Branches { get; set; } = new();
    }

    public class StorefrontAddressDto
    {
        /// <summary>Null for the store address (branch picker).</summary>
        public int? BranchId { get; set; }
        public string Name { get; set; } = string.Empty;
        /// <summary>Current subdomain label, or null when no address is set yet.</summary>
        public string? Subdomain { get; set; }
        /// <summary>Full host, e.g. "kumarbakery-thrissur.interface360.in", or null.</summary>
        public string? Host { get; set; }
        /// <summary>Suggested label when none is set (storename, or storename-branchcode).</summary>
        public string Suggestion { get; set; } = string.Empty;
        /// <summary>Branches only: whether the branch's online store is switched on.</summary>
        public bool? IsOnlineStoreEnabled { get; set; }
    }

    public class SetStorefrontSubdomainDto
    {
        /// <summary>Subdomain label only, e.g. "kumarbakery-thrissur".</summary>
        public string Subdomain { get; set; } = string.Empty;
    }

    public class SubdomainAvailabilityDto
    {
        public string Subdomain { get; set; } = string.Empty;
        public bool IsAvailable { get; set; }
        /// <summary>Why it can't be used, when not available.</summary>
        public string? Message { get; set; }
    }
}
