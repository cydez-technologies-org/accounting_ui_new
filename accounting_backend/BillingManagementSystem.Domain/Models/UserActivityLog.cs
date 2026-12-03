using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class UserActivityLog
    {
        [Key]
        public long Id { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        [ForeignKey(nameof(UserId))]
        public ApplicationUser? User { get; set; }

        [Required]
        [MaxLength(50)]
        public string Action { get; set; } = string.Empty;

        [MaxLength(500)]
        public string? Description { get; set; }

        [MaxLength(100)]
        public string? EntityType { get; set; }

        [MaxLength(100)]
        public string? EntityId { get; set; }

        // Human-readable summary of what changed (used by invoice-based activity report).
        public string? Changes { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? AmountBefore { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? AmountAfter { get; set; }

        [MaxLength(50)]
        public string? IpAddress { get; set; }

        [MaxLength(500)]
        public string? UserAgent { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        public DateTime Timestamp { get; set; }
    }
}
