using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class QuickActionSetting
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [MaxLength(450)]
        public string? UserId { get; set; }

        public bool PurchaseEntry { get; set; } = true;

        public bool QuickAdd { get; set; } = true;

        public bool PaymentVoucher { get; set; } = true;

        public bool ReceiptVoucher { get; set; } = true;

        public bool CrmDashboard { get; set; } = false;

        public bool Leads { get; set; } = false;

        public bool CustomerAssets { get; set; } = false;

        public bool CustomerSupport { get; set; } = false;

        public bool RentalSales { get; set; } = false;

        public bool RentalOverview { get; set; } = false;

        public bool RentalHistory { get; set; } = false;

        public bool RentalReturn { get; set; } = false;

        public bool LaundryPricelist { get; set; } = false;

        public bool LaundryOrder { get; set; } = false;

        public bool LaundryStatus { get; set; } = false;

        public bool LaundryHistory { get; set; } = false;

        public bool ServiceRegisterTemplates { get; set; } = false;

        public bool ServiceRegister { get; set; } = false;

        public bool ServiceRegisterEntries { get; set; } = false;

        public bool SaloonCalender { get; set; } = false;

        public bool SaloonAppointments { get; set; } = false;

        public bool SaloonChannels { get; set; } = false;

        public bool AttendanceUserInfo { get; set; } = false;

        public bool Attendance { get; set; } = false;

        public bool AttendanceReport { get; set; } = false;

        public bool CakeOrderCalendar { get; set; } = false;

        public bool OrdersInfo { get; set; } = false;

        public bool TakecakeOrder { get; set; } = false;

        public bool OnlineStore { get; set; } = false;

        public bool OnlineCatalog { get; set; } = false;

        public bool OnlineOrders { get; set; } = false;

        public bool RoomType { get; set; } = false;

        public bool Room { get; set; } = false;

        public bool GuestCheckin { get; set; } = false;

        public bool CheckinAndoutHistory { get; set; } = false;
    }
}
