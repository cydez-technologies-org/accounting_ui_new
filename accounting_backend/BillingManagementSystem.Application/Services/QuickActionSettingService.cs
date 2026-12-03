using BillingManagementSystem.Application.Dtos.QuickAction;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class QuickActionSettingService : IQuickActionSettingService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;

        public QuickActionSettingService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        public async Task<QuickActionSettingDto> GetAsync()
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userId = _tenantService.GetCurrentUserId();
            var entity = await _db.QuickActionSettings
                .FirstOrDefaultAsync(x => x.StoreId == storeId && x.UserId == userId);

            if (entity == null)
            {
                return new QuickActionSettingDto
                {
                    PurchaseEntry = true,
                    QuickAdd = true,
                    PaymentVoucher = true,
                    ReceiptVoucher = true,
                    CrmDashboard = false,
                    Leads = false,
                    CustomerAssets = false,
                    CustomerSupport = false,
                    RentalSales = false,
                    RentalOverview = false,
                    RentalHistory = false,
                    RentalReturn = false,
                    LaundryPricelist = false,
                    LaundryOrder = false,
                    LaundryStatus = false,
                    LaundryHistory = false,
                    ServiceRegisterTemplates = false,
                    ServiceRegister = false,
                    ServiceRegisterEntries = false,
                    SaloonCalender = false,
                    SaloonAppointments = false,
                    SaloonChannels = false,
                    AttendanceUserInfo = false,
                    Attendance = false,
                    AttendanceReport = false,
                    CakeOrderCalendar = false,
                    OrdersInfo = false,
                    TakecakeOrder = false,
                    OnlineStore = false,
                    OnlineCatalog = false,
                    OnlineOrders = false,
                    RoomType = false,
                    Room = false,
                    GuestCheckin = false,
                    CheckinAndoutHistory = false
                };
            }

            return new QuickActionSettingDto
            {
                PurchaseEntry = entity.PurchaseEntry,
                QuickAdd = entity.QuickAdd,
                PaymentVoucher = entity.PaymentVoucher,
                ReceiptVoucher = entity.ReceiptVoucher,
                CrmDashboard = entity.CrmDashboard,
                Leads = entity.Leads,
                CustomerAssets = entity.CustomerAssets,
                CustomerSupport = entity.CustomerSupport,
                RentalSales = entity.RentalSales,
                RentalOverview = entity.RentalOverview,
                RentalHistory = entity.RentalHistory,
                RentalReturn = entity.RentalReturn,
                LaundryPricelist = entity.LaundryPricelist,
                LaundryOrder = entity.LaundryOrder,
                LaundryStatus = entity.LaundryStatus,
                LaundryHistory = entity.LaundryHistory,
                ServiceRegisterTemplates = entity.ServiceRegisterTemplates,
                ServiceRegister = entity.ServiceRegister,
                ServiceRegisterEntries = entity.ServiceRegisterEntries,
                SaloonCalender = entity.SaloonCalender,
                SaloonAppointments = entity.SaloonAppointments,
                SaloonChannels = entity.SaloonChannels,
                AttendanceUserInfo = entity.AttendanceUserInfo,
                Attendance = entity.Attendance,
                AttendanceReport = entity.AttendanceReport,
                CakeOrderCalendar = entity.CakeOrderCalendar,
                OrdersInfo = entity.OrdersInfo,
                TakecakeOrder = entity.TakecakeOrder,
                OnlineStore = entity.OnlineStore,
                OnlineCatalog = entity.OnlineCatalog,
                OnlineOrders = entity.OnlineOrders,
                RoomType = entity.RoomType,
                Room = entity.Room,
                GuestCheckin = entity.GuestCheckin,
                CheckinAndoutHistory = entity.CheckinAndoutHistory
            };
        }

        public async Task<QuickActionSettingDto> SaveAsync(QuickActionSettingDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var userId = _tenantService.GetCurrentUserId();
            var entity = await _db.QuickActionSettings
                .FirstOrDefaultAsync(x => x.StoreId == storeId && x.UserId == userId);

            if (entity == null)
            {
                entity = new QuickActionSetting
                {
                    StoreId = storeId,
                    UserId = userId,
                    PurchaseEntry = dto.PurchaseEntry,
                    QuickAdd = dto.QuickAdd,
                    PaymentVoucher = dto.PaymentVoucher,
                    ReceiptVoucher = dto.ReceiptVoucher,
                    CrmDashboard = dto.CrmDashboard,
                    Leads = dto.Leads,
                    CustomerAssets = dto.CustomerAssets,
                    CustomerSupport = dto.CustomerSupport,
                    RentalSales = dto.RentalSales,
                    RentalOverview = dto.RentalOverview,
                    RentalHistory = dto.RentalHistory,
                    RentalReturn = dto.RentalReturn,
                    LaundryPricelist = dto.LaundryPricelist,
                    LaundryOrder = dto.LaundryOrder,
                    LaundryStatus = dto.LaundryStatus,
                    LaundryHistory = dto.LaundryHistory,
                    ServiceRegisterTemplates = dto.ServiceRegisterTemplates,
                    ServiceRegister = dto.ServiceRegister,
                    ServiceRegisterEntries = dto.ServiceRegisterEntries,
                    SaloonCalender = dto.SaloonCalender,
                    SaloonAppointments = dto.SaloonAppointments,
                    SaloonChannels = dto.SaloonChannels,
                    AttendanceUserInfo = dto.AttendanceUserInfo,
                    Attendance = dto.Attendance,
                    AttendanceReport = dto.AttendanceReport,
                    CakeOrderCalendar = dto.CakeOrderCalendar,
                    OrdersInfo = dto.OrdersInfo,
                    TakecakeOrder = dto.TakecakeOrder,
                    OnlineStore = dto.OnlineStore,
                    OnlineCatalog = dto.OnlineCatalog,
                    OnlineOrders = dto.OnlineOrders,
                    RoomType = dto.RoomType,
                    Room = dto.Room,
                    GuestCheckin = dto.GuestCheckin,
                    CheckinAndoutHistory = dto.CheckinAndoutHistory
                };
                _db.QuickActionSettings.Add(entity);
            }
            else
            {
                entity.PurchaseEntry = dto.PurchaseEntry;
                entity.QuickAdd = dto.QuickAdd;
                entity.PaymentVoucher = dto.PaymentVoucher;
                entity.ReceiptVoucher = dto.ReceiptVoucher;
                entity.CrmDashboard = dto.CrmDashboard;
                entity.Leads = dto.Leads;
                entity.CustomerAssets = dto.CustomerAssets;
                entity.CustomerSupport = dto.CustomerSupport;
                entity.RentalSales = dto.RentalSales;
                entity.RentalOverview = dto.RentalOverview;
                entity.RentalHistory = dto.RentalHistory;
                entity.RentalReturn = dto.RentalReturn;
                entity.LaundryPricelist = dto.LaundryPricelist;
                entity.LaundryOrder = dto.LaundryOrder;
                entity.LaundryStatus = dto.LaundryStatus;
                entity.LaundryHistory = dto.LaundryHistory;
                entity.ServiceRegisterTemplates = dto.ServiceRegisterTemplates;
                entity.ServiceRegister = dto.ServiceRegister;
                entity.ServiceRegisterEntries = dto.ServiceRegisterEntries;
                entity.SaloonCalender = dto.SaloonCalender;
                entity.SaloonAppointments = dto.SaloonAppointments;
                entity.SaloonChannels = dto.SaloonChannels;
                entity.AttendanceUserInfo = dto.AttendanceUserInfo;
                entity.Attendance = dto.Attendance;
                entity.AttendanceReport = dto.AttendanceReport;
                entity.CakeOrderCalendar = dto.CakeOrderCalendar;
                entity.OrdersInfo = dto.OrdersInfo;
                entity.TakecakeOrder = dto.TakecakeOrder;
                entity.OnlineStore = dto.OnlineStore;
                entity.OnlineCatalog = dto.OnlineCatalog;
                entity.OnlineOrders = dto.OnlineOrders;
                entity.RoomType = dto.RoomType;
                entity.Room = dto.Room;
                entity.GuestCheckin = dto.GuestCheckin;
                entity.CheckinAndoutHistory = dto.CheckinAndoutHistory;
                _db.QuickActionSettings.Update(entity);
            }

            await _db.SaveChangesAsync();

            return new QuickActionSettingDto
            {
                PurchaseEntry = entity.PurchaseEntry,
                QuickAdd = entity.QuickAdd,
                PaymentVoucher = entity.PaymentVoucher,
                ReceiptVoucher = entity.ReceiptVoucher,
                CrmDashboard = entity.CrmDashboard,
                Leads = entity.Leads,
                CustomerAssets = entity.CustomerAssets,
                CustomerSupport = entity.CustomerSupport,
                RentalSales = entity.RentalSales,
                RentalOverview = entity.RentalOverview,
                RentalHistory = entity.RentalHistory,
                RentalReturn = entity.RentalReturn,
                LaundryPricelist = entity.LaundryPricelist,
                LaundryOrder = entity.LaundryOrder,
                LaundryStatus = entity.LaundryStatus,
                LaundryHistory = entity.LaundryHistory,
                ServiceRegisterTemplates = entity.ServiceRegisterTemplates,
                ServiceRegister = entity.ServiceRegister,
                ServiceRegisterEntries = entity.ServiceRegisterEntries,
                SaloonCalender = entity.SaloonCalender,
                SaloonAppointments = entity.SaloonAppointments,
                SaloonChannels = entity.SaloonChannels,
                AttendanceUserInfo = entity.AttendanceUserInfo,
                Attendance = entity.Attendance,
                AttendanceReport = entity.AttendanceReport,
                CakeOrderCalendar = entity.CakeOrderCalendar,
                OrdersInfo = entity.OrdersInfo,
                TakecakeOrder = entity.TakecakeOrder,
                OnlineStore = entity.OnlineStore,
                OnlineCatalog = entity.OnlineCatalog,
                OnlineOrders = entity.OnlineOrders,
                RoomType = entity.RoomType,
                Room = entity.Room,
                GuestCheckin = entity.GuestCheckin,
                CheckinAndoutHistory = entity.CheckinAndoutHistory
            };
        }
    }
}
