using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class CustomerAsset
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        public int? BranchId { get; set; }

        [Required]
        public int CustomerId { get; set; }

        [Required]
        public int ProductId { get; set; }

        // Source table for ProductId: "item" (Items) or "product" (CrmProducts).
        [MaxLength(20)]
        public string ProductType { get; set; } = "item";

        public DateTime? AcquisitionDate { get; set; }

        public DateTime? LastAmcPaidDate { get; set; }

        // AMC duration in days
        // Calculated as AcquisitionDate + AmcDuration (in days)
        public int AmcDuration { get; set; }

        public DateTime? AmcExpiryDate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal AmcAmount { get; set; }

        [MaxLength(200)]
        public string? UniqueKey { get; set; }

        [MaxLength(1000)]
        public string? Remarks { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        [ForeignKey(nameof(CustomerId))]
        public virtual Customer? Customer { get; set; }

        [ForeignKey(nameof(StoreId))]
        public virtual Store? Store { get; set; }

        [ForeignKey(nameof(BranchId))]
        public virtual Branch? Branch { get; set; }
    }
}
