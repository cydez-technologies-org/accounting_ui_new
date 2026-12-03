using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Room
{
    public class RoomTypeDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
        public decimal BaseRate { get; set; }
        public decimal HourRate { get; set; }
        public int MaxOccupancy { get; set; }
        public string? Description { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CreateRoomTypeDto
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Range(0, double.MaxValue)]
        public decimal BaseRate { get; set; }

        [Range(0, double.MaxValue)]
        public decimal HourRate { get; set; }

        [Required]
        [Range(1, 100)]
        public int MaxOccupancy { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }
    }

    public class UpdateRoomTypeDto
    {
        [Required]
        [MaxLength(100)]
        public string Name { get; set; } = string.Empty;

        [Required]
        [Range(0, double.MaxValue)]
        public decimal BaseRate { get; set; }

        [Range(0, double.MaxValue)]
        public decimal HourRate { get; set; }

        [Required]
        [Range(1, 100)]
        public int MaxOccupancy { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
