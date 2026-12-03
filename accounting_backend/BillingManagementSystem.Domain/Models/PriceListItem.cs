using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class PriceListItem
    {
        [Key]
        public int Id { get; set; }

        public int PriceListId { get; set; }

        public int? ItemId { get; set; }

        public int? VariantId { get; set; }

        public decimal SaleRate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public PriceList? PriceList { get; set; }
        public Item? Item { get; set; }
        public ItemVariant? ItemVariant { get; set; }
    }
}
