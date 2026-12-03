using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class StoreUser
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(450)]
        public required string UserId { get; set; }

        [ForeignKey("UserId")]
        public ApplicationUser? User { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey("StoreId")]
        public Store? Store { get; set; }

        public int? BranchId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
