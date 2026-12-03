using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class IceRack
    {
        [Key]
        public int RackId { get; set; }

        public int? StoreId { get; set; }

        public int? BranchId { get; set; }

        [MaxLength(100)]
        public string RackName { get; set; } = string.Empty;

        public int SubRackCount { get; set; }

        public ICollection<SubRack> SubRacks { get; set; } = new List<SubRack>();
    }
}
