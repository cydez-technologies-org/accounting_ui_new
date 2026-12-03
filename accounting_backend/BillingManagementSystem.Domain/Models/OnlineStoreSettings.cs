using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class OnlineStoreSettings
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [Required]
        public int BranchId { get; set; }

        public bool IsOnlineStoreEnabled { get; set; } = false;

        [Column(TypeName = "decimal(18,2)")]
        public decimal MinimumOrderAmount { get; set; } = 0;

        public bool AcceptCOD { get; set; } = true;

        public bool AcceptOnlinePayment { get; set; } = true;

        public TimeSpan? StoreOpenTime { get; set; }

        public TimeSpan? StoreCloseTime { get; set; }

        public int EstimatedDeliveryMinutes { get; set; } = 30;

        public bool AutoAcceptOrders { get; set; } = false;

        [MaxLength(500)]
        public string? StoreDescription { get; set; }

        public string? BannerImageUrl { get; set; }

        [MaxLength(20)]
        public string? ContactPhoneNumber { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }
    }
}
