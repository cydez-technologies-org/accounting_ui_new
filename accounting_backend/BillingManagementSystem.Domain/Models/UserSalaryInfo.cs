using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class UserSalaryInfo
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        // Full Time | Part Time
        [MaxLength(20)]
        public string? RoleType { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? Salary { get; set; }

        // Monthly | Weekly | Daily
        [MaxLength(20)]
        public string? SalaryType { get; set; }

        public int? DaysCount { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser? User { get; set; }

        [ForeignKey(nameof(StoreId))]
        public virtual Store? Store { get; set; }
    }
}
