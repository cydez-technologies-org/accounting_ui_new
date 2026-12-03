using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace BillingManagementSystem.Domain.Models
{
    public class CustomerSupportAsset
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int CustomerSupportId { get; set; }

        [Required]
        public int CustomerAssetId { get; set; }

        [ForeignKey(nameof(CustomerSupportId))]
        public virtual CustomerSupport? CustomerSupport { get; set; }

        [ForeignKey(nameof(CustomerAssetId))]
        public virtual CustomerAsset? CustomerAsset { get; set; }
    }
}
