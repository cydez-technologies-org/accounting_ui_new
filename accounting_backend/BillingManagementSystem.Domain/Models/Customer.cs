using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class Customer
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public required string Name { get; set; }

        [MaxLength(100)]
        public string? CustomersId { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }

        [MaxLength(200)]
        public string? Location { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Balance { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TotalPurchases { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CreditLimit { get; set; } = 0;

        public int? CreditDuedate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal OpeningBalance { get; set; } = 0;

        [MaxLength(15)]
        public string? GSTIN { get; set; }

        // Buyer account linkage (nullable - linked when buyer registers on online store)
        public string? BuyerUserId { get; set; }

        // Multi-tenant fields
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        // Ledger linkage
        public int? LedgerId { get; set; }

        // Navigation properties
        [ForeignKey("BuyerUserId")]
        public virtual ApplicationUser? BuyerUser { get; set; }

        [ForeignKey("BranchId")]
        public virtual Branch? Branch { get; set; }


        [ForeignKey("LedgerId")]
        public virtual Ledger? Ledger { get; set; }
    }
}