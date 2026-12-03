using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Room
{
    public class RoomDto
    {
        public int Id { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public int RoomTypeId { get; set; }
        public string RoomTypeName { get; set; } = string.Empty;
        public string RoomNo { get; set; } = string.Empty;
        public string? Floor { get; set; }
        public string Status { get; set; } = string.Empty;
        public decimal Rate { get; set; }
        public decimal? RateOverride { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }

        public string? Availability { get; set; }
        public int? AvailableDays { get; set; }
        public int? OccupiedDays { get; set; }
        public int? TotalDays { get; set; }
        public List<RoomDateDto>? Dates { get; set; }
        public List<RoomBookingDto>? Bookings { get; set; }
        public string? CheckInNo { get; set; }
    }

    public class RoomDateDto
    {
        public string Date { get; set; } = string.Empty;
        public bool IsAvailable { get; set; }
        public string? GuestName { get; set; }
    }

    public class RoomBookingDto
    {
        public int CheckInId { get; set; }
        public string GuestName { get; set; } = string.Empty;
        public string GuestPhone { get; set; } = string.Empty;
        public DateTime CheckInDate { get; set; }
        public DateTime ExpectedCheckOutDate { get; set; }
        public string OccupiedFrom { get; set; } = string.Empty;
        public string OccupiedTo { get; set; } = string.Empty;
    }

    public class CreateRoomDto
    {
        public int? BranchId { get; set; }

        [Required]
        public int RoomTypeId { get; set; }

        [Required]
        [MaxLength(50)]
        public string RoomNo { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Floor { get; set; }

        public decimal? RateOverride { get; set; }
    }

    public class UpdateRoomDto
    {
        public int? BranchId { get; set; }

        [Required]
        public int RoomTypeId { get; set; }

        [Required]
        [MaxLength(50)]
        public string RoomNo { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? Floor { get; set; }

        public decimal? RateOverride { get; set; }

        public bool IsActive { get; set; } = true;
    }

    public class UpdateRoomStatusDto
    {
        [Required]
        public string Status { get; set; } = string.Empty;
    }

    public class BulkCreateRoomDto
    {
        public int? BranchId { get; set; }

        [Required]
        public int RoomTypeId { get; set; }

        [MaxLength(50)]
        public string? Floor { get; set; }

        [Required]
        [MaxLength(20)]
        public string Prefix { get; set; } = string.Empty;

        [Required]
        [Range(1, 1000)]
        public int StartNumber { get; set; }

        [Required]
        [Range(1, 100)]
        public int Count { get; set; }

        public decimal? RateOverride { get; set; }
    }
}
