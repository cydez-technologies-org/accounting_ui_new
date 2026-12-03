using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public enum CheckInStatus
    {
        CheckedIn,
        CheckedOut,
        Cancelled
    }

    public class GuestCheckIn
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        public int? BranchId { get; set; }

        [ForeignKey("BranchId")]
        public Branch? Branch { get; set; }

        [Required]
        [MaxLength(50)]
        public string CheckInNo { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? GroupId { get; set; }

        [MaxLength(50)]
        public string? InvoiceNo { get; set; }

        public int RoomId { get; set; }

        [ForeignKey("RoomId")]
        public Room? Room { get; set; }

        [Required]
        [MaxLength(200)]
        public string GuestName { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string GuestPhone { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? GuestAddress { get; set; }

        [MaxLength(50)]
        public string? IdProofType { get; set; }

        [MaxLength(100)]
        public string? IdProofNumber { get; set; }

        public string? IdProofImageUrl { get; set; }

        public string? GuestPhotoUrl { get; set; }

        public int NumberOfGuests { get; set; } = 1;

        public DateTime CheckInDate { get; set; }

        public DateTime ExpectedCheckOutDate { get; set; }

        public DateTime? ActualCheckOutDate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal RoomRate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal AdvanceAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal BalanceAmount { get; set; }

        [MaxLength(10)]
        public string BookingType { get; set; } = "Day";

        public CheckInStatus Status { get; set; } = CheckInStatus.CheckedIn;

        [MaxLength(500)]
        public string? Notes { get; set; }

        public string? CreatedByUserId { get; set; }

        public List<GuestCheckInPayment> Payments { get; set; } = new();
        public List<GuestCheckInGuest> AdditionalGuests { get; set; } = new();

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class GuestCheckInPayment
    {
        [Key]
        public int Id { get; set; }

        public int GuestCheckInId { get; set; }

        [ForeignKey("GuestCheckInId")]
        public GuestCheckIn? GuestCheckIn { get; set; }

        [Required]
        [MaxLength(50)]
        public string PaymentMethod { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [Required]
        [MaxLength(20)]
        public string PaymentType { get; set; } = "Advance";

        public DateTime PaidAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class GuestCheckInGuest
    {
        [Key]
        public int Id { get; set; }

        public int GuestCheckInId { get; set; }

        [ForeignKey("GuestCheckInId")]
        public GuestCheckIn? GuestCheckIn { get; set; }

        [Required]
        [MaxLength(200)]
        public string GuestName { get; set; } = string.Empty;

        [Required]
        [MaxLength(20)]
        public string GuestPhone { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? GuestAddress { get; set; }

        [MaxLength(50)]
        public string? IdProofType { get; set; }

        [MaxLength(100)]
        public string? IdProofNumber { get; set; }

        public string? IdProofImageUrl { get; set; }

        public string? GuestPhotoUrl { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
