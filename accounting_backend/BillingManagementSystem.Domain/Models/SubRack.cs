using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class SubRack
    {
        [Key]
        public int SubRackId { get; set; }

        public int? StoreId { get; set; }

        public int RackId { get; set; }

        [ForeignKey(nameof(RackId))]
        public IceRack? Rack { get; set; }

        [MaxLength(100)]
        public string SubRackName { get; set; } = string.Empty;
    }
}
