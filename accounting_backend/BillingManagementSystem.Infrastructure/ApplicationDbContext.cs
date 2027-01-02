using BillingManagementSystem.Domain.Models;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Infrastructure
{
    public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
    {
        public DbSet<RazorpayOrder> RazorpayOrders { get; set; }
        public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options) 
            : base(options) { }

        public DbSet<Manufacturer> Manufacturers { get; set; }
        public DbSet<Customer> Customers { get; set; }
        public DbSet<CustomerArea> CustomerAreas { get; set; }
        public DbSet<Channel> Channels { get; set; }
        public DbSet<Salesman> Salesmen { get; set; }
        public DbSet<Vendor> Vendors { get; set; }
        public DbSet<Ledger> Ledgers { get; set; }
        public DbSet<Category> Categories { get; set; }
        public DbSet<Item> Items { get; set; }
        public DbSet<PurchaseHeader> PurchaseHeaders { get; set; }
        public DbSet<PurchaseItem> PurchaseItems { get; set; }
        public DbSet<PurchaseOrderHeader> PurchaseOrderHeaders { get; set; }
        public DbSet<PurchaseOrderItem> PurchaseOrderItems { get; set; }
        public DbSet<PurchaseReturn> PurchaseReturns { get; set; }
        public DbSet<PurchaseReturnItem> PurchaseReturnItems { get; set; }
        public DbSet<InventoryBatch> InventoryBatches { get; set; }
        public DbSet<SalesReturn> SalesReturns { get; set; }
        public DbSet<SalesReturnHeader> SalesReturnHeaders { get; set; }
        public DbSet<SalesReturnItem> SalesReturnItems { get; set; }

        public DbSet<SalesHeader> SalesHeaders { get; set; }
        public DbSet<SalesItem> SalesItems { get; set; }
        public DbSet<PaymentDetail> PaymentDetails { get; set; }

        public DbSet<DeliveryNote> DeliveryNotes { get; set; }
        public DbSet<DeliveryNoteItem> DeliveryNoteItems { get; set; }

        public DbSet<ReceiptNote> ReceiptNotes { get; set; }
        public DbSet<ReceiptNoteItem> ReceiptNoteItems { get; set; }

        public DbSet<DeliveryItemNote> DeliveryItemNotes { get; set; }
        public DbSet<DeliveryItemNoteItem> DeliveryItemNoteItems { get; set; }

        public DbSet<BOM> BOMs { get; set; }
        public DbSet<BOMFinalProduct> BOMFinalProducts { get; set; }
        public DbSet<BOMRawMaterial> BOMRawMaterials { get; set; }

        public DbSet<ProductionEntry> ProductionEntries { get; set; }
        public DbSet<ProductionFinalProductItem> ProductionFinalProductItems { get; set; }
        public DbSet<ProductionRawMaterialItem> ProductionRawMaterialItems { get; set; }

        public DbSet<OpeningStock> OpeningStocks { get; set; }

        public DbSet<QuotationHeader> QuotationHeaders { get; set; }
        public DbSet<QuotationItem> QuotationItems { get; set; }
        public DbSet<QuotationAdvancePayment> QuotationAdvancePayments { get; set; }

        public DbSet<Branch> Branches { get; set; }
        public DbSet<Store> Stores { get; set; }
        public DbSet<Distributor> Distributors { get; set; }
        public DbSet<Dealer> Dealers { get; set; }
        public DbSet<RefreshToken> RefreshTokens { get; set; }
        public DbSet<StoreUser> StoreUsers { get; set; }
        public DbSet<Permission> Permissions { get; set; }
        public DbSet<UserPermission> UserPermissions { get; set; }
        public DbSet<AccountGroup> AccountGroups { get; set; }
        public DbSet<JournalEntry> JournalEntries { get; set; }
        public DbSet<JournalEntryDetail> JournalEntryDetails { get; set; }
        public DbSet<InvoicePayment> InvoicePayments { get; set; }
        public DbSet<PaymentVoucher> PaymentVouchers { get; set; }
        public DbSet<PaymentVoucherEntry> PaymentVoucherEntries { get; set; }
        public DbSet<ReceiptVoucher> ReceiptVouchers { get; set; }
        public DbSet<ReceiptVoucherEntry> ReceiptVoucherEntries { get; set; }
        public DbSet<ReceiptSettings> ReceiptSettings { get; set; }
        public DbSet<InvoiceSettings> InvoiceSettings { get; set; }
        public DbSet<PaymentServices> PaymentServices { get; set; }
        public DbSet<GeneralSettings> GeneralSettings { get; set; }
        public DbSet<PosTerminal> PosTerminals { get; set; }
        public DbSet<UpiAccount> UpiAccounts { get; set; }
        public DbSet<HeldCart> HeldCarts { get; set; }
        public DbSet<HeldCartItem> HeldCartItems { get; set; }
        public DbSet<ItemVariant> ItemVariants { get; set; }
        public DbSet<StockAdjustment> StockAdjustments { get; set; }
        public DbSet<StockTransfer> StockTransfers { get; set; }
        public DbSet<StockTransferItem> StockTransferItems { get; set; }
        public DbSet<DealerUserAssignment> DealerUserAssignments { get; set; }
        public DbSet<Executive> Executives { get; set; }
        public DbSet<DayEndClosing> DayEndClosings { get; set; }
        public DbSet<Plan> Plans { get; set; }
        public DbSet<Subscription> Subscriptions { get; set; }
        public DbSet<KeyTransaction> KeyTransactions { get; set; }
        public DbSet<KeyUsage> KeyUsages { get; set; }
        public DbSet<DealerKeyBalance> DealerKeyBalances { get; set; }
        public DbSet<DealerKey> DealerKeys { get; set; }
        public DbSet<EmailOtp> EmailOtps { get; set; }
        public DbSet<ImportHistory> ImportHistories { get; set; }
        public DbSet<Module> Modules { get; set; }
        public DbSet<UserModule> UserModules { get; set; }
        public DbSet<OrderType> OrderTypes { get; set; }
        public DbSet<AppVersion> AppVersions { get; set; }
        public DbSet<KotHeader> KotHeaders { get; set; }
        public DbSet<KotItem> KotItems { get; set; }
        public DbSet<Printer> Printers { get; set; }
        public DbSet<PrinterCategory> PrinterCategories { get; set; }
        public DbSet<UserActivityLog> UserActivityLogs { get; set; }
        public DbSet<CakeOrder> CakeOrders { get; set; }
        public DbSet<CakeOrderItem> CakeOrderItems { get; set; }
        public DbSet<BranchTable> BranchTables { get; set; }
        public DbSet<ItemOrderTypePrice> ItemOrderTypePrices { get; set; }
        public DbSet<OnlineStoreSettings> OnlineStoreSettings { get; set; }
        public DbSet<DeliveryArea> DeliveryAreas { get; set; }
        public DbSet<StorefrontDomain> StorefrontDomains { get; set; }
        public DbSet<PaymentGatewayAccount> PaymentGatewayAccounts { get; set; }
        public DbSet<StorefrontPayment> StorefrontPayments { get; set; }
        public DbSet<OnlineCatalogItem> OnlineCatalogItems { get; set; }
        public DbSet<OnlineCatalogItemImage> OnlineCatalogItemImages { get; set; }
        public DbSet<OnlineCatalogItemHighlight> OnlineCatalogItemHighlights { get; set; }
        public DbSet<OnlineCatalogItemVariant> OnlineCatalogItemVariants { get; set; }
        public DbSet<OnlineCart> OnlineCarts { get; set; }
        public DbSet<OnlineCartItem> OnlineCartItems { get; set; }
        public DbSet<BuyerDeliveryAddress> BuyerDeliveryAddresses { get; set; }
        public DbSet<BuyerOrder> BuyerOrders { get; set; }
        public DbSet<BuyerOrderItem> BuyerOrderItems { get; set; }
        public DbSet<RentalSaleHeader> RentalSaleHeaders { get; set; }
        public DbSet<RentalSaleItem> RentalSaleItems { get; set; }
        public DbSet<RentalSalePaymentDetail> RentalSalePaymentDetails { get; set; }
        public DbSet<SaloonAppointmentHeader> SaloonAppointmentHeaders { get; set; }
        public DbSet<SaloonAppointmentItem> SaloonAppointmentItems { get; set; }
        public DbSet<LaundryOrderHeader> LaundryOrderHeaders { get; set; }
        public DbSet<LaundryOrderItem> LaundryOrderItems { get; set; }
        public DbSet<LaundryOrderPaymentDetail> LaundryOrderPaymentDetails { get; set; }
        public DbSet<BranchBarcodeSetting> BranchBarcodeSettings { get; set; }
        public DbSet<PriceList> PriceLists { get; set; }
        public DbSet<PriceListItem> PriceListItems { get; set; }
        public DbSet<LaundryPriceList> LaundryPriceLists { get; set; }
        public DbSet<LaundryPriceListItem> LaundryPriceListItems { get; set; }
        public DbSet<A4Template> A4Templates { get; set; }
        public DbSet<ServiceRegisterTemplate> ServiceRegisterTemplates { get; set; }
        public DbSet<ServiceRegisterHeader> ServiceRegisterHeaders { get; set; }
        public DbSet<ServiceRegisterField> ServiceRegisterFields { get; set; }
        public DbSet<ServiceRegisterFieldOption> ServiceRegisterFieldOptions { get; set; }
        public DbSet<ServiceRegisterTemplateTerm> ServiceRegisterTemplateTerms { get; set; }
        public DbSet<ServiceRegisterTemplateAcknowledgementSection> ServiceRegisterTemplateAcknowledgementSections { get; set; }
        public DbSet<ServiceRegisterEntry> ServiceRegisterEntries { get; set; }
        public DbSet<ServiceRegisterEntryField> ServiceRegisterEntryFields { get; set; }
        public DbSet<Recipe> Recipes { get; set; }
        public DbSet<RecipeItem> RecipeItems { get; set; }
        public DbSet<RecipeAdditionalCharge> RecipeAdditionalCharges { get; set; }
        public DbSet<RecipeConsumptionLog> RecipeConsumptionLogs { get; set; }
        public DbSet<ServiceRegisterEntryItem> ServiceRegisterEntryItems { get; set; }
        public DbSet<AppModuleSetting> AppModuleSettings { get; set; }
        public DbSet<IceRack> IceRacks { get; set; }
        public DbSet<SubRack> SubRacks { get; set; }
        public DbSet<IceProductionTiming> IceProductionTimings { get; set; }
        public DbSet<QuickActionSetting> QuickActionSettings { get; set; }
        public DbSet<HomeModuleSetting> HomeModuleSettings { get; set; }
        public DbSet<RoomType> RoomTypes { get; set; }
        public DbSet<Room> Rooms { get; set; }
        public DbSet<GuestCheckIn> GuestCheckIns { get; set; }
        public DbSet<GuestCheckInPayment> GuestCheckInPayments { get; set; }
        public DbSet<GuestCheckInGuest> GuestCheckInGuests { get; set; }
        public DbSet<CrmLead> CrmLeads { get; set; }
        public DbSet<CrmLeadStage> CrmLeadStages { get; set; }
        public DbSet<CrmLeadPriority> CrmLeadPriorities { get; set; }
        public DbSet<CrmLeadStatus> CrmLeadStatuses { get; set; }
        public DbSet<CrmLeadInteraction> CrmLeadInteractions { get; set; }
        public DbSet<CrmTask> CrmTasks { get; set; }
        public DbSet<CrmProposal> CrmProposals { get; set; }
        public DbSet<CrmProposalItem> CrmProposalItems { get; set; }
        public DbSet<CrmProposalStage> CrmProposalStages { get; set; }
        public DbSet<CrmLeadAssignment> CrmLeadAssignments { get; set; }
        public DbSet<CrmProduct> CrmProducts { get; set; }
        public DbSet<CrmProductCategory> CrmProductCategories { get; set; }
        public DbSet<CrmProposalSetting> CrmProposalSettings { get; set; }
        public DbSet<CountryTaxSetting> CountryTaxSettings { get; set; }
        public DbSet<CountryTaxRate> CountryTaxRates { get; set; }
        public DbSet<AdditionalBarcode> AdditionalBarcodes { get; set; }
        public DbSet<CancellationLog> CancellationLogs { get; set; }
        public DbSet<CustomerAsset> CustomerAssets { get; set; }
        public DbSet<CustomerSupport> CustomerSupports { get; set; }
        public DbSet<CustomerSupportAsset> CustomerSupportAssets { get; set; }
        public DbSet<UserSalaryInfo> UserSalaryInfos { get; set; }
        public DbSet<UserAttendance> UserAttendances { get; set; }
        public DbSet<ExpenseTrackerEntry> ExpenseTrackerEntries { get; set; }
        protected override void OnModelCreating(ModelBuilder modelBuilder)
        {
            modelBuilder.Entity<CrmProposal>()
                .Property(p => p.SubTotal)
                .HasPrecision(18, 2);
            modelBuilder.Entity<CrmProposal>()
                .Property(p => p.TaxAmount)
                .HasPrecision(18, 2);
            modelBuilder.Entity<CrmProposal>()
                .Property(p => p.GrandTotal)
                .HasPrecision(18, 2);

            // ============================================
            // BranchBarcodeSetting - One per branch per store
            // ============================================
            // ============================================
            // ServiceRegisterTemplate Configuration
            // ============================================
            modelBuilder.Entity<ServiceRegisterTemplate>()
                .HasMany(t => t.Headers)
                .WithOne(h => h.Template)
                .HasForeignKey(h => h.TemplateId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ServiceRegisterHeader>()
                .HasMany(h => h.Fields)
                .WithOne(f => f.Header)
                .HasForeignKey(f => f.HeaderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ServiceRegisterField>()
                .HasMany(f => f.Options)
                .WithOne(o => o.Field)
                .HasForeignKey(o => o.FieldId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ServiceRegisterTemplate>()
                .HasIndex(t => new { t.StoreId, t.TemplateName });

            modelBuilder.Entity<ServiceRegisterTemplate>()
                .HasMany(t => t.Terms)
                .WithOne(x => x.Template)
                .HasForeignKey(x => x.TemplateId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ServiceRegisterTemplate>()
                .HasMany(t => t.AcknowledgementSections)
                .WithOne(x => x.Template)
                .HasForeignKey(x => x.TemplateId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // ServiceRegisterEntry Configuration
            // ============================================
            modelBuilder.Entity<ServiceRegisterEntry>()
                .HasMany(e => e.Entries)
                .WithOne(f => f.Entry)
                .HasForeignKey(f => f.EntryId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ServiceRegisterEntry>()
                .HasMany(e => e.Items)
                .WithOne(i => i.Entry)
                .HasForeignKey(i => i.EntryId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ServiceRegisterEntry>()
                .Property(e => e.ItemsTotalAmount).HasPrecision(18, 2);
            modelBuilder.Entity<ServiceRegisterEntry>()
                .Property(e => e.TotalAmount).HasPrecision(18, 2);
            modelBuilder.Entity<ServiceRegisterEntryItem>()
                .Property(i => i.Quantity).HasPrecision(18, 2);
            modelBuilder.Entity<ServiceRegisterEntryItem>()
                .Property(i => i.Rate).HasPrecision(18, 2);
            modelBuilder.Entity<ServiceRegisterEntryItem>()
                .Property(i => i.Amount).HasPrecision(18, 2);

            // ============================================
            // CRM entities: avoid cascade cycles with Store
            // ============================================
            modelBuilder.Entity<CrmLead>()
                .HasOne(l => l.Store)
                .WithMany()
                .HasForeignKey(l => l.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CrmLeadStage>()
                .HasOne(s => s.Store)
                .WithMany()
                .HasForeignKey(s => s.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CrmLeadStage>()
                .HasIndex(s => new { s.StoreId, s.StageName });

            modelBuilder.Entity<CrmLeadPriority>()
                .HasOne(p => p.Store)
                .WithMany()
                .HasForeignKey(p => p.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CrmLeadPriority>()
                .HasIndex(p => new { p.StoreId, p.PriorityName });

            modelBuilder.Entity<CrmLeadInteraction>()
                .HasOne(i => i.Store)
                .WithMany()
                .HasForeignKey(i => i.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CrmTask>()
                .HasOne(t => t.Store)
                .WithMany()
                .HasForeignKey(t => t.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CrmProposal>()
                .HasOne(p => p.Store)
                .WithMany()
                .HasForeignKey(p => p.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CrmProposalItem>()
                .HasOne(i => i.Proposal)
                .WithMany(p => p.Items)
                .HasForeignKey(i => i.ProposalId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CrmProposalItem>()
                .HasOne(i => i.Item)
                .WithMany()
                .HasForeignKey(i => i.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CrmProposalStage>()
                .HasOne(s => s.Store)
                .WithMany()
                .HasForeignKey(s => s.StoreId)
                .OnDelete(DeleteBehavior.Restrict);
            modelBuilder.Entity<CrmProposalStage>()
                .HasIndex(s => new { s.StoreId, s.StageName });

            modelBuilder.Entity<CrmLeadAssignment>()
                .HasOne(a => a.Store)
                .WithMany()
                .HasForeignKey(a => a.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CrmProduct>()
                .HasOne(p => p.Store)
                .WithMany()
                .HasForeignKey(p => p.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CrmLead>()
                .HasOne(l => l.LinkedItem)
                .WithMany()
                .HasForeignKey(l => l.LinkedItemId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<CrmLead>()
                .HasOne(l => l.CrmProduct)
                .WithMany()
                .HasForeignKey(l => l.CrmProductId)
                .OnDelete(DeleteBehavior.SetNull);

            // ============================================
            // BranchBarcodeSetting - One per branch per store
            // ============================================
            modelBuilder.Entity<BranchBarcodeSetting>()
                .HasIndex(b => new { b.BranchId, b.StoreId })
                .IsUnique();

            // ============================================
            // PriceList - Decimal precision
            // ============================================
            modelBuilder.Entity<PriceList>()
                .Property(p => p.AdjustmentValue)
                .HasPrecision(18, 2);

            modelBuilder.Entity<PriceListItem>()
                .Property(p => p.SaleRate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<PriceListItem>()
                .HasIndex(p => new { p.PriceListId, p.ItemId, p.VariantId })
                .IsUnique();

            modelBuilder.Entity<LaundryPriceList>()
                .Property(p => p.AdjustmentValue)
                .HasPrecision(18, 2);

            modelBuilder.Entity<LaundryPriceListItem>()
                .Property(p => p.LaundryRate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<LaundryPriceListItem>()
                .HasIndex(p => new { p.LaundryPriceListId, p.ItemId, p.VariantId })
                .IsUnique();

            // ============================================
            // Laundry - decimal precision
            // ============================================
            modelBuilder.Entity<LaundryOrderItem>()
                .Property(p => p.Quantity)
                .HasPrecision(18, 3);

            modelBuilder.Entity<LaundryOrderItem>()
                .Property(p => p.Rate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<LaundryOrderItem>()
                .Property(p => p.Amount)
                .HasPrecision(18, 2);

            // ============================================
            // OnlineCatalog - Disable cascade to avoid cycles
            // ============================================
            modelBuilder.Entity<OnlineCatalogItem>()
                .HasOne(c => c.Store)
                .WithMany()
                .HasForeignKey(c => c.StoreId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<OnlineCatalogItem>()
                .HasOne(c => c.Branch)
                .WithMany()
                .HasForeignKey(c => c.BranchId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<OnlineCatalogItem>()
                .HasOne(c => c.Item)
                .WithMany()
                .HasForeignKey(c => c.ItemId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<OnlineCatalogItem>()
                .HasOne(c => c.Category)
                .WithMany()
                .HasForeignKey(c => c.CategoryId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<OnlineCatalogItemVariant>()
                .HasOne(v => v.ItemVariant)
                .WithMany()
                .HasForeignKey(v => v.ItemVariantId)
                .OnDelete(DeleteBehavior.NoAction);

            // ============================================
            // OnlineCart -> OnlineCartItems
            // ============================================
            modelBuilder.Entity<OnlineCart>()
                .HasMany(c => c.Items)
                .WithOne(i => i.OnlineCart)
                .HasForeignKey(i => i.OnlineCartId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<OnlineCartItem>()
                .HasOne(i => i.OnlineCatalogItem)
                .WithMany()
                .HasForeignKey(i => i.OnlineCatalogItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<OnlineCartItem>()
                .HasOne(i => i.OnlineCatalogItemVariant)
                .WithMany()
                .HasForeignKey(i => i.OnlineCatalogItemVariantId)
                .OnDelete(DeleteBehavior.SetNull);

            modelBuilder.Entity<OnlineCart>()
                .HasIndex(c => new { c.BuyerUserId, c.BranchId })
                .IsUnique();

            // ============================================
            // DealerKey - Unique KeyCode index
            // ============================================
            modelBuilder.Entity<DealerKey>()
                .HasIndex(k => k.KeyCode)
                .IsUnique();

            modelBuilder.Entity<DealerKey>()
                .HasOne(k => k.Dealer)
                .WithMany()
                .HasForeignKey(k => k.DealerId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<DealerKey>()
                .HasOne(k => k.KeyTransaction)
                .WithMany(t => t.DealerKeys)
                .HasForeignKey(k => k.KeyTransactionId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<DealerKey>()
                .HasOne(k => k.KeyUsage)
                .WithMany()
                .HasForeignKey(k => k.KeyUsageId)
                .OnDelete(DeleteBehavior.NoAction);

            // ============================================
            // ItemVariant -> Item (Cascade delete)
            // ============================================
            modelBuilder.Entity<ItemVariant>()
                .HasOne(v => v.Item)
                .WithMany(i => i.Variants)
                .HasForeignKey(v => v.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // AdditionalBarcode -> Item (Cascade delete)
            // ============================================
            modelBuilder.Entity<AdditionalBarcode>()
                .HasOne(ab => ab.Item)
                .WithMany(i => i.AdditionalBarcodes)
                .HasForeignKey(ab => ab.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<AdditionalBarcode>()
                .HasIndex(ab => new { ab.Barcode, ab.StoreId })
                .IsUnique();

            // ============================================
            // ReceiptNote -> Ledger (Restrict)
            // ============================================
            modelBuilder.Entity<ReceiptNote>()
                .HasOne(rn => rn.Ledger)
                .WithMany()
                .HasForeignKey(rn => rn.LedgerId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // ReceiptNote -> Branch (Restrict)
            // ============================================
            modelBuilder.Entity<ReceiptNote>()
                .HasOne(rn => rn.Branch)
                .WithMany()
                .HasForeignKey(rn => rn.BranchId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // ReceiptNote -> ReceiptNoteItems (Cascade)
            // ============================================
            modelBuilder.Entity<ReceiptNoteItem>()
                .HasOne(rni => rni.ReceiptNote)
                .WithMany(rn => rn.Items)
                .HasForeignKey(rni => rni.ReceiptNoteId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // ReceiptNoteItem -> Item (Restrict)
            // ============================================
            modelBuilder.Entity<ReceiptNoteItem>()
                .HasOne(rni => rni.Item)
                .WithMany()
                .HasForeignKey(rni => rni.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // BOM -> BOMFinalProducts (Cascade)
            // ============================================
            modelBuilder.Entity<BOMFinalProduct>()
                .HasOne(fp => fp.BOM)
                .WithMany(b => b.FinalProducts)
                .HasForeignKey(fp => fp.BOMId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<BOMFinalProduct>()
                .HasOne(fp => fp.Item)
                .WithMany()
                .HasForeignKey(fp => fp.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // BOM -> BOMRawMaterials (Cascade)
            // ============================================
            modelBuilder.Entity<BOMRawMaterial>()
                .HasOne(rm => rm.BOM)
                .WithMany(b => b.RawMaterials)
                .HasForeignKey(rm => rm.BOMId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<BOMRawMaterial>()
                .HasOne(rm => rm.Item)
                .WithMany()
                .HasForeignKey(rm => rm.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // BOM -> Branch (Restrict)
            // ============================================
            modelBuilder.Entity<BOM>()
                .HasOne(b => b.Branch)
                .WithMany()
                .HasForeignKey(b => b.BranchId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // ProductionEntry -> Branch (Restrict)
            // ============================================
            modelBuilder.Entity<ProductionEntry>()
                .HasOne(pe => pe.Branch)
                .WithMany()
                .HasForeignKey(pe => pe.BranchId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // ProductionEntry -> BOM (Restrict)
            // ============================================
            modelBuilder.Entity<ProductionEntry>()
                .HasOne(pe => pe.BOM)
                .WithMany()
                .HasForeignKey(pe => pe.BOMId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // ProductionEntry -> FinalProductItems (Cascade)
            // ============================================
            modelBuilder.Entity<ProductionFinalProductItem>()
                .HasOne(fp => fp.ProductionEntry)
                .WithMany(pe => pe.FinalProductItems)
                .HasForeignKey(fp => fp.ProductionEntryId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProductionFinalProductItem>()
                .HasOne(fp => fp.Item)
                .WithMany()
                .HasForeignKey(fp => fp.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // ProductionEntry -> RawMaterialItems (Cascade)
            // ============================================
            modelBuilder.Entity<ProductionRawMaterialItem>()
                .HasOne(rm => rm.ProductionEntry)
                .WithMany(pe => pe.RawMaterialItems)
                .HasForeignKey(rm => rm.ProductionEntryId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ProductionRawMaterialItem>()
                .HasOne(rm => rm.Item)
                .WithMany()
                .HasForeignKey(rm => rm.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // Executive -> Dealer (Restrict)
            // ============================================
            modelBuilder.Entity<Executive>()
                .HasOne(e => e.Dealer)
                .WithMany(d => d.Executives)
                .HasForeignKey(e => e.DealerId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // DealerUserAssignment -> Dealer (Restrict)
            // ============================================
            modelBuilder.Entity<DealerUserAssignment>()
                .HasOne(dua => dua.Dealer)
                .WithMany()
                .HasForeignKey(dua => dua.DealerId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // DeliveryArea rule fields - database defaults so existing rows become
            // radius / local delivery / minutes rules when the columns are added
            // ============================================
            modelBuilder.Entity<DeliveryArea>(e =>
            {
                e.Property(a => a.CoverageType).HasDefaultValue(DeliveryCoverageTypes.Radius);
                e.Property(a => a.DeliveryMethod).HasDefaultValue(DeliveryMethods.LocalDelivery);
                e.Property(a => a.DeliveryTimeUnit).HasDefaultValue(DeliveryTimeUnits.Minutes);
            });

            // ============================================
            // StorefrontDomain - one row per storefront host, matched exactly
            // ============================================
            modelBuilder.Entity<StorefrontDomain>(e =>
            {
                e.HasIndex(d => d.Host).IsUnique();
                // At most one platform subdomain per store (BranchId null) and per branch.
                e.HasIndex(d => new { d.StoreId, d.BranchId, d.DomainType })
                    .IsUnique()
                    .HasFilter("[DomainType] = 'Subdomain'");
                e.HasOne(d => d.Store).WithMany().HasForeignKey(d => d.StoreId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(d => d.Branch).WithMany().HasForeignKey(d => d.BranchId).OnDelete(DeleteBehavior.Cascade);
            });

            // ============================================
            // PaymentGatewayAccount - a store's default (BranchId null) or a branch's own Razorpay account
            // ============================================
            modelBuilder.Entity<PaymentGatewayAccount>(e =>
            {
                // One current account per store default and per branch (SQL Server treats NULLs as
                // equal here, so one default per store); replaced ones stay for old payments.
                e.HasIndex(a => new { a.StoreId, a.BranchId }).IsUnique().HasFilter("[IsActive] = 1");
                e.HasIndex(a => a.WebhookToken);
                e.HasOne(a => a.Store).WithMany().HasForeignKey(a => a.StoreId).OnDelete(DeleteBehavior.Cascade);
                e.HasOne(a => a.Branch).WithMany().HasForeignKey(a => a.BranchId).OnDelete(DeleteBehavior.Cascade);
            });

            // StorefrontPayment - a website order waiting for, or paid by, online payment
            modelBuilder.Entity<StorefrontPayment>(e =>
            {
                e.HasIndex(p => p.Reference).IsUnique();
                e.HasIndex(p => p.RazorpayOrderId).IsUnique();
                e.HasIndex(p => new { p.Status, p.NextCheckAt });
                e.HasIndex(p => p.BuyerUserId);
            });

            base.OnModelCreating(modelBuilder);

            // ============================================
            // ItemOrderTypePrice - Unique index on ItemId + VariantId + OrderTypeId + BranchId
            // Ensures one price per item/variant per order type per branch
            // ============================================
            modelBuilder.Entity<ItemOrderTypePrice>()
                .HasIndex(p => new { p.ItemId, p.VariantId, p.OrderTypeId, p.BranchId })
                .IsUnique()
                .HasFilter(null);

            modelBuilder.Entity<ItemOrderTypePrice>()
                .HasOne(p => p.Item)
                .WithMany()
                .HasForeignKey(p => p.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<ItemOrderTypePrice>()
                .HasOne(p => p.Variant)
                .WithMany()
                .HasForeignKey(p => p.VariantId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<ItemOrderTypePrice>()
                .HasOne(p => p.OrderType)
                .WithMany()
                .HasForeignKey(p => p.OrderTypeId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // QuotationHeader - Unique filtered index on ConvertedSaleId
            // Prevents race condition: two sales cannot convert the same quotation
            // ============================================
            modelBuilder.Entity<QuotationHeader>()
                .HasIndex(q => q.ConvertedSaleId)
                .IsUnique()
                .HasFilter("[ConvertedSaleId] IS NOT NULL");

            // ============================================
            // ApplicationUser - Unique Index on InviteCode
            // ============================================
            modelBuilder.Entity<ApplicationUser>()
                .HasIndex(u => u.InviteCode)
                .IsUnique()
                .HasFilter("[InviteCode] IS NOT NULL");

            // ApplicationUser - Self-referencing FK for referrals
            modelBuilder.Entity<ApplicationUser>()
                .HasOne(u => u.ReferredByUser)
                .WithMany()
                .HasForeignKey(u => u.ReferredByUserId)
                .OnDelete(DeleteBehavior.NoAction);

            // ============================================
            // AccountGroup - Unique Index on GroupCode + StoreId
            // ============================================
            modelBuilder.Entity<AccountGroup>()
                .HasIndex(a => new { a.GroupCode, a.StoreId })
                .IsUnique();

            // ============================================
            // InvoiceSettings - Unique Index on StoreId + BranchId
            // ============================================
            modelBuilder.Entity<InvoiceSettings>()
                .HasIndex(i => new { i.StoreId, i.BranchId })
                .IsUnique();

            // ============================================
            // GeneralSettings - Unique Index on StoreId + BranchId
            // ============================================
            modelBuilder.Entity<GeneralSettings>()
                .HasIndex(gs => new { gs.StoreId, gs.BranchId })
                .IsUnique();

            // ============================================
            // CustomerAsset - Unique Index on StoreId + UniqueKey (reject duplicate keys per store)
            // ============================================
            modelBuilder.Entity<CustomerAsset>()
                .HasIndex(ca => new { ca.StoreId, ca.UniqueKey })
                .IsUnique()
                .HasFilter("[UniqueKey] IS NOT NULL");

            modelBuilder.Entity<CustomerAsset>()
                .HasOne(ca => ca.Customer)
                .WithMany()
                .HasForeignKey(ca => ca.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // CustomerSupport - ticket per customer with linked assets
            // ============================================
            modelBuilder.Entity<CustomerSupport>()
                .HasIndex(cs => new { cs.StoreId, cs.CustomerId });

            modelBuilder.Entity<CustomerSupport>()
                .HasIndex(cs => new { cs.StoreId, cs.ComplaintCode })
                .IsUnique();

            modelBuilder.Entity<CustomerSupport>()
                .HasOne(cs => cs.Customer)
                .WithMany()
                .HasForeignKey(cs => cs.CustomerId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CustomerSupportAsset>()
                .HasIndex(csa => new { csa.CustomerSupportId, csa.CustomerAssetId })
                .IsUnique();

            modelBuilder.Entity<CustomerSupportAsset>()
                .HasOne(csa => csa.CustomerSupport)
                .WithMany(cs => cs.Assets)
                .HasForeignKey(csa => csa.CustomerSupportId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<CustomerSupportAsset>()
                .HasOne(csa => csa.CustomerAsset)
                .WithMany()
                .HasForeignKey(csa => csa.CustomerAssetId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // UserSalaryInfo - one salary record per user per store
            // ============================================
            modelBuilder.Entity<UserSalaryInfo>()
                .HasIndex(u => new { u.StoreId, u.UserId })
                .IsUnique();

            modelBuilder.Entity<UserSalaryInfo>()
                .HasOne(u => u.User)
                .WithMany()
                .HasForeignKey(u => u.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // UserAttendance - one record per user per store per day
            // ============================================
            modelBuilder.Entity<UserAttendance>()
                .HasIndex(a => new { a.StoreId, a.UserId, a.Date })
                .IsUnique();

            modelBuilder.Entity<UserAttendance>()
                .HasOne(a => a.User)
                .WithMany()
                .HasForeignKey(a => a.UserId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // AppModuleSetting - One per store
            // ============================================
            modelBuilder.Entity<AppModuleSetting>()
                .HasIndex(a => a.StoreId)
                .IsUnique();

            // ============================================
            // QuickActionSetting - One per user (per store)
            // ============================================
            modelBuilder.Entity<QuickActionSetting>()
                .HasIndex(a => new { a.StoreId, a.UserId })
                .IsUnique();

            // ============================================
            // HomeModuleSetting - One per store
            // ============================================
            modelBuilder.Entity<HomeModuleSetting>()
                .HasIndex(h => h.StoreId)
                .IsUnique();

            // ============================================
            // A4Template - Index on StoreId + BranchId (non-unique, multiple templates per branch)
            // ============================================
            modelBuilder.Entity<A4Template>()
                .HasIndex(a => new { a.StoreId, a.BranchId });

            // ============================================
            // Purchase Order Header -> Purchase Order Items (Cascade)
            // ============================================
            modelBuilder.Entity<PurchaseOrderItem>()
                .HasOne(poi => poi.PurchaseOrderHeader)
                .WithMany(poh => poh.PurchaseOrderItems)
                .HasForeignKey(poi => poi.PurchaseOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // Purchase Order Item -> Item (Restrict)
            // ============================================
            modelBuilder.Entity<PurchaseOrderItem>()
                .HasOne(poi => poi.Item)
                .WithMany()
                .HasForeignKey(poi => poi.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // Purchase Header -> Purchase Items (Cascade)
            // ============================================
            modelBuilder.Entity<PurchaseItem>()
                .HasOne(pi => pi.PurchaseHeader)
                .WithMany(ph => ph.PurchaseItems)
                .HasForeignKey(pi => pi.PurchaseId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // Purchase Item -> Item (Restrict)
            // ============================================
            modelBuilder.Entity<PurchaseItem>()
                .HasOne(pi => pi.Item)
                .WithMany()
                .HasForeignKey(pi => pi.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // Purchase Return -> Purchase Header (Restrict)
            // ============================================
            modelBuilder.Entity<PurchaseReturn>()
                .HasOne(pr => pr.PurchaseHeader)
                .WithMany()
                .HasForeignKey(pr => pr.PurchaseId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // Purchase Return -> Vendor (Restrict)
            // ============================================
            modelBuilder.Entity<PurchaseReturn>()
                .HasOne(pr => pr.Vendor)
                .WithMany()
                .HasForeignKey(pr => pr.VendorId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // Purchase Return -> Purchase Return Items (Cascade)
            // ============================================
            modelBuilder.Entity<PurchaseReturnItem>()
                .HasOne(pri => pri.PurchaseReturn)
                .WithMany(pr => pr.PurchaseReturnItems)
                .HasForeignKey(pri => pri.PurchaseReturnId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // Purchase Return Item -> Purchase Item (NO ACTION)
            // This prevents the cascade cycle
            // ============================================
            modelBuilder.Entity<PurchaseReturnItem>()
                .HasOne(pri => pri.PurchaseItem)
                .WithMany()
                .HasForeignKey(pri => pri.PurchaseItemId)
                .OnDelete(DeleteBehavior.NoAction);

            // ============================================
            // Purchase Return Item -> Item (NO ACTION)
            // This prevents the cascade cycle
            // ============================================
            modelBuilder.Entity<PurchaseReturnItem>()
                .HasOne(pri => pri.Item)
                .WithMany()
                .HasForeignKey(pri => pri.ItemId)
                .OnDelete(DeleteBehavior.NoAction);

            // ============================================
            // Sales Return -> Customer (Restrict)
            // ============================================
            modelBuilder.Entity<SalesReturn>()
                .HasOne(sr => sr.Customer)
                .WithMany()
                .HasForeignKey(sr => sr.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // Sales Return -> Item (Restrict)
            // ============================================
            modelBuilder.Entity<SalesReturn>()
                .HasOne(sr => sr.Item)
                .WithMany()
                .HasForeignKey(sr => sr.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // SalesReturnItem: Decimal Precision Configuration
            // ============================================
            modelBuilder.Entity<SalesReturnItem>()
                .Property(sri => sri.Rate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnItem>()
                .Property(sri => sri.Tax)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnItem>()
                .Property(sri => sri.Quantity)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnItem>()
                .Property(sri => sri.Amount)
                .HasPrecision(18, 2);

            // ============================================
            // SalesHeader -> SalesItems (Cascade)
            // ============================================
           modelBuilder.Entity<SalesItem>()
    .HasOne(si => si.SalesHeader)
    .WithMany(sh => sh.SalesItems)
    .HasForeignKey(si => si.SalesHeaderId)
    .OnDelete(DeleteBehavior.Cascade);

modelBuilder.Entity<SalesItem>()
    .HasOne(si => si.Item)
    .WithMany()
    .HasForeignKey(si => si.ItemId)
    .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // HeldCart -> HeldCartItems (Cascade)
            // ============================================
            modelBuilder.Entity<HeldCartItem>()
                .HasOne(hci => hci.HeldCart)
                .WithMany(hc => hc.Items)
                .HasForeignKey(hci => hci.HeldCartId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<HeldCartItem>()
                .HasOne(hci => hci.Item)
                .WithMany()
                .HasForeignKey(hci => hci.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HeldCartItem>()
                .HasOne(hci => hci.Variant)
                .WithMany()
                .HasForeignKey(hci => hci.VariantId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<HeldCart>()
                .HasOne(hc => hc.Customer)
                .WithMany()
                .HasForeignKey(hc => hc.CustomerId)
                .OnDelete(DeleteBehavior.SetNull);

            // ============================================
            // DeliveryNote -> Customer (Restrict)
            // ============================================
            modelBuilder.Entity<DeliveryNote>()
                .HasOne(dn => dn.Customer)
                .WithMany()
                .HasForeignKey(dn => dn.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // DeliveryNote -> DeliveryNoteItems (Cascade)
            // ============================================
            modelBuilder.Entity<DeliveryNoteItem>()
                .HasOne(dni => dni.DeliveryNote)
                .WithMany(dn => dn.Items)
                .HasForeignKey(dni => dni.DeliveryNoteId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // DeliveryNoteItem -> Item (Restrict)
            // ============================================
            modelBuilder.Entity<DeliveryNoteItem>()
                .HasOne(dni => dni.Item)
                .WithMany()
                .HasForeignKey(dni => dni.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // Permission Configuration
            // ============================================
            modelBuilder.Entity<Permission>()
                .HasIndex(p => p.PermissionCode)
                .IsUnique();

            // ============================================
            // UserPermission Configuration
            // ============================================
            modelBuilder.Entity<UserPermission>()
                .HasOne(up => up.Permission)
                .WithMany(p => p.UserPermissions)
                .HasForeignKey(up => up.PermissionId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<UserPermission>()
                .HasOne(up => up.Store)
                .WithMany()
                .HasForeignKey(up => up.StoreId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserPermission>()
                .HasOne(up => up.Branch)
                .WithMany()
                .HasForeignKey(up => up.BranchId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<UserPermission>()
                .HasIndex(up => new { up.UserId, up.PermissionId, up.StoreId, up.BranchId })
                .IsUnique();

            // ============================================
            // Audit Trail: SalesHeader -> ApplicationUser (Restrict)
            // ============================================
            modelBuilder.Entity<SalesHeader>()
                .HasOne(sh => sh.CreatedByUser)
                .WithMany()
                .HasForeignKey(sh => sh.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SalesHeader>()
                .HasOne(sh => sh.UpdatedByUser)
                .WithMany()
                .HasForeignKey(sh => sh.UpdatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SalesHeader>()
                .HasIndex(sh => sh.CreatedByUserId);

            modelBuilder.Entity<SalesHeader>()
                .HasIndex(sh => sh.UpdatedByUserId);

            // ============================================
            // SalesHeader: Composite unique index on (StoreId, BillNo)
            // ============================================
            modelBuilder.Entity<SalesHeader>()
                .HasIndex(sh => new { sh.StoreId, sh.BillNo })
                .IsUnique();

            // ============================================
            // Audit Trail: PurchaseHeader -> ApplicationUser (Restrict)
            // ============================================
            modelBuilder.Entity<PurchaseHeader>()
                .HasOne(ph => ph.CreatedByUser)
                .WithMany()
                .HasForeignKey(ph => ph.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PurchaseHeader>()
                .HasOne(ph => ph.UpdatedByUser)
                .WithMany()
                .HasForeignKey(ph => ph.UpdatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PurchaseHeader>()
                .HasIndex(ph => ph.CreatedByUserId);

            modelBuilder.Entity<PurchaseHeader>()
                .HasIndex(ph => ph.UpdatedByUserId);

            // ============================================
            // Audit Trail: SalesReturnHeader -> ApplicationUser (Restrict)
            // ============================================
            modelBuilder.Entity<SalesReturnHeader>()
                .HasOne(srh => srh.CreatedByUser)
                .WithMany()
                .HasForeignKey(srh => srh.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SalesReturnHeader>()
                .HasOne(srh => srh.UpdatedByUser)
                .WithMany()
                .HasForeignKey(srh => srh.UpdatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SalesReturnHeader>()
                .HasIndex(srh => srh.CreatedByUserId);

            modelBuilder.Entity<SalesReturnHeader>()
                .HasIndex(srh => srh.UpdatedByUserId);

            // Seed default permissions
            modelBuilder.Entity<Permission>().HasData(
                new Permission { Id = 1, PermissionCode = "UPDATE_PRICE_IN_BILL", PermissionName = "Update Price in Bill", Description = "Allow user to modify item prices during billing", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 2, PermissionCode = "MANAGE_DISCOUNT", PermissionName = "Item Discount", Description = "Allow user to apply discount on individual items", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 3, PermissionCode = "MANAGE_INVENTORY", PermissionName = "Manage Inventory", Description = "Allow user to manage inventory and stock", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 4, PermissionCode = "MANAGE_CUSTOMER", PermissionName = "Manage Customer", Description = "Allow user to manage customer details and profiles", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 5, PermissionCode = "INVOICE_DISCOUNT", PermissionName = "Invoice Discount", Description = "Allow user to apply discount on invoice total amount", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 6, PermissionCode = "UPDATE_INVOICE", PermissionName = "Update Invoice", Description = "Allow user to update/edit existing invoices", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 7, PermissionCode = "DELETE_INVOICE", PermissionName = "Delete Invoice", Description = "Allow user to delete existing invoices", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 8, PermissionCode = "CLOSE_DAY_END", PermissionName = "Close Day End", Description = "Allow user to close the day end and transfer cash", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 9, PermissionCode = "ADD_VENDOR", PermissionName = "Add Vendor", Description = "Allow user to add new vendors", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 10, PermissionCode = "DELETE_VENDOR", PermissionName = "Delete Vendor", Description = "Allow user to delete existing vendors", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 11, PermissionCode = "EDIT_VENDOR", PermissionName = "Edit Vendor", Description = "Allow user to edit existing vendor details", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 12, PermissionCode = "ADD_CATEGORY", PermissionName = "Add Category", Description = "Allow user to add new categories", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 13, PermissionCode = "EDIT_CATEGORY", PermissionName = "Edit Category", Description = "Allow user to edit existing category details", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 14, PermissionCode = "DELETE_CATEGORY", PermissionName = "Delete Category", Description = "Allow user to delete existing categories", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 15, PermissionCode = "ADD_LEDGER", PermissionName = "Add Ledger", Description = "Allow user to add new ledger accounts", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 16, PermissionCode = "ADD_MANUFACTURER", PermissionName = "Add Manufacturer", Description = "Allow user to add new manufacturers", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 17, PermissionCode = "EDIT_MANUFACTURER", PermissionName = "Edit Manufacturer", Description = "Allow user to edit existing manufacturer details", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 18, PermissionCode = "DELETE_MANUFACTURER", PermissionName = "Delete Manufacturer", Description = "Allow user to delete existing manufacturers", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 19, PermissionCode = "ADD_CUSTOMER", PermissionName = "Add Customer", Description = "Allow user to add new customers", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 20, PermissionCode = "EDIT_CUSTOMER", PermissionName = "Edit Customer", Description = "Allow user to edit existing customer details", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 21, PermissionCode = "DELETE_CUSTOMER", PermissionName = "Delete Customer", Description = "Allow user to delete existing customers", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 22, PermissionCode = "ADD_PRICE_LIST", PermissionName = "Add Price List", Description = "Allow user to add new price lists", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 23, PermissionCode = "DELETE_PRICE_LIST", PermissionName = "Delete Price List", Description = "Allow user to delete existing price lists", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 24, PermissionCode = "ADD_SALES_RETURN", PermissionName = "Add Sales Return", Description = "Allow user to add sales return transactions", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 25, PermissionCode = "ADD_QUOTATION", PermissionName = "Add Quotation", Description = "Allow user to add new quotations", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 26, PermissionCode = "EDIT_QUOTATION", PermissionName = "Edit Quotation", Description = "Allow user to edit existing quotations", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 27, PermissionCode = "DELETE_QUOTATION", PermissionName = "Delete Quotation", Description = "Allow user to delete existing quotations", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 28, PermissionCode = "ADD_POS_SALES", PermissionName = "Add POS Sales", Description = "Allow user to create POS sales transactions", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 29, PermissionCode = "ADD_LOCAL_SALES", PermissionName = "Add Local Sales", Description = "Allow user to create local sales transactions", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 30, PermissionCode = "ADD_PURCHASE_ENTRY", PermissionName = "Add Purchase Entry", Description = "Allow user to add new purchase entries", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 31, PermissionCode = "DELETE_PURCHASE_ENTRY", PermissionName = "Delete Purchase Entry", Description = "Allow user to delete existing purchase entries", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 32, PermissionCode = "ADD_PURCHASE_RETURN", PermissionName = "Add Purchase Return", Description = "Allow user to add purchase return transactions", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 33, PermissionCode = "ADD_PURCHASE_ORDER", PermissionName = "Add Purchase Order", Description = "Allow user to add new purchase orders", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 34, PermissionCode = "EDIT_PURCHASE_ORDER", PermissionName = "Edit Purchase Order", Description = "Allow user to edit existing purchase orders", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 35, PermissionCode = "DELETE_PURCHASE_ORDER", PermissionName = "Delete Purchase Order", Description = "Allow user to delete existing purchase orders", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 36, PermissionCode = "STOCK_TRANSFER", PermissionName = "Stock Transfer", Description = "Allow user to transfer stock between branches", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 37, PermissionCode = "STOCK_ADJUSTMENT", PermissionName = "Stock Adjustment", Description = "Allow user to adjust stock quantities", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 38, PermissionCode = "ADD_PAYMENT_VOUCHER", PermissionName = "Add Payment Voucher", Description = "Allow user to add new payment vouchers", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 39, PermissionCode = "ADD_RECEIPT_VOUCHER", PermissionName = "Add Receipt Voucher", Description = "Allow user to add new receipt vouchers", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 40, PermissionCode = "VIEW_REPORT", PermissionName = "View Report", Description = "Allow user to view reports", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 41, PermissionCode = "EXPORT_REPORT", PermissionName = "Export Report", Description = "Allow user to export reports", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 42, PermissionCode = "PRINT_REPORT", PermissionName = "Print Report", Description = "Allow user to print reports", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 43, PermissionCode = "EDIT_GENERAL_SETTINGS", PermissionName = "Edit General Settings", Description = "Allow user to edit general application settings", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 44, PermissionCode = "EDIT_COMPANY_SETTINGS", PermissionName = "Edit Company Settings", Description = "Allow user to edit company profile and settings", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 45, PermissionCode = "EDIT_PAYMENT_SERVICE", PermissionName = "Edit Payment Service", Description = "Allow user to edit payment service settings", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 46, PermissionCode = "EDIT_BARCODE_SETTINGS", PermissionName = "Edit Barcode Settings", Description = "Allow user to edit barcode configuration settings", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 47, PermissionCode = "IMPORT_DATA", PermissionName = "Import Data", Description = "Allow user to import data from external sources", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 48, PermissionCode = "CLEAR_INVOICE", PermissionName = "Clear Invoice", Description = "Allow user to clear or void invoices", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 49, PermissionCode = "CRM_VIEW", PermissionName = "CRM View", Description = "Allow user to access the CRM module", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 50, PermissionCode = "CRM_CREATE_LEAD", PermissionName = "CRM Create Lead", Description = "Allow user to create CRM leads", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 51, PermissionCode = "CRM_EDIT_LEAD", PermissionName = "CRM Edit Lead", Description = "Allow user to edit CRM leads", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 52, PermissionCode = "CRM_DELETE_LEAD", PermissionName = "CRM Delete Lead", Description = "Allow user to delete CRM leads", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 53, PermissionCode = "CRM_ASSIGN_LEAD", PermissionName = "CRM Assign Lead", Description = "Allow user to assign CRM leads", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 54, PermissionCode = "CRM_CREATE_INTERACTION", PermissionName = "CRM Create Interaction", Description = "Allow user to log CRM interactions", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 55, PermissionCode = "CRM_CREATE_TASK", PermissionName = "CRM Create Task", Description = "Allow user to create CRM tasks", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 56, PermissionCode = "CRM_CREATE_PROPOSAL", PermissionName = "CRM Create Proposal", Description = "Allow user to create CRM proposals", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 57, PermissionCode = "CRM_VIEW_DASHBOARD", PermissionName = "CRM View Dashboard", Description = "Allow user to view CRM dashboard metrics", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) },
                new Permission { Id = 58, PermissionCode = "CRM_MANAGE_MASTERS", PermissionName = "CRM Manage Masters", Description = "Allow user to manage CRM masters", IsActive = true, CreatedAt = new DateTime(2025, 1, 1, 0, 0, 0, DateTimeKind.Utc) }
            );

            // ============================================
            // JournalEntry Configuration
            // ============================================
            modelBuilder.Entity<JournalEntry>()
                .HasMany(je => je.Details)
                .WithOne(jed => jed.JournalEntry)
                .HasForeignKey(jed => jed.JournalEntryId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<JournalEntry>()
                .HasIndex(je => je.VoucherNo);

            modelBuilder.Entity<JournalEntry>()
                .HasIndex(je => new { je.StoreId, je.BranchId });

            modelBuilder.Entity<JournalEntry>()
                .Property(je => je.VoucherNo)
                .HasMaxLength(50)
                .IsRequired();

            // ============================================
            // JournalEntryDetail Configuration
            // ============================================
            modelBuilder.Entity<JournalEntryDetail>()
                .HasOne(jed => jed.Ledger)
                .WithMany()
                .HasForeignKey(jed => jed.LedgerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<JournalEntryDetail>()
                .Property(jed => jed.DebitAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<JournalEntryDetail>()
                .Property(jed => jed.CreditAmount)
                .HasPrecision(18, 2);

            // ============================================
            // PaymentVoucher Configuration
            // ============================================
            modelBuilder.Entity<PaymentVoucher>()
                .HasOne(pv => pv.PaymentLedger)
                .WithMany()
                .HasForeignKey(pv => pv.PaymentLedgerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PaymentVoucherEntry>()
                .HasOne(pve => pve.Ledger)
                .WithMany()
                .HasForeignKey(pve => pve.LedgerId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // ReceiptVoucher Configuration
            // ============================================
            modelBuilder.Entity<ReceiptVoucher>()
                .HasOne(rv => rv.PaymentLedger)
                .WithMany()
                .HasForeignKey(rv => rv.PaymentLedgerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ReceiptVoucherEntry>()
                .HasOne(rve => rve.Ledger)
                .WithMany()
                .HasForeignKey(rve => rve.LedgerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<ReceiptVoucherEntry>()
                .HasOne(rve => rve.ReceiptVoucher)
                .WithMany(rv => rv.Entries)
                .HasForeignKey(rve => rve.ReceiptVoucherId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // DayEndClosing Configuration
            // ============================================
            // Unique constraint: Only one closing per branch per day
            modelBuilder.Entity<DayEndClosing>()
                .HasIndex(c => new { c.StoreId, c.BranchId, c.ClosingDate })
                .IsUnique();

            modelBuilder.Entity<DayEndClosing>()
                .HasIndex(c => new { c.BranchId, c.ClosingDate });

            // ============================================
            // Plan Configuration
            // ============================================
            modelBuilder.Entity<Plan>()
                .HasOne(p => p.Distributor)
                .WithMany()
                .HasForeignKey(p => p.DistributorId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<Plan>()
                .Property(p => p.SaleRate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Plan>()
                .Property(p => p.DiscountRate)
                .HasPrecision(5, 2);

            // ============================================
            // DeliveryNoteItem: Decimal Precision
            // ============================================
            modelBuilder.Entity<DeliveryNoteItem>()
                .Property(d => d.Multiplier)
                .HasPrecision(18, 2);

            // ============================================
            // Item: Decimal Precision
            // ============================================
            modelBuilder.Entity<Item>()
                .Property(i => i.PurchaseRate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Item>()
                .Property(i => i.SalesRate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Item>()
                .Property(i => i.MRP)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Item>()
                .Property(i => i.Stock)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Item>()
                .Property(i => i.Tax)
                .HasPrecision(18, 2);

            modelBuilder.Entity<Item>()
                .Property(i => i.NetWeight)
                .HasPrecision(18, 4);

            // ============================================
            // OpeningStock: Decimal Precision
            // ============================================
            modelBuilder.Entity<OpeningStock>()
                .Property(o => o.Quantity)
                .HasPrecision(18, 2);

            modelBuilder.Entity<OpeningStock>()
                .Property(o => o.Cost)
                .HasPrecision(18, 2);

            // ============================================
            // PaymentVoucher: Decimal Precision
            // ============================================
            modelBuilder.Entity<PaymentVoucher>()
                .Property(pv => pv.TotalAmount)
                .HasPrecision(18, 2);

            // ============================================
            // PaymentVoucherEntry: Decimal Precision
            // ============================================
            modelBuilder.Entity<PaymentVoucherEntry>()
                .Property(pve => pve.Amount)
                .HasPrecision(18, 2);

            // ============================================
            // ReceiptNoteItem: Decimal Precision
            // ============================================
            modelBuilder.Entity<ReceiptNoteItem>()
                .Property(rni => rni.ReceiptQty)
                .HasPrecision(18, 2);

            modelBuilder.Entity<ReceiptNoteItem>()
                .Property(rni => rni.CurrentStock)
                .HasPrecision(18, 2);

            modelBuilder.Entity<ReceiptNoteItem>()
                .Property(rni => rni.Multiplier)
                .HasPrecision(18, 2);

            // ============================================
            // ReceiptVoucher: Decimal Precision
            // ============================================
            modelBuilder.Entity<ReceiptVoucher>()
                .Property(rv => rv.TotalAmount)
                .HasPrecision(18, 2);

            // ============================================
            // ReceiptVoucherEntry: Decimal Precision
            // ============================================
            modelBuilder.Entity<ReceiptVoucherEntry>()
                .Property(rve => rve.Amount)
                .HasPrecision(18, 2);

            // ============================================
            // SalesHeader: Decimal Precision
            // ============================================
            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.Subtotal)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.Tax)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.Total)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.CgstAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.SgstAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.IgstAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.Discount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.InvoiceDiscountPercent)
                .HasPrecision(5, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.InvoiceItemsDiscountPercent)
                .HasPrecision(5, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.RoundOff)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.CashDiscount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.CashGiven)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.BalanceGiven)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.PaidAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesHeader>()
                .Property(sh => sh.BalanceAmount)
                .HasPrecision(18, 2);

            // ============================================
            // SalesItem: Decimal Precision
            // ============================================
            modelBuilder.Entity<SalesItem>()
                .Property(si => si.Quantity)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesItem>()
                .Property(si => si.Rate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesItem>()
                .Property(si => si.DiscountPercent)
                .HasPrecision(5, 2);

            modelBuilder.Entity<SalesItem>()
                .Property(si => si.TaxPercent)
                .HasPrecision(5, 2);

            modelBuilder.Entity<SalesItem>()
                .Property(si => si.Tax)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesItem>()
                .Property(si => si.Amount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesItem>()
                .Property(si => si.CostRate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesItem>()
                .Property(si => si.Multiplier)
                .HasPrecision(18, 2);

            // ============================================
            // SalesReturn: Decimal Precision
            // ============================================
            modelBuilder.Entity<SalesReturn>()
                .Property(sr => sr.Quantity)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturn>()
                .Property(sr => sr.Rate)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturn>()
                .Property(sr => sr.Tax)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturn>()
                .Property(sr => sr.Multiplier)
                .HasPrecision(18, 2);

            // ============================================
            // SalesReturnHeader: Decimal Precision
            // ============================================
            modelBuilder.Entity<SalesReturnHeader>()
                .Property(srh => srh.TotalAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnHeader>()
                .Property(srh => srh.TaxableAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnHeader>()
                .Property(srh => srh.CgstAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnHeader>()
                .Property(srh => srh.SgstAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnHeader>()
                .Property(srh => srh.IgstAmount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnHeader>()
                .Property(srh => srh.Discount)
                .HasPrecision(18, 2);

            modelBuilder.Entity<SalesReturnHeader>()
                .Property(srh => srh.RoundOff)
                .HasPrecision(18, 2);

            // ============================================
            // PrinterCategory Configuration
            // ============================================
            modelBuilder.Entity<PrinterCategory>()
                .HasOne(pc => pc.Printer)
                .WithMany(p => p.PrinterCategories)
                .HasForeignKey(pc => pc.PrinterId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<PrinterCategory>()
                .HasOne(pc => pc.Category)
                .WithMany()
                .HasForeignKey(pc => pc.CategoryId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<PrinterCategory>()
                .HasIndex(pc => new { pc.PrinterId, pc.CategoryId })
                .IsUnique();

            // ============================================
            // Ice Rack / Sub-Rack Configuration
            // ============================================
            modelBuilder.Entity<SubRack>()
                .HasOne(sr => sr.Rack)
                .WithMany(r => r.SubRacks)
                .HasForeignKey(sr => sr.RackId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // CakeOrder Configuration
            // ============================================
            modelBuilder.Entity<CakeOrder>()
                .HasIndex(co => new { co.StoreId, co.OrderNo })
                .IsUnique();

            modelBuilder.Entity<CakeOrder>()
                .HasOne(co => co.CreatedByUser)
                .WithMany()
                .HasForeignKey(co => co.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CakeOrder>()
                .Property(co => co.TotalAmount).HasPrecision(18, 2);
            modelBuilder.Entity<CakeOrder>()
                .Property(co => co.AdvanceAmount).HasPrecision(18, 2);
            modelBuilder.Entity<CakeOrder>()
                .Property(co => co.BalanceAmount).HasPrecision(18, 2);

            // CakeOrderItem -> CakeOrder (Cascade)
            modelBuilder.Entity<CakeOrderItem>()
                .HasOne(ci => ci.CakeOrder)
                .WithMany(co => co.Items)
                .HasForeignKey(ci => ci.CakeOrderId)
                .OnDelete(DeleteBehavior.Cascade);

            // CakeOrderItem -> Item (optional, Restrict)
            modelBuilder.Entity<CakeOrderItem>()
                .HasOne(ci => ci.Item)
                .WithMany()
                .HasForeignKey(ci => ci.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<CakeOrderItem>()
                .Property(ci => ci.Rate).HasPrecision(18, 2);
            modelBuilder.Entity<CakeOrderItem>()
                .Property(ci => ci.CustomizationCharge).HasPrecision(18, 2);
            modelBuilder.Entity<CakeOrderItem>()
                .Property(ci => ci.Amount).HasPrecision(18, 2);

            // ============================================
            // RentalSale configuration
            // ============================================
            modelBuilder.Entity<RentalSaleHeader>()
                .HasMany(r => r.RentalSaleItems)
                .WithOne(i => i.RentalSaleHeader)
                .HasForeignKey(i => i.RentalSaleHeaderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RentalSaleHeader>()
                .HasMany(r => r.RentalSalePaymentDetails)
                .WithOne(p => p.RentalSaleHeader)
                .HasForeignKey(p => p.RentalSaleHeaderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RentalSaleItem>()
                .HasOne(i => i.Item)
                .WithMany()
                .HasForeignKey(i => i.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RentalSaleHeader>()
                .HasOne(r => r.Customer)
                .WithMany()
                .HasForeignKey(r => r.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RentalSaleHeader>()
                .HasOne(r => r.Branch)
                .WithMany()
                .HasForeignKey(r => r.BranchId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RentalSaleHeader>()
                .HasOne(r => r.CreatedByUser)
                .WithMany()
                .HasForeignKey(r => r.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<RentalSaleHeader>()
                .Property(r => r.Subtotal).HasPrecision(18, 2);
            modelBuilder.Entity<RentalSaleHeader>()
                .Property(r => r.Tax).HasPrecision(18, 2);
            modelBuilder.Entity<RentalSaleHeader>()
                .Property(r => r.Total).HasPrecision(18, 2);
            modelBuilder.Entity<RentalSaleHeader>()
                .Property(r => r.AdvancePaymentAmount).HasPrecision(18, 2);

            // ============================================
            // SaloonAppointment configuration
            // ============================================
            modelBuilder.Entity<SaloonAppointmentHeader>()
                .HasMany(s => s.SaloonAppointmentItems)
                .WithOne(i => i.SaloonAppointmentHeader)
                .HasForeignKey(i => i.SaloonAppointmentHeaderId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<SaloonAppointmentItem>()
                .HasOne(i => i.Item)
                .WithMany()
                .HasForeignKey(i => i.ItemId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SaloonAppointmentHeader>()
                .HasOne(s => s.Customer)
                .WithMany()
                .HasForeignKey(s => s.CustomerId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SaloonAppointmentHeader>()
                .HasOne(s => s.Branch)
                .WithMany()
                .HasForeignKey(s => s.BranchId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SaloonAppointmentHeader>()
                .HasOne(s => s.Channel)
                .WithMany()
                .HasForeignKey(s => s.ChannelId)
                .OnDelete(DeleteBehavior.Restrict);

            modelBuilder.Entity<SaloonAppointmentHeader>()
                .HasOne(s => s.CreatedByUser)
                .WithMany()
                .HasForeignKey(s => s.CreatedByUserId)
                .OnDelete(DeleteBehavior.Restrict);

            // ============================================
            // Recipe: Relationships and constraints
            // ============================================
            modelBuilder.Entity<Recipe>()
                .HasOne(r => r.Item)
                .WithMany()
                .HasForeignKey(r => r.ItemId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<Recipe>()
                .HasOne(r => r.Variant)
                .WithMany()
                .HasForeignKey(r => r.VariantId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<Recipe>()
                .HasIndex(r => new { r.ItemId, r.VariantId, r.StoreId, r.BranchId })
                .IsUnique()
                .HasFilter(null);

            modelBuilder.Entity<RecipeItem>()
                .HasOne(ri => ri.Recipe)
                .WithMany(r => r.RecipeItems)
                .HasForeignKey(ri => ri.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);

            modelBuilder.Entity<RecipeItem>()
                .HasOne(ri => ri.RawItem)
                .WithMany()
                .HasForeignKey(ri => ri.RawItemId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<RecipeItem>()
                .Property(ri => ri.Quantity)
                .HasPrecision(18, 4);

            modelBuilder.Entity<RecipeItem>()
                .Property(ri => ri.OriginalQuantity)
                .HasPrecision(18, 4);

            modelBuilder.Entity<RecipeItem>()
                .Property(ri => ri.Cost)
                .HasPrecision(18, 4);

            modelBuilder.Entity<Recipe>()
                .Property(r => r.BatchSize)
                .HasPrecision(18, 4);

            modelBuilder.Entity<Recipe>()
                .Property(r => r.CostPerItem)
                .HasPrecision(18, 4);

            modelBuilder.Entity<Recipe>()
                .Property(r => r.RawMaterialCost)
                .HasPrecision(18, 4);

            modelBuilder.Entity<RecipeAdditionalCharge>()
                .HasOne(c => c.Recipe)
                .WithMany(r => r.AdditionalCharges)
                .HasForeignKey(c => c.RecipeId)
                .OnDelete(DeleteBehavior.Cascade);

            // ============================================
            // RecipeConsumptionLog: Relationships and precision
            // ============================================
            modelBuilder.Entity<RecipeConsumptionLog>()
                .HasOne(c => c.RawItem)
                .WithMany()
                .HasForeignKey(c => c.RawItemId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<RecipeConsumptionLog>()
                .HasOne(c => c.SoldItem)
                .WithMany()
                .HasForeignKey(c => c.SoldItemId)
                .OnDelete(DeleteBehavior.NoAction);

            modelBuilder.Entity<RecipeConsumptionLog>()
                .Property(c => c.QuantityDeducted)
                .HasPrecision(18, 4);
        }
    }
}
