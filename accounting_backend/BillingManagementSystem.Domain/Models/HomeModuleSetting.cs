using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class HomeModuleSetting
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        public bool RetailModule { get; set; } = false;

        public bool RentalModule { get; set; } = false;

        public bool LaundryModule { get; set; } = false;

        public bool ServiceRegisterModule { get; set; } = false;

        public bool KotModule { get; set; } = false;

        public bool ResortModule { get; set; } = false;

        public bool CrmModule { get; set; } = false;
    }
}
