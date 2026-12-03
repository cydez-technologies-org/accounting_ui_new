using BillingManagementSystem.Domain.Enums;
using System.ComponentModel.DataAnnotations;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class AccountGroup
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [Required]
        [MaxLength(50)]
        public required string GroupCode { get; set; }

        [Required]
        [MaxLength(200)]
        public required string GroupName { get; set; }

        [Required]
        public int BaseGroupId { get; set; }

        [Required]
        public AccountGroupCategory Category { get; set; }

        public DateTime CreatedDate { get; set; } = DateTimeHelper.IndianNow;
        public DateTime? ModifiedDate { get; set; }

        // Navigation property for ledgers
        public ICollection<Ledger> Ledgers { get; set; } = new List<Ledger>();
    }
}
