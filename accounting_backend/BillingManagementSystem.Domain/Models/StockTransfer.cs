using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class StockTransfer
    {
        public int Id { get; set; }

        public int? StoreId { get; set; }

        /// <summary>Branch from which stock is being sent</summary>
        public int FromBranchId { get; set; }

        /// <summary>Branch to which stock is being received</summary>
        public int ToBranchId { get; set; }

        [MaxLength(50)]
        public string? TransferNo { get; set; }

        public DateTime TransferDate { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(500)]
        public string? Remarks { get; set; }

        public string? CreatedByUserId { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        public virtual ICollection<StockTransferItem> Items { get; set; } = new List<StockTransferItem>();
    }

    public class StockTransferItem
    {
        public int Id { get; set; }

        public int StockTransferId { get; set; }
        public virtual StockTransfer? StockTransfer { get; set; }

        /// <summary>Item in the source (FromBranch)</summary>
        public int FromItemId { get; set; }

        /// <summary>Item in the destination (ToBranch). Null if item doesn't exist in target branch.</summary>
        public int? ToItemId { get; set; }

        [MaxLength(200)]
        public string ItemName { get; set; } = string.Empty;

        [MaxLength(50)]
        public string? ItemCode { get; set; }

        public int? VariantId { get; set; }

        [MaxLength(200)]
        public string? VariantName { get; set; }

        [Column(TypeName = "decimal(18,3)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CostRate { get; set; }
    }
}
