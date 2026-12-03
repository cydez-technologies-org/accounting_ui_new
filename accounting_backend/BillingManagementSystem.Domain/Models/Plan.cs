using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class Plan
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string PlanName { get; set; } = string.Empty;

        [Required]
        [MaxLength(500)]
        public string Description { get; set; } = string.Empty;

        [Column(TypeName = "decimal(18,2)")]
        public decimal SaleRate { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal DiscountRate { get; set; }

        public int DurationInDays { get; set; } = 30; // Plan validity in days

        [MaxLength(20)]
        public string ProductType { get; set; } = "Retail"; // "Retail" or "KOT"

        [MaxLength(20)]
        public string PlanType { get; set; } = "Online"; // "Online" or "Offline"

        public string? Images { get; set; }  // Stored as JSON array of image URLs/paths

        public DateTime CreatedDate { get; set; } = DateTimeHelper.IndianNow;

        public DateTime UpdatedDate { get; set; } = DateTimeHelper.IndianNow;

        public bool IsActive { get; set; } = true;

        public string? CreatedBy { get; set; }

        public string? UpdatedBy { get; set; }

        // Optional: If plans are tenant-specific
        public int? DistributorId { get; set; }
        public virtual Distributor? Distributor { get; set; }
    }
}
