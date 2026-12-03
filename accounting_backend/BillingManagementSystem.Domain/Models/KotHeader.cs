using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Enums;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class KotHeader
    {
        [Key]
        public int Id { get; set; }

        [MaxLength(50)]
        public string KotNo { get; set; } = string.Empty;

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        public int? CustomerId { get; set; }

        [MaxLength(200)]
        public string CustomerName { get; set; } = string.Empty;

        public int? OrderTypeId { get; set; }

        /// <summary>
        /// Comma-separated table numbers (e.g., "T1,T5,T8")
        /// </summary>
        [MaxLength(500)]
        public string? TableNo { get; set; }

        [MaxLength(500)]
        public string? KotNote { get; set; }

        [MaxLength(10)]
        public string? TaxType { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Total { get; set; }

        /// <summary>
        /// Optional delivery charge included in Total (defaults to 0).
        /// </summary>
        [Column(TypeName = "decimal(18,2)")]
        public decimal DeliveryCharge { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal InvoiceDiscountPercent { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Discount { get; set; }

        public KotStatus Status { get; set; } = KotStatus.Pending;

        [MaxLength(30)]
        public string? PaymentMethod { get; set; }

        public PaymentStatus PaymentStatus { get; set; } = PaymentStatus.Unpaid;

        [Column(TypeName = "decimal(18,2)")]
        public decimal CashGiven { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal BalanceGiven { get; set; }

        /// <summary>
        /// Linked SalesHeader ID (populated when Quick Bill or when KOT is billed later)
        /// </summary>
        public int? SalesHeaderId { get; set; }

        [ForeignKey("SalesHeaderId")]
        public virtual SalesHeader? SalesHeader { get; set; }

        public int? GuestCheckInId { get; set; }

        [ForeignKey("GuestCheckInId")]
        public virtual GuestCheckIn? GuestCheckIn { get; set; }

        public DateTime? BillDates { get; set; }

        public string? CreatedByUserId { get; set; }
        public virtual ApplicationUser? CreatedByUser { get; set; }

        public bool GenerateBillStatus { get; set; } = false;

        /// <summary>
        /// If this KOT was merged into another KOT, stores the primary KOT's Id.
        /// Null means this KOT is not merged (or is the primary KOT in a merge).
        /// </summary>
        public int? MergedIntoKotId { get; set; }

        /// <summary>
        /// "individual" (default) or "Merged" when this KOT is the primary KOT in a merge.
        /// </summary>
        [MaxLength(20)]
        public string InvoiceStatus { get; set; } = "individual";

        [MaxLength(20)]
        public string TakeawayStatus { get; set; } = "Pending";

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public virtual ICollection<KotItem> KotItems { get; set; } = new List<KotItem>();
    }
}
