using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class AdditionalBarcode
    {
        [Key]
        public int Id { get; set; }

        public int ItemId { get; set; }

        [ForeignKey("ItemId")]
        public Item? Item { get; set; }

        [Required]
        [MaxLength(100)]
        public string Barcode { get; set; } = null!;

        public int? StoreId { get; set; }
    }
}
