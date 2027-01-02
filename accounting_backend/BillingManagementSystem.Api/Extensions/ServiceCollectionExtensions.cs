using BillingManagementSystem.Api.Filters;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Application.Services.OpeningStock;
using BillingManagementSystem.Application.Services.StockAdjustment;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Infrastructure.Repositories;
using BillingManagementSystem.Infrastructure.Services;

namespace BillingManagementSystem.Api.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            services.AddScoped<BillingManagementSystem.Domain.Interfaces.IRazorpayOrderRepository, BillingManagementSystem.Infrastructure.Repositories.RazorpayOrderRepository>();
            // Email sender
            services.AddSingleton<IEmailSender, SmtpEmailSender>();

            // WhatsApp sender
            services.AddHttpClient<IWhatsAppSender, WhatsAppSender>();

            // JWT Token Service
            services.AddScoped<IJwtTokenService, JwtTokenService>();

            // Tenant Service - Scoped per request
            services.AddScoped<ITenantService, TenantService>();

            // Storefront website addresses (host → store/branch), cached in memory
            services.AddScoped<BillingManagementSystem.Api.Services.StorefrontDomainService>();
            services.AddSingleton<BillingManagementSystem.Api.Services.PaymentSecretProtector>();
            services.AddScoped<BillingManagementSystem.Api.Services.ShopRazorpayClient>();
            services.AddScoped<BillingManagementSystem.Api.Services.ShopPaymentAccounts>();
            services.AddScoped<BillingManagementSystem.Api.Services.StorefrontPaymentService>();

            services.AddScoped<IExecutiveRepository, ExecutiveRepository>();
            services.AddScoped<ISalesmanRepository, SalesmanRepository>();
            services.AddScoped<IManufacturerRepository, ManufacturerRepository>();
            services.AddScoped<ICustomerRepository, CustomerRepository>();
            services.AddScoped<ICustomerAreaRepository, CustomerAreaRepository>();
            services.AddScoped<IChannelRepository, ChannelRepository>();
            services.AddScoped<IVendorRepository, VendorRepository>();
            services.AddScoped<ILedgerRepository, LedgerRepository>();
            services.AddScoped<ICategoryRepository, CategoryRepository>();
            services.AddScoped<IItemRepository, ItemRepository>();
            services.AddScoped<DeliveryNoteRepository>();
            services.AddScoped<IStoreRepository, StoreRepository>();

            services.AddScoped<ISalesReturnRepository, SalesReturnRepository>();
           

            services.AddScoped<IPurchaseRepository, PurchaseRepository>();

            services.AddScoped<IPurchaseReturnRepository,PurchaseReturnRepository>();
            services.AddScoped<IPurchaseOrderRepository, PurchaseOrderRepository>();
            services.AddScoped<IQuotationRepository, QuotationRepository>();
            services.AddScoped<IBranchRepository, BranchRepository>();
            // Application services
            services.AddScoped<IAccountService, AccountService>();
            services.AddScoped<IExecutiveService, ExecutiveService>();
            services.AddScoped<ISalesmanService, SalesmanService>();
            services.AddScoped<IManufacturerService, ManufacturerService>();
            services.AddScoped<ICustomerService, CustomerService>();
            services.AddScoped<ICustomerAreaService, CustomerAreaService>();
            services.AddScoped<IChannelService, ChannelService>();
            services.AddScoped<IVendorService, VendorService>();
            services.AddScoped<ILedgerService, LedgerService>();
            services.AddScoped<IStatementOfAccountService, StatementOfAccountService>();
            services.AddScoped<ICategoryService, CategoryService>();
            services.AddScoped<IItemService, ItemService>();
            services.AddScoped<IStoreService, StoreService>();
            // Register ReceiptNote repository
            services.AddScoped<IReceiptNoteRepository, ReceiptNoteRepository>();

            services.AddScoped<ISalesReturnService, SalesReturnService>();
            services.AddScoped<IPosService, PosService>();

            services.AddScoped<IRentalSaleService, RentalSaleService>();
            services.AddScoped<ISaloonAppointmentService, SaloonAppointmentService>();
            services.AddScoped<ILaundryOrderService, LaundryOrderService>();

            // Ice Management
            services.AddScoped<IIceRackService, IceRackService>();
            services.AddScoped<ISubRackService, SubRackService>();
            services.AddScoped<IIceProductionTimingService, IceProductionTimingService>();

            // Razorpay
            services.AddScoped<RazorpayService>();

            services.AddScoped<IInvoiceService, InvoiceService>();
            services.AddScoped<IInvoicePdfService, InvoicePdfService>();
            services.AddScoped<A4InvoicePdfService>();
            services.AddScoped<WtsParserService>();

            services.AddScoped<IPurchaseService, PurchaseService>();
            services.AddScoped<IPurchaseOrderService, PurchaseOrderService>();
            services.AddScoped<IPurchaseReturnService, PurchaseReturnService>();

            // Register ReceiptNote service
            services.AddScoped<IReceiptNoteService, ReceiptNoteService>();

            // Register DeliveryItemNote repository and service
            services.AddScoped<IDeliveryItemNoteRepository, DeliveryItemNoteRepository>();
            services.AddScoped<IDeliveryItemNoteService, DeliveryItemNoteService>();

            // Register OpeningStock service
            services.AddScoped<IOpeningStockService, OpeningStockService>();
            
            // Register StockAdjustment service
            services.AddScoped<IStockAdjustmentService, StockAdjustmentService>();
            
            services.AddScoped<IQuotationService, QuotationService>();
            services.AddScoped<DeliveryNoteService>();
            services.AddScoped<IBranchService, BranchService>();
            services.AddScoped<IPermissionService, PermissionService>();
            services.AddScoped<IAccountGroupService, AccountGroupService>();

            // Service Register Template
            services.AddScoped<IServiceRegisterTemplateRepository, ServiceRegisterTemplateRepository>();
            services.AddScoped<IServiceRegisterTemplateService, ServiceRegisterTemplateService>();

            // Service Register Entry
            services.AddScoped<IServiceRegisterEntryRepository, ServiceRegisterEntryRepository>();
            services.AddScoped<IServiceRegisterEntryService, ServiceRegisterEntryService>();

            // Distributor Service (SuperAdmin only)
            services.AddScoped<IDistributorService, DistributorService>();
            
            // Dealer Repository and Service (Distributor only)
            services.AddScoped<IDealerRepository, DealerRepository>();
            services.AddScoped<BillingManagementSystem.Application.Services.Interfaces.IDealerService, DealerService>();

            // Plan Repository and Service
            services.AddScoped<IPlanRepository, PlanRepository>();
            services.AddScoped<PlanService>();

            // Payment Voucher
            services.AddScoped<IPaymentVoucherRepository, PaymentVoucherRepository>();
            services.AddScoped<IPaymentVoucherService, PaymentVoucherService>();

            // Receipt Voucher
            services.AddScoped<IReceiptVoucherRepository, ReceiptVoucherRepository>();
            services.AddScoped<IReceiptVoucherService, ReceiptVoucherService>();

            // Key Management
            services.AddScoped<IKeyTransactionRepository, KeyTransactionRepository>();
            services.AddScoped<IKeyUsageRepository, KeyUsageRepository>();
            services.AddScoped<IKeyManagementService, KeyManagementService>();

            // Subscription
            services.AddScoped<ISubscriptionRepository, SubscriptionRepository>();
            services.AddScoped<ISubscriptionService, SubscriptionService>();

            // Dealer Dashboard
            services.AddScoped<IDealerDashboardService, DealerDashboardService>();

            // Dealer Sales Report
            services.AddScoped<IDealerSalesReportService, DealerSalesReportService>();

            // Module Repository and Service
            services.AddScoped<IModuleRepository, ModuleRepository>();
            services.AddScoped<ModuleService>();

            // UserModule Repository and Service
            services.AddScoped<IUserModuleRepository, UserModuleRepository>();
            services.AddScoped<UserModuleService>();

            // Order Type Service (KOT)
            services.AddScoped<IOrderTypeService, OrderTypeService>();

            // KOT Sale Service (Generate KOT / Quick Bill)
            services.AddScoped<IKotSaleService, KotSaleService>();

            // Item Order Type Price Service (KOT bulk price by order type)
            services.AddScoped<IItemOrderTypePriceService, ItemOrderTypePriceService>();

            // App Version Service (In-App Update)
            services.AddScoped<IAppVersionService, AppVersionService>();

            // Printer Service (KOT)
            services.AddScoped<IPrinterService, PrinterService>();

            // Activity Log
            services.AddScoped<IActivityLogService, ActivityLogService>();
            services.AddScoped<ActivityLogActionFilter>();

            // Branch Table
            services.AddScoped<IBranchTableRepository, BranchTableRepository>();
            services.AddScoped<BranchTableService>();

            // Branch Barcode Setting
            services.AddScoped<IBranchBarcodeSettingService, BranchBarcodeSettingService>();

            // Expense Tracker
            services.AddScoped<IExpenseTrackerService, ExpenseTrackerService>();

            // Price List
            services.AddScoped<IPriceListService, PriceListService>();
            services.AddScoped<ILaundryPriceListService, LaundryPriceListService>();

            // Recipe Management
            services.AddScoped<IRecipeRepository, RecipeRepository>();
            services.AddScoped<IRecipeService, RecipeService>();

            // App Module Settings
            services.AddScoped<IAppModuleSettingService, AppModuleSettingService>();

            // Quick Action Settings
            services.AddScoped<IQuickActionSettingService, QuickActionSettingService>();

            // Home Module Settings
            services.AddScoped<IHomeModuleSettingService, HomeModuleSettingService>();

            // BOM (Bill of Materials)
            services.AddScoped<IBOMRepository, BOMRepository>();
            services.AddScoped<IBOMService, BOMService>();

            // Production Entry
            services.AddScoped<IProductionEntryRepository, ProductionEntryRepository>();
            services.AddScoped<IProductionEntryService, ProductionEntryService>();

            // Room Management
            services.AddScoped<IRoomRepository, RoomRepository>();
            services.AddScoped<IRoomService, RoomService>();

            // Guest Check-In
            services.AddScoped<IGuestCheckInRepository, GuestCheckInRepository>();
            services.AddScoped<IGuestCheckInService, GuestCheckInService>();

            return services;
        }
    }
}