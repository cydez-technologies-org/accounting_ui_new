using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class Ledger
    {
        [Key]
        public int Id { get; set; }

        [MaxLength(50)]
        public string? LedgerCode { get; set; }

        public int? StoreId { get; set; }

        public int? BranchId { get; set; }

        [Required]
        [MaxLength(200)]
        public required string Title { get; set; }

        [Required]
        public int AccountGroupId { get; set; }

        // Navigation properties
        [ForeignKey("StoreId")]
        public Store? Store { get; set; }

        [ForeignKey("BranchId")]
        public Branch? Branch { get; set; }

        [ForeignKey("AccountGroupId")]
        public AccountGroup? AccountGroup { get; set; }
    }
}
