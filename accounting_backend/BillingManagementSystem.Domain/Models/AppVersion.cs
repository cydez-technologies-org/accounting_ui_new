using System.ComponentModel.DataAnnotations;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class AppVersion
    {
        [Key]
        public int Id { get; set; }

        /// <summary>
        /// Platform identifier: "android" or "ios"
        /// Example: "android" or "ios"
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string Platform { get; set; } = string.Empty;

        /// <summary>
        /// Minimum version required — users below this must force-update
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string MinVersion { get; set; } = "1.0.0";

        /// <summary>
        /// Latest available version on the store
        /// </summary>
        [Required]
        [MaxLength(20)]
        public string LatestVersion { get; set; } = "1.0.0";

        /// <summary>
        /// Whether to force users to update (overrides version comparison)
        /// </summary>
        public bool ForceUpdate { get; set; } = false;

        /// <summary>
        /// Optional update message shown to the user
        /// </summary>
        [MaxLength(500)]
        public string? UpdateMessage { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
