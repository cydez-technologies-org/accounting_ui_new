using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class DeliveryArea
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [Required]
        public int BranchId { get; set; }

        public int? CustomerAreaId { get; set; }

        [Required]
        [MaxLength(200)]
        public required string AreaName { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DeliveryCharge { get; set; } = 0;

        [Column(TypeName = "decimal(18,2)")]
        public decimal? HandlingFee { get; set; }

        public int EstimatedDeliveryMinutes { get; set; } = 30;

        [Column(TypeName = "decimal(18,2)")]
        public decimal MinimumOrderAmount { get; set; } = 0;

        public bool IsActive { get; set; } = true;

        // GPS-based delivery radius
        public double? Latitude { get; set; }

        public double? Longitude { get; set; }

        public double RadiusKm { get; set; } = 5.0;

        [MaxLength(200)]
        public string DeliveryTypes { get; set; } = "Courier";

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }

        [ForeignKey("CustomerAreaId")]
        public virtual CustomerArea? CustomerArea { get; set; }
    }
}
