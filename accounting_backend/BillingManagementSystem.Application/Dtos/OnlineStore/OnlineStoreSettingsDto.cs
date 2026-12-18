using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    public class OnlineStoreSettingsDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public int BranchId { get; set; }
        public bool IsOnlineStoreEnabled { get; set; }
        public decimal MinimumOrderAmount { get; set; }
        public bool AcceptCOD { get; set; }
        public bool AcceptOnlinePayment { get; set; }
        public TimeSpan? StoreOpenTime { get; set; }
        public TimeSpan? StoreCloseTime { get; set; }
        public int EstimatedDeliveryMinutes { get; set; }
        public bool AutoAcceptOrders { get; set; }
        public bool AllowStorePickup { get; set; }
        public int? PickupReadyMinutes { get; set; }
        public string? StoreDescription { get; set; }
        public string? BannerImageUrl { get; set; }
        public string? ContactPhoneNumber { get; set; }
    }

    public class UpdateOnlineStoreSettingsDto
    {
        public bool IsOnlineStoreEnabled { get; set; }

        [Range(0, double.MaxValue)]
        public decimal MinimumOrderAmount { get; set; } = 0;

        public bool AcceptCOD { get; set; } = true;

        public bool AcceptOnlinePayment { get; set; } = true;

        public TimeSpan? StoreOpenTime { get; set; }

        public TimeSpan? StoreCloseTime { get; set; }

        [Range(1, 300)]
        public int EstimatedDeliveryMinutes { get; set; } = 30;

        public bool AutoAcceptOrders { get; set; } = false;

        /// <summary>Optional: omitted (older app versions) keeps the saved value.</summary>
        public bool? AllowStorePickup { get; set; }

        /// <summary>Optional: minutes until a pickup order is ready. Omitted keeps the saved value.</summary>
        [Range(1, 1440)]
        public int? PickupReadyMinutes { get; set; }

        [MaxLength(500)]
        public string? StoreDescription { get; set; }

        [MaxLength(20)]
        public string? ContactPhoneNumber { get; set; }
    }
}
