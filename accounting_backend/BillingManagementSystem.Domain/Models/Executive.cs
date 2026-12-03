using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class Executive
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public required string Name { get; set; }

        // Unique code shown to users (e.g., EXE-001)
        [Required]
        [MaxLength(50)]
        public required string ExecutiveCode { get; set; }

        [Required]
        [ForeignKey(nameof(Dealer))]
        public int DealerId { get; set; }

        public Dealer Dealer { get; set; } = null!;

        [MaxLength(120)]
        public string? City { get; set; }

        [MaxLength(50)]
        public string? Status { get; set; } = "Active";

        public DateTime? LastActiveOn { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }
    }
}
