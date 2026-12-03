using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Http;

namespace BillingManagementSystem.Application.Dtos.GuestCheckIn
{
    public class CreateGuestCheckInDto
    {
        public int? BranchId { get; set; }

        [Required]
        public int RoomId { get; set; }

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

        public IFormFile? IdProofImage { get; set; }

        public IFormFile? GuestPhoto { get; set; }

        [Range(1, 100)]
        public int NumberOfGuests { get; set; } = 1;

        [Required]
        public DateTime CheckInDate { get; set; }

        [Required]
        public DateTime ExpectedCheckOutDate { get; set; }

        [MaxLength(10)]
        public string BookingType { get; set; } = "Day";

        [MaxLength(500)]
        public string? Notes { get; set; }

        public List<CreateGuestCheckInPaymentDto> Payments { get; set; } = new();

        public List<AdditionalGuestDto>? AdditionalGuests { get; set; }
    }

    public class UpdateGuestCheckInDto
    {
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

        public IFormFile? IdProofImage { get; set; }

        public IFormFile? GuestPhoto { get; set; }

        [Range(1, 100)]
        public int NumberOfGuests { get; set; } = 1;

        public DateTime CheckInDate { get; set; }

        public DateTime ExpectedCheckOutDate { get; set; }

        [MaxLength(10)]
        public string BookingType { get; set; } = "Day";

        [MaxLength(500)]
        public string? Notes { get; set; }

        public List<AdditionalGuestDto>? AdditionalGuests { get; set; }
    }

    public class CreateGuestCheckInPaymentDto
    {
        [Required]
        [MaxLength(50)]
        public string PaymentMethod { get; set; } = string.Empty;

        [Required]
        [Range(0.01, double.MaxValue)]
        public decimal Amount { get; set; }

        [MaxLength(20)]
        public string PaymentType { get; set; } = "Advance";
    }

    public class AddPaymentDto
    {
        [Required]
        [MaxLength(50)]
        public string PaymentMethod { get; set; } = string.Empty;

        [Required]
        [Range(0.01, double.MaxValue)]
        public decimal Amount { get; set; }

        [Required]
        [MaxLength(20)]
        public string PaymentType { get; set; } = "Advance";
    }

    public class BulkCreateGuestCheckInDto
    {
        public int? BranchId { get; set; }

        [Required]
        public DateTime CheckInDate { get; set; }

        [Required]
        public DateTime ExpectedCheckOutDate { get; set; }

        [Required]
        [Range(1, 1000)]
        public int NumberOfGuests { get; set; }

        [MaxLength(10)]
        public string BookingType { get; set; } = "Day";

        [MaxLength(500)]
        public string? Notes { get; set; }

        [Required]
        public List<BulkCheckInRoomDto> Rooms { get; set; } = new();

        public List<CreateGuestCheckInPaymentDto> Payments { get; set; } = new();
    }

    public class BulkCheckInRoomDto
    {
        [Required]
        public int RoomId { get; set; }

        [MaxLength(200)]
        public string? GuestName { get; set; }

        [MaxLength(20)]
        public string? GuestPhone { get; set; }

        [MaxLength(500)]
        public string? GuestAddress { get; set; }

        [MaxLength(50)]
        public string? IdProofType { get; set; }

        [MaxLength(100)]
        public string? IdProofNumber { get; set; }

        public IFormFile? IdProofImage { get; set; }

        public IFormFile? GuestPhoto { get; set; }

        public int NumberOfGuests { get; set; } = 0;

        public List<AdditionalGuestDto>? AdditionalGuests { get; set; }
    }

    public class AdditionalGuestDto
    {
        public int? Id { get; set; }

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

        public IFormFile? IdProofImage { get; set; }

        public IFormFile? GuestPhoto { get; set; }
    }

    public class CheckoutPaymentDetailDto
    {
        [Required]
        [MaxLength(50)]
        public string PaymentMethod { get; set; } = string.Empty;

        [Required]
        [Range(0.01, double.MaxValue)]
        public decimal Amount { get; set; }
    }

    public class CheckoutDto
    {
        [MaxLength(50)]
        public string? PaymentMethod { get; set; }

        public List<CheckoutPaymentDetailDto>? PaymentDetails { get; set; }
    }
}
