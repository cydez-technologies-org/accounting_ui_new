using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class UpiAccount
    {
        [Key]
        public int Id { get; set; }

        public int StoreId { get; set; }
        public int BranchId { get; set; }

        [Required]
        [MaxLength(100)]
        public string UpiId { get; set; } = string.Empty;

        [MaxLength(100)]
        public string? AccountName { get; set; }

        public bool IsDefault { get; set; } = false;

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey("StoreId")]
        public virtual Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }
    }
}
