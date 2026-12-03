using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class AppModuleSetting
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        public bool RentalModule { get; set; } = false;

        public bool LaundryModule { get; set; } = false;

        public bool OnlineStoreModule { get; set; } = false;

        public bool ServiceRegisterModule { get; set; } = false;

        public bool OpticalModule { get; set; } = false;

        public bool ResortModule { get; set; } = false;

        public bool CrmModule { get; set; } = false;

        public bool SaloonModule { get; set; } = false;

        public bool AttendanceModule { get; set; } = false;

        public bool CakeOrderModule { get; set; } = false;

        public bool IceProductionModule { get; set; } = false;
    }
}
