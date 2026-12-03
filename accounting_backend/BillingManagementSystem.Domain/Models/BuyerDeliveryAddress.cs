using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class BuyerDeliveryAddress
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)]
        public string BuyerUserId { get; set; } = string.Empty;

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

        // GPS coordinates of the address
        public double? Latitude { get; set; }

        public double? Longitude { get; set; }

        // Label like Home, Work, Other
        [Required]
        [MaxLength(100)]
        public string SaveAs { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? DeliveryInstructions { get; set; }

        public bool IsDefault { get; set; } = false;

        public DateTime CreatedAt { get; set; }

        public DateTime UpdatedAt { get; set; }
    }
}
