using Microsoft.AspNetCore.Identity;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class ApplicationUser : IdentityUser
    {
        public string? FullName { get; set; }

        [MaxLength(32)]
        public string? CustomerCode { get; set; }

        [MaxLength(20)]
        public string? InviteCode { get; set; }

        public string? ReferredByUserId { get; set; }

        [ForeignKey(nameof(ReferredByUserId))]
        public ApplicationUser? ReferredByUser { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        /// <summary>
        /// When false the user cannot log in. Distributors can toggle this.
        /// </summary>
        public bool IsActive { get; set; } = true;

        /// <summary>
        /// Stores the original email when the account is deactivated so the
        /// address is freed for re-registration and can be restored later.
        /// </summary>
        [MaxLength(256)]
        public string? DeactivatedEmail { get; set; }

        /// <summary>
        /// The distributor this user belongs to (resolved from the domain at registration time).
        /// Null for SuperAdmin users or users registered on the SuperAdmin domain.
        /// </summary>
        [MaxLength(5)]
        public string? CountryCode { get; set; }

        public int? DistributorId { get; set; }

        [ForeignKey(nameof(DistributorId))]
        public Distributor? Distributor { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal IncentivePercentage { get; set; }
    }
}
