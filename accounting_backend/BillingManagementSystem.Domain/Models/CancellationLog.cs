using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class CancellationLog
    {
        [Key]
        public long Id { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        [Required]
        [MaxLength(30)]
        public string Type { get; set; } = string.Empty; // "InvoiceDelete", "KotDelete", "KotItemCancel"

        [MaxLength(50)]
        public string? InvoiceNumber { get; set; }

        [MaxLength(50)]
        public string? KotNo { get; set; }

        [MaxLength(200)]
        public string? ItemName { get; set; }

        [Column(TypeName = "decimal(18,3)")]
        public decimal CancelQuantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }

        [MaxLength(450)]
        public string? CancelledByUserId { get; set; }

        public DateTime CancelledAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
