using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class CustomerSupport
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        public int? BranchId { get; set; }

        [Required]
        public int CustomerId { get; set; }

        // Auto-generated per store, e.g. COMP-01
        [Required]
        [MaxLength(30)]
        public string ComplaintCode { get; set; } = string.Empty;

        [Required]
        [MaxLength(2000)]
        public string Issue { get; set; } = string.Empty;

        [MaxLength(4000)]
        public string? Solution { get; set; }

        // Open, Processing, Closed
        [Required]
        [MaxLength(20)]
        public string Status { get; set; } = "Open";

        // online or onsite
        [MaxLength(20)]
        public string? ServiceMode { get; set; }

        [MaxLength(20)]
        public string? AlternativeNumber { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? Payment { get; set; }

        [MaxLength(50)]
        public string? PaymentMethod { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey(nameof(CustomerId))]
        public virtual Customer? Customer { get; set; }

        [ForeignKey(nameof(StoreId))]
        public virtual Store? Store { get; set; }

        [ForeignKey(nameof(BranchId))]
        public virtual Branch? Branch { get; set; }

        public virtual ICollection<CustomerSupportAsset> Assets { get; set; } = new List<CustomerSupportAsset>();
    }
}
