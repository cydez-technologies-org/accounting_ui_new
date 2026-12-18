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

        /// <summary>Where this rule delivers: <see cref="DeliveryCoverageTypes"/> Radius (around Latitude/Longitude), State (States list) or India.</summary>
        [Required]
        [MaxLength(20)]
        public string CoverageType { get; set; } = DeliveryCoverageTypes.Radius;

        /// <summary>CoverageType State: comma-separated state names, e.g. "Kerala,Tamil Nadu".</summary>
        [MaxLength(1000)]
        public string? States { get; set; }

        /// <summary>How orders are delivered: <see cref="DeliveryMethods"/> LocalDelivery (shop's own staff) or Courier.</summary>
        [Required]
        [MaxLength(20)]
        public string DeliveryMethod { get; set; } = DeliveryMethods.LocalDelivery;

        /// <summary>Delivery time range in <see cref="DeliveryTimeUnit"/>, e.g. 2 to 3 Days. Null: use EstimatedDeliveryMinutes.</summary>
        public int? DeliveryTimeMin { get; set; }

        public int? DeliveryTimeMax { get; set; }

        /// <summary><see cref="DeliveryTimeUnits"/>: Minutes, Hours or Days.</summary>
        [Required]
        [MaxLength(10)]
        public string DeliveryTimeUnit { get; set; } = DeliveryTimeUnits.Minutes;

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }

        [ForeignKey("CustomerAreaId")]
        public virtual CustomerArea? CustomerArea { get; set; }
    }

    public static class DeliveryCoverageTypes
    {
        public const string Radius = "Radius";
        public const string State = "State";
        public const string India = "India";
        public static readonly string[] All = { Radius, State, India };
    }

    public static class DeliveryMethods
    {
        public const string LocalDelivery = "LocalDelivery";
        public const string Courier = "Courier";
        public static readonly string[] All = { LocalDelivery, Courier };
    }

    public static class DeliveryTimeUnits
    {
        public const string Minutes = "Minutes";
        public const string Hours = "Hours";
        public const string Days = "Days";
        public static readonly string[] All = { Minutes, Hours, Days };
    }
}
