using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.OnlineStore
{
    public class BuyerDeliveryAddressDto
    {
        public int Id { get; set; }
        public string ReceiverName { get; set; } = string.Empty;
        public string ReceiverPhone { get; set; } = string.Empty;
        public string HouseFlatFloor { get; set; } = string.Empty;
        public string? BuildingStreet { get; set; }
        public string AreaLocality { get; set; } = string.Empty;
        public string? City { get; set; }
        public string? State { get; set; }
        public string? Pincode { get; set; }
        public double? Latitude { get; set; }
        public double? Longitude { get; set; }
        public string SaveAs { get; set; } = string.Empty;
        public string? DeliveryInstructions { get; set; }
        public bool IsDefault { get; set; }
    }

    public class CreateBuyerDeliveryAddressDto
    {
        [Required]
        [MaxLength(200)]
        public string ReceiverName { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string ReceiverPhone { get; set; } = string.Empty;

        [Required]
        [MaxLength(300)]
        public string HouseFlatFloor { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? BuildingStreet { get; set; }

        [Required]
        [MaxLength(300)]
        public string AreaLocality { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(100)]
        public string? State { get; set; }

        [MaxLength(20)]
        public string? Pincode { get; set; }

        [Range(-90, 90)]
        public double? Latitude { get; set; }

        [Range(-180, 180)]
        public double? Longitude { get; set; }

        [Required]
        [MaxLength(100)]
        public string SaveAs { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? DeliveryInstructions { get; set; }

        public bool IsDefault { get; set; } = false;
    }

    public class UpdateBuyerDeliveryAddressDto
    {
        [Required]
        [MaxLength(200)]
        public string ReceiverName { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string ReceiverPhone { get; set; } = string.Empty;

        [Required]
        [MaxLength(300)]
        public string HouseFlatFloor { get; set; } = string.Empty;

        [MaxLength(300)]
        public string? BuildingStreet { get; set; }

        [Required]
        [MaxLength(300)]
        public string AreaLocality { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(100)]
        public string? State { get; set; }

        [MaxLength(20)]
        public string? Pincode { get; set; }

        [Range(-90, 90)]
        public double? Latitude { get; set; }

        [Range(-180, 180)]
        public double? Longitude { get; set; }

        [Required]
        [MaxLength(100)]
        public string SaveAs { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? DeliveryInstructions { get; set; }

        public bool IsDefault { get; set; } = false;
    }
}
