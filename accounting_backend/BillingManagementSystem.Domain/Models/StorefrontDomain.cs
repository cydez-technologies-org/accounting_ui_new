using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    /// <summary>
    /// A web address (host) of a shop's online storefront.
    /// BranchId set: the host shows that branch (e.g. kumarbakery-thrissur.interface360.in).
    /// BranchId null: the host is the store's own address and shows the branch picker (e.g. kumarbakery.interface360.in).
    /// Hosts are matched exactly; never derive store or branch by splitting the host.
    /// </summary>
    public class StorefrontDomain
    {
        [Key]
        public int Id { get; set; }

        /// <summary>Full host, lowercase, without port or trailing dot.</summary>
        [Required]
        [MaxLength(253)]
        public string Host { get; set; } = string.Empty;

        [Required]
        public int StoreId { get; set; }

        public int? BranchId { get; set; }

        /// <summary><see cref="StorefrontDomainTypes"/>: Subdomain (of the platform domain) or Custom (the shop's own domain).</summary>
        [Required]
        [MaxLength(20)]
        public string DomainType { get; set; } = StorefrontDomainTypes.Subdomain;

        /// <summary>Only verified hosts are served. Platform subdomains are verified when created.</summary>
        public bool IsVerified { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey(nameof(StoreId))]
        public virtual Store? Store { get; set; }

        [ForeignKey(nameof(BranchId))]
        public virtual Branch? Branch { get; set; }
    }

    public static class StorefrontDomainTypes
    {
        public const string Subdomain = "Subdomain";
        public const string Custom = "Custom";
    }
}
