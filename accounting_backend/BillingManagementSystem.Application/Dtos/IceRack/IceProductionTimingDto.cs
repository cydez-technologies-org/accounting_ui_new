namespace BillingManagementSystem.Application.Dtos.IceRack
{
    public class IceProductionTimingDto
    {
        public int? BranchId { get; set; }
        public int NotSaleableFromHour { get; set; }
        public int NotSaleableToHour { get; set; }
        public int HalfProductionFromHour { get; set; }
        public int HalfProductionToHour { get; set; }
        public int FullProductionFromHour { get; set; }
    }
}
