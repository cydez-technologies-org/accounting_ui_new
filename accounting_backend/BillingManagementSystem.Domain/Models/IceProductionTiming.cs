using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class IceProductionTiming
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        public int? BranchId { get; set; }

        public int NotSaleableFromHour { get; set; }

        public int NotSaleableToHour { get; set; }

        public int HalfProductionFromHour { get; set; }

        public int HalfProductionToHour { get; set; }

        public int FullProductionFromHour { get; set; }
    }
}
