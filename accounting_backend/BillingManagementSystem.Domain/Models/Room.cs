using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public enum RoomStatus
    {
        Available,
        Occupied,
        Maintenance,
        CheckoutPending
    }

    public class RoomType
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal BaseRate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal HourRate { get; set; }

        public int MaxOccupancy { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class Room
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        public int? BranchId { get; set; }

        [ForeignKey("BranchId")]
        public Branch? Branch { get; set; }

        public int RoomTypeId { get; set; }

        [ForeignKey("RoomTypeId")]
        public RoomType? RoomType { get; set; }

        [Required]
        [MaxLength(50)]
        public string RoomNo { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Floor { get; set; }

        public RoomStatus Status { get; set; } = RoomStatus.Available;

        [Column(TypeName = "decimal(18,2)")]
        public decimal? RateOverride { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
