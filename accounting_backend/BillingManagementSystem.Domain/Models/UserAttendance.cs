using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class UserAttendance
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        public int? BranchId { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        [Column(TypeName = "date")]
        public DateTime Date { get; set; }

        public bool FullDay { get; set; }

        public bool HalfDay { get; set; }

        public bool Leave { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey(nameof(UserId))]
        public virtual ApplicationUser? User { get; set; }

        [ForeignKey(nameof(StoreId))]
        public virtual Store? Store { get; set; }
    }
}
