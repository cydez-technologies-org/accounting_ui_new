using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    public class DeliveryAreaDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public int BranchId { get; set; }
        public int? CustomerAreaId { get; set; }
        public string AreaName { get; set; } = string.Empty;
        public decimal DeliveryCharge { get; set; }
        public decimal? HandlingFee { get; set; }
        public int EstimatedDeliveryMinutes { get; set; }
        public decimal MinimumOrderAmount { get; set; }
        public bool IsActive { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public double RadiusKm { get; set; }
        public List<string> DeliveryTypes { get; set; } = new() { "Courier" };
    }

    public class CreateDeliveryAreaDto
    {
        public int? CustomerAreaId { get; set; }

        [Required]
        [MaxLength(200)]
        public string AreaName { get; set; } = string.Empty;

        [Range(0, double.MaxValue)]
        public decimal DeliveryCharge { get; set; } = 0;

        [Range(0, double.MaxValue)]
        public decimal? HandlingFee { get; set; }

        [Range(1, 300)]
        public int EstimatedDeliveryMinutes { get; set; } = 30;

        [Range(0, double.MaxValue)]
        public decimal MinimumOrderAmount { get; set; } = 0;

        public bool IsActive { get; set; } = true;

        [Range(-90, 90)]
        public double? Latitude { get; set; }

        [Range(-180, 180)]
        public double? Longitude { get; set; }

        [Range(0.1, 100)]
        public double RadiusKm { get; set; } = 5.0;

        public List<string> DeliveryTypes { get; set; } = new() { "Courier" };
    }

    public class UpdateDeliveryAreaDto
    {
        [Required]
        [MaxLength(200)]
        public string AreaName { get; set; } = string.Empty;

        [Range(0, double.MaxValue)]
        public decimal DeliveryCharge { get; set; }

        [Range(0, double.MaxValue)]
        public decimal? HandlingFee { get; set; }

        [Range(1, 300)]
        public int EstimatedDeliveryMinutes { get; set; }

        [Range(0, double.MaxValue)]
        public decimal MinimumOrderAmount { get; set; }

        public bool IsActive { get; set; }

        [Range(-90, 90)]
        public double? Latitude { get; set; }

        [Range(-180, 180)]
        public double? Longitude { get; set; }

        [Range(0.1, 100)]
        public double RadiusKm { get; set; }

        public List<string> DeliveryTypes { get; set; } = new() { "Courier" };
    }
}
