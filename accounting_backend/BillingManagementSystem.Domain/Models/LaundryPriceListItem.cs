using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class LaundryPriceListItem
    {
        [Key]
        public int Id { get; set; }

        public int LaundryPriceListId { get; set; }

        public int? ItemId { get; set; }

        public int? VariantId { get; set; }

        public decimal LaundryRate { get; set; }

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public LaundryPriceList? LaundryPriceList { get; set; }
    }
}
