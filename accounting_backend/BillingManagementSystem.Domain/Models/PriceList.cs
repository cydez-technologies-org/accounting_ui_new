using System.ComponentModel.DataAnnotations;
using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Domain.Models
{
    public class PriceList
    {
        [Key]
        public int Id { get; set; }

        public int BranchId { get; set; }

        public int StoreId { get; set; }

        [Required]
        [MaxLength(100)]
        public string PriceListName { get; set; } = string.Empty;

        public PriceListAdjustmentType AdjustmentType { get; set; }

        public decimal AdjustmentValue { get; set; }

        public PriceListType PriceListType { get; set; }

        public PriceListBaseValue BaseValue { get; set; }

        public PriceListBaseValueType BaseValueType { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public Branch? Branch { get; set; }
    }
}
