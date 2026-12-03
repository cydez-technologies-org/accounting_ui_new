CREATE TABLE [AccountGroups] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [GroupCode] nvarchar(50) NOT NULL,
    [GroupName] nvarchar(200) NOT NULL,
    [BaseGroupId] int NOT NULL,
    [Category] int NOT NULL,
    [CreatedDate] datetime2 NOT NULL,
    [ModifiedDate] datetime2 NULL,
    CONSTRAINT [PK_AccountGroups] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [AspNetRoles] (
    [Id] nvarchar(450) NOT NULL,
    [Name] nvarchar(256) NULL,
    [NormalizedName] nvarchar(256) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoles] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [AspNetUsers] (
    [Id] nvarchar(450) NOT NULL,
    [FullName] nvarchar(max) NULL,
    [UserName] nvarchar(256) NULL,
    [NormalizedUserName] nvarchar(256) NULL,
    [Email] nvarchar(256) NULL,
    [NormalizedEmail] nvarchar(256) NULL,
    [EmailConfirmed] bit NOT NULL,
    [PasswordHash] nvarchar(max) NULL,
    [SecurityStamp] nvarchar(max) NULL,
    [ConcurrencyStamp] nvarchar(max) NULL,
    [PhoneNumber] nvarchar(max) NULL,
    [PhoneNumberConfirmed] bit NOT NULL,
    [TwoFactorEnabled] bit NOT NULL,
    [LockoutEnd] datetimeoffset NULL,
    [LockoutEnabled] bit NOT NULL,
    [AccessFailedCount] int NOT NULL,
    CONSTRAINT [PK_AspNetUsers] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Branches] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [AdminId] nvarchar(100) NULL,
    [BranchName] nvarchar(200) NULL,
    [BranchCode] nvarchar(50) NULL,
    [BranchType] nvarchar(50) NULL,
    [Status] nvarchar(50) NULL,
    [Address] nvarchar(500) NULL,
    [City] nvarchar(100) NULL,
    [State] nvarchar(100) NULL,
    [Pincode] nvarchar(10) NULL,
    [RegionalLanguage] nvarchar(10) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    [RowVersion] rowversion NULL,
    CONSTRAINT [PK_Branches] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Categories] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [CategoryCode] nvarchar(10) NOT NULL,
    [CategoryName] nvarchar(200) NOT NULL,
    CONSTRAINT [PK_Categories] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Dealers] (
    [Id] int NOT NULL IDENTITY,
    [DealerCompanyName] nvarchar(200) NOT NULL,
    [DealerAddress] nvarchar(500) NOT NULL,
    [Email] nvarchar(150) NOT NULL,
    [PhoneNumber] nvarchar(20) NOT NULL,
    [Region] nvarchar(100) NOT NULL,
    [LicenseNumber] nvarchar(50) NULL,
    [Status] nvarchar(20) NOT NULL,
    [BillexLicenses] int NOT NULL,
    [DealerId] nvarchar(20) NULL,
    [DistributorId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NULL,
    [CreatedBy] nvarchar(max) NULL,
    [UpdatedBy] nvarchar(max) NULL,
    CONSTRAINT [PK_Dealers] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Manufacturers] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [Code] nvarchar(50) NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Country] nvarchar(100) NOT NULL,
    [Email] nvarchar(150) NOT NULL,
    [Website] nvarchar(150) NULL,
    CONSTRAINT [PK_Manufacturers] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [OpeningStocks] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [ItemId] int NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [Cost] decimal(18,2) NOT NULL,
    [OpeningDate] datetime2 NOT NULL,
    [IsLocked] bit NOT NULL,
    CONSTRAINT [PK_OpeningStocks] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Permissions] (
    [Id] int NOT NULL IDENTITY,
    [PermissionCode] nvarchar(450) NOT NULL,
    [PermissionName] nvarchar(max) NOT NULL,
    [Description] nvarchar(max) NULL,
    [IsActive] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Permissions] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Salesmen] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(200) NOT NULL,
    [SalesmanId] nvarchar(100) NOT NULL,
    [MobileNumber] nvarchar(20) NULL,
    [Email] nvarchar(150) NULL,
    [TotalSales] decimal(18,2) NOT NULL,
    [Commission] decimal(18,2) NOT NULL,
    [StoreId] int NULL,
    [BranchId] int NULL,
    CONSTRAINT [PK_Salesmen] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [Stores] (
    [Id] int NOT NULL IDENTITY,
    [AdminId] nvarchar(450) NOT NULL,
    [StoreName] nvarchar(200) NOT NULL,
    [BusinessType] nvarchar(100) NULL,
    [Phone] nvarchar(20) NULL,
    [Email] nvarchar(150) NULL,
    [Address] nvarchar(500) NULL,
    [City] nvarchar(100) NULL,
    [GSTIN] nvarchar(15) NULL,
    [Logo] nvarchar(500) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_Stores] PRIMARY KEY ([Id])
);
GO


CREATE TABLE [AspNetRoleClaims] (
    [Id] int NOT NULL IDENTITY,
    [RoleId] nvarchar(450) NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetRoleClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetRoleClaims_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserClaims] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [ClaimType] nvarchar(max) NULL,
    [ClaimValue] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserClaims] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_AspNetUserClaims_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserLogins] (
    [LoginProvider] nvarchar(450) NOT NULL,
    [ProviderKey] nvarchar(450) NOT NULL,
    [ProviderDisplayName] nvarchar(max) NULL,
    [UserId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_AspNetUserLogins] PRIMARY KEY ([LoginProvider], [ProviderKey]),
    CONSTRAINT [FK_AspNetUserLogins_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserRoles] (
    [UserId] nvarchar(450) NOT NULL,
    [RoleId] nvarchar(450) NOT NULL,
    CONSTRAINT [PK_AspNetUserRoles] PRIMARY KEY ([UserId], [RoleId]),
    CONSTRAINT [FK_AspNetUserRoles_AspNetRoles_RoleId] FOREIGN KEY ([RoleId]) REFERENCES [AspNetRoles] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_AspNetUserRoles_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [AspNetUserTokens] (
    [UserId] nvarchar(450) NOT NULL,
    [LoginProvider] nvarchar(450) NOT NULL,
    [Name] nvarchar(450) NOT NULL,
    [Value] nvarchar(max) NULL,
    CONSTRAINT [PK_AspNetUserTokens] PRIMARY KEY ([UserId], [LoginProvider], [Name]),
    CONSTRAINT [FK_AspNetUserTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Distributors] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [CompanyName] nvarchar(200) NOT NULL,
    [Address] nvarchar(500) NULL,
    [Email] nvarchar(150) NULL,
    [PhoneNumber] nvarchar(20) NULL,
    [Location] nvarchar(100) NULL,
    [ContactPersonName] nvarchar(100) NULL,
    [ContactPersonEmail] nvarchar(150) NULL,
    [ContactPersonPhone] nvarchar(20) NULL,
    [BusinessType] nvarchar(100) NULL,
    [GSTIN] nvarchar(15) NULL,
    [CreatedDate] datetime2 NOT NULL,
    [UpdatedDate] datetime2 NOT NULL,
    CONSTRAINT [PK_Distributors] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Distributors_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [RefreshTokens] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [Token] nvarchar(500) NOT NULL,
    [ExpiresAt] datetime2 NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [IsRevoked] bit NOT NULL,
    [RevokedAt] datetime2 NULL,
    CONSTRAINT [PK_RefreshTokens] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_RefreshTokens_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [SalesHeaders] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [CustomerId] int NULL,
    [PaymentMethod] nvarchar(max) NULL,
    [Subtotal] decimal(18,2) NULL,
    [Tax] decimal(18,2) NULL,
    [Total] decimal(18,2) NULL,
    [DeliveryCharge] decimal(18,2) NOT NULL,
    [TaxType] nvarchar(10) NULL,
    [CgstAmount] decimal(18,2) NULL,
    [SgstAmount] decimal(18,2) NULL,
    [IgstAmount] decimal(18,2) NULL,
    [Discount] decimal(18,2) NOT NULL,
    [InvoiceDiscountPercent] decimal(5,2) NOT NULL,
    [RoundOff] decimal(18,2) NOT NULL,
    [CashDiscount] decimal(18,2) NOT NULL,
    [CashGiven] decimal(18,2) NOT NULL,
    [BalanceGiven] decimal(18,2) NOT NULL,
    [InvoiceNumber] nvarchar(50) NULL,
    [InvoiceDate] datetime2 NULL,
    [BillNo] nvarchar(50) NULL,
    [BillDates] datetime2 NULL,
    [Status] int NOT NULL,
    [PaymentStatus] int NOT NULL,
    [PaidAmount] decimal(18,2) NOT NULL,
    [BalanceAmount] decimal(18,2) NOT NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [UpdatedByUserId] nvarchar(450) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_SalesHeaders] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SalesHeaders_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalesHeaders_AspNetUsers_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [Items] (
    [Id] int NOT NULL IDENTITY,
    [ItemCode] nvarchar(50) NOT NULL,
    [Barcode] nvarchar(100) NULL,
    [ItemName] nvarchar(200) NOT NULL,
    [CategoryId] int NOT NULL,
    [ItemClass] int NOT NULL,
    [VariantType] int NOT NULL,
    [BaseUnit] nvarchar(50) NULL,
    [HasVariants] bit NOT NULL,
    [PurchaseRate] decimal(18,2) NOT NULL,
    [SalesRate] decimal(18,2) NOT NULL,
    [MRP] decimal(18,2) NOT NULL,
    [Stock] decimal(18,2) NOT NULL,
    [Tax] decimal(18,2) NOT NULL,
    [GSTType] nvarchar(20) NOT NULL,
    [HSNCode] nvarchar(20) NULL,
    [RegionalName] nvarchar(200) NULL,
    [ManufacturerId] int NULL,
    [SalesInclusive] bit NOT NULL,
    [PurchaseInclusive] bit NOT NULL,
    [Unit] nvarchar(20) NULL,
    [NetWeight] decimal(18,2) NULL,
    [Rack] nvarchar(50) NULL,
    [ImageUrl] nvarchar(500) NULL,
    [StoreId] int NULL,
    [BranchId] int NULL,
    CONSTRAINT [PK_Items] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Items_Categories_CategoryId] FOREIGN KEY ([CategoryId]) REFERENCES [Categories] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Items_Manufacturers_ManufacturerId] FOREIGN KEY ([ManufacturerId]) REFERENCES [Manufacturers] ([Id])
);
GO


CREATE TABLE [GeneralSettings] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NOT NULL,
    [BranchId] int NOT NULL,
    [SwitchToRegionalLanguage] bit NOT NULL,
    [NegativeStockEntry] bit NOT NULL,
    [ShowCashReceived] bit NOT NULL,
    [ShowCashBalance] bit NOT NULL,
    [ReceiptPreview] bit NOT NULL,
    [PrintPreviewScreen] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_GeneralSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_GeneralSettings_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_GeneralSettings_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [InvoiceSettings] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [Prefix] nvarchar(20) NOT NULL,
    [LastNumber] int NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_InvoiceSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InvoiceSettings_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]),
    CONSTRAINT [FK_InvoiceSettings_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id])
);
GO


CREATE TABLE [JournalEntries] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [VoucherNo] nvarchar(50) NOT NULL,
    [VoucherDate] datetime2 NOT NULL,
    [Description] nvarchar(max) NULL,
    [ReferenceType] nvarchar(max) NULL,
    [ReferenceId] int NULL,
    [CreatedDate] datetime2 NOT NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [ModifiedDate] datetime2 NULL,
    [ModifiedByUserId] nvarchar(450) NULL,
    CONSTRAINT [PK_JournalEntries] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_JournalEntries_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_JournalEntries_AspNetUsers_ModifiedByUserId] FOREIGN KEY ([ModifiedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_JournalEntries_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]),
    CONSTRAINT [FK_JournalEntries_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id])
);
GO


CREATE TABLE [Ledgers] (
    [Id] int NOT NULL IDENTITY,
    [LedgerCode] nvarchar(50) NULL,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [Title] nvarchar(200) NOT NULL,
    [AccountGroupId] int NOT NULL,
    CONSTRAINT [PK_Ledgers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Ledgers_AccountGroups_AccountGroupId] FOREIGN KEY ([AccountGroupId]) REFERENCES [AccountGroups] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_Ledgers_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]),
    CONSTRAINT [FK_Ledgers_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id])
);
GO


CREATE TABLE [PaymentServices] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [Cash] bit NOT NULL,
    [Card] bit NOT NULL,
    [Upi] bit NOT NULL,
    [Credit] bit NOT NULL,
    [Split] bit NOT NULL,
    [BankAccountNumber] nvarchar(50) NULL,
    [UpiId] nvarchar(100) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_PaymentServices] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PaymentServices_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]),
    CONSTRAINT [FK_PaymentServices_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id])
);
GO


CREATE TABLE [PosTerminals] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NOT NULL,
    [BranchId] int NOT NULL,
    [TerminalName] nvarchar(100) NOT NULL,
    [IsDefault] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_PosTerminals] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PosTerminals_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_PosTerminals_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ReceiptSettings] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [TemplateId] nvarchar(50) NOT NULL,
    [PaperSize] nvarchar(10) NOT NULL,
    [ShowLogo] bit NOT NULL,
    [ShowQrCode] bit NOT NULL,
    [ShowBarcode] bit NOT NULL,
    [ShowMrp] bit NOT NULL,
    [ShowSavings] bit NOT NULL,
    [ShowTaxBreakdown] bit NOT NULL,
    [ShowAmountInWords] bit NOT NULL,
    [ShowCashReceived] bit NOT NULL,
    [ShowBalanceGiven] bit NOT NULL,
    [ShowItemHsn] bit NOT NULL,
    [ShowItemMrp] bit NOT NULL,
    [ShowItemRate] bit NOT NULL,
    [ShowStoreName] bit NOT NULL,
    [ShowStoreAddress] bit NOT NULL,
    [ShowStorePhone] bit NOT NULL,
    [ShowGstNumber] bit NOT NULL,
    [ShowCustomerName] bit NOT NULL,
    [ShowThankYouMessage] bit NOT NULL,
    [ThankYouMessage] nvarchar(200) NOT NULL,
    [ShowReturnPolicy] bit NOT NULL,
    [ReturnPolicyText] nvarchar(500) NULL,
    [ShowOutstandingAmount] bit NOT NULL,
    [LogoUrl] nvarchar(500) NULL,
    [CustomHeaderText] nvarchar(500) NULL,
    [CustomFooterText] nvarchar(500) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ReceiptSettings] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ReceiptSettings_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]),
    CONSTRAINT [FK_ReceiptSettings_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id])
);
GO


CREATE TABLE [StoreUsers] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [StoreId] int NOT NULL,
    [BranchId] int NULL,
    [CreatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_StoreUsers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_StoreUsers_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_StoreUsers_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [UpiAccounts] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NOT NULL,
    [BranchId] int NOT NULL,
    [UpiId] nvarchar(100) NOT NULL,
    [AccountName] nvarchar(100) NULL,
    [IsDefault] bit NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_UpiAccounts] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UpiAccounts_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_UpiAccounts_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [UserPermissions] (
    [Id] int NOT NULL IDENTITY,
    [UserId] nvarchar(450) NOT NULL,
    [PermissionId] int NOT NULL,
    [StoreId] int NOT NULL,
    [BranchId] int NULL,
    [IsGranted] bit NOT NULL,
    [GrantedAt] datetime2 NOT NULL,
    [GrantedBy] nvarchar(max) NULL,
    CONSTRAINT [PK_UserPermissions] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_UserPermissions_AspNetUsers_UserId] FOREIGN KEY ([UserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_UserPermissions_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_UserPermissions_Permissions_PermissionId] FOREIGN KEY ([PermissionId]) REFERENCES [Permissions] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_UserPermissions_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [PaymentDetails] (
    [Id] int NOT NULL IDENTITY,
    [SalesHeaderId] int NOT NULL,
    [PaymentMethod] nvarchar(50) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_PaymentDetails] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_PaymentDetails_SalesHeaders_SalesHeaderId] FOREIGN KEY ([SalesHeaderId]) REFERENCES [SalesHeaders] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ItemVariants] (
    [Id] int NOT NULL IDENTITY,
    [ItemId] int NOT NULL,
    [Name] nvarchar(100) NOT NULL,
    [Multiplier] decimal(18,4) NOT NULL,
    [Price] decimal(18,2) NULL,
    [MRP] decimal(18,2) NULL,
    [SaleRate] decimal(18,2) NULL,
    [PurchaseRate] decimal(18,2) NULL,
    [Tax] decimal(18,2) NULL,
    [Stock] decimal(18,3) NOT NULL,
    [Barcode] nvarchar(100) NULL,
    [SortOrder] int NOT NULL,
    [IsActive] bit NOT NULL,
    [StoreId] int NULL,
    [BranchId] int NULL,
    CONSTRAINT [PK_ItemVariants] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ItemVariants_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Customers] (
    [Id] int NOT NULL IDENTITY,
    [Name] nvarchar(200) NOT NULL,
    [CustomersId] nvarchar(100) NULL,
    [MobileNumber] nvarchar(20) NULL,
    [Email] nvarchar(150) NULL,
    [Location] nvarchar(200) NULL,
    [Balance] decimal(18,2) NOT NULL,
    [TotalPurchases] decimal(18,2) NOT NULL,
    [CreditLimit] decimal(18,2) NOT NULL,
    [OpeningBalance] decimal(18,2) NOT NULL,
    [GSTIN] nvarchar(15) NULL,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [DealerId] int NULL,
    [LedgerId] int NULL,
    CONSTRAINT [PK_Customers] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Customers_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]),
    CONSTRAINT [FK_Customers_Dealers_DealerId] FOREIGN KEY ([DealerId]) REFERENCES [Dealers] ([Id]),
    CONSTRAINT [FK_Customers_Ledgers_LedgerId] FOREIGN KEY ([LedgerId]) REFERENCES [Ledgers] ([Id])
);
GO


CREATE TABLE [JournalEntryDetails] (
    [Id] int NOT NULL IDENTITY,
    [JournalEntryId] int NOT NULL,
    [LedgerId] int NOT NULL,
    [DebitAmount] decimal(18,2) NOT NULL,
    [CreditAmount] decimal(18,2) NOT NULL,
    [Narration] nvarchar(max) NULL,
    CONSTRAINT [PK_JournalEntryDetails] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_JournalEntryDetails_JournalEntries_JournalEntryId] FOREIGN KEY ([JournalEntryId]) REFERENCES [JournalEntries] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_JournalEntryDetails_Ledgers_LedgerId] FOREIGN KEY ([LedgerId]) REFERENCES [Ledgers] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [PaymentVouchers] (
    [PaymentVoucherId] int NOT NULL IDENTITY,
    [StoreId] int NOT NULL,
    [BranchId] int NOT NULL,
    [VoucherNo] nvarchar(50) NOT NULL,
    [VoucherDate] datetime2 NOT NULL,
    [PaymentMethod] nvarchar(50) NOT NULL,
    [TransactionType] nvarchar(10) NOT NULL,
    [PaymentLedgerId] int NOT NULL,
    [TotalAmount] decimal(18,2) NOT NULL,
    [Remarks] nvarchar(500) NULL,
    [CreatedDate] datetime2 NOT NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [UpdatedDate] datetime2 NULL,
    [UpdatedByUserId] nvarchar(450) NULL,
    CONSTRAINT [PK_PaymentVouchers] PRIMARY KEY ([PaymentVoucherId]),
    CONSTRAINT [FK_PaymentVouchers_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_PaymentVouchers_AspNetUsers_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_PaymentVouchers_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_PaymentVouchers_Ledgers_PaymentLedgerId] FOREIGN KEY ([PaymentLedgerId]) REFERENCES [Ledgers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PaymentVouchers_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ReceiptVouchers] (
    [ReceiptVoucherId] int NOT NULL IDENTITY,
    [StoreId] int NOT NULL,
    [BranchId] int NOT NULL,
    [VoucherNo] nvarchar(50) NOT NULL,
    [VoucherDate] datetime2 NOT NULL,
    [PaymentMethod] nvarchar(50) NOT NULL,
    [TransactionType] nvarchar(10) NOT NULL,
    [PaymentLedgerId] int NOT NULL,
    [TotalAmount] decimal(18,2) NOT NULL,
    [Remarks] nvarchar(500) NULL,
    [CreatedDate] datetime2 NOT NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [UpdatedDate] datetime2 NULL,
    [UpdatedByUserId] nvarchar(450) NULL,
    CONSTRAINT [PK_ReceiptVouchers] PRIMARY KEY ([ReceiptVoucherId]),
    CONSTRAINT [FK_ReceiptVouchers_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_ReceiptVouchers_AspNetUsers_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_ReceiptVouchers_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_ReceiptVouchers_Ledgers_PaymentLedgerId] FOREIGN KEY ([PaymentLedgerId]) REFERENCES [Ledgers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReceiptVouchers_Stores_StoreId] FOREIGN KEY ([StoreId]) REFERENCES [Stores] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [Vendors] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [VendorCode] nvarchar(50) NOT NULL,
    [VendorName] nvarchar(200) NOT NULL,
    [ContactPerson] nvarchar(150) NULL,
    [MobileNumber] nvarchar(20) NULL,
    [Email] nvarchar(150) NULL,
    [GstNumber] nvarchar(50) NULL,
    [Address] nvarchar(500) NULL,
    [OpeningBalance] decimal(18,2) NOT NULL,
    [CurrentBalance] decimal(18,2) NOT NULL,
    [CreditLimit] decimal(18,2) NOT NULL,
    [BankName] nvarchar(200) NULL,
    [AccountNumber] nvarchar(100) NULL,
    [IfscCode] nvarchar(50) NULL,
    [VendorType] nvarchar(100) NULL,
    [LedgerId] int NULL,
    CONSTRAINT [PK_Vendors] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_Vendors_Ledgers_LedgerId] FOREIGN KEY ([LedgerId]) REFERENCES [Ledgers] ([Id])
);
GO


CREATE TABLE [SalesItems] (
    [Id] int NOT NULL IDENTITY,
    [SalesHeaderId] int NOT NULL,
    [ItemId] int NOT NULL,
    [Quantity] decimal(18,3) NOT NULL,
    [Rate] decimal(18,2) NOT NULL,
    [DiscountPercent] decimal(18,2) NOT NULL,
    [TaxPercent] decimal(18,2) NOT NULL,
    [Tax] decimal(18,2) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [CostRate] decimal(18,2) NOT NULL,
    [GstType] nvarchar(20) NULL,
    [VariantId] int NULL,
    [Multiplier] decimal(18,4) NOT NULL,
    [VariantName] nvarchar(100) NULL,
    CONSTRAINT [PK_SalesItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SalesItems_ItemVariants_VariantId] FOREIGN KEY ([VariantId]) REFERENCES [ItemVariants] ([Id]),
    CONSTRAINT [FK_SalesItems_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalesItems_SalesHeaders_SalesHeaderId] FOREIGN KEY ([SalesHeaderId]) REFERENCES [SalesHeaders] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [DeliveryNotes] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [DeliveryNoteID] nvarchar(max) NOT NULL,
    [CustomerId] int NOT NULL,
    [Date] datetime2 NOT NULL,
    [Remarks] nvarchar(max) NOT NULL,
    CONSTRAINT [PK_DeliveryNotes] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DeliveryNotes_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [InvoicePayments] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [InvoiceId] int NOT NULL,
    [ReceiptVoucherId] int NOT NULL,
    [CustomerId] int NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [PaymentDate] datetime2 NOT NULL,
    [Narration] nvarchar(500) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    CONSTRAINT [PK_InvoicePayments] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InvoicePayments_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_InvoicePayments_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_InvoicePayments_JournalEntries_ReceiptVoucherId] FOREIGN KEY ([ReceiptVoucherId]) REFERENCES [JournalEntries] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_InvoicePayments_SalesHeaders_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [SalesHeaders] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [QuotationHeaders] (
    [QuotationId] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [CustomerId] int NULL,
    [QuotationNo] nvarchar(100) NOT NULL,
    [QuotationDate] datetime2 NOT NULL,
    [SubTotal] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [GrandTotal] decimal(18,2) NOT NULL,
    [Remarks] nvarchar(500) NULL,
    [TransportMode] nvarchar(100) NULL,
    [VehicleNumber] nvarchar(50) NULL,
    [DeliveryLocation] nvarchar(255) NULL,
    [DeliveryDate] datetime2 NULL,
    [CreatedDate] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [UpdatedByUserId] nvarchar(450) NULL,
    CONSTRAINT [PK_QuotationHeaders] PRIMARY KEY ([QuotationId]),
    CONSTRAINT [FK_QuotationHeaders_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_QuotationHeaders_AspNetUsers_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [AspNetUsers] ([Id]),
    CONSTRAINT [FK_QuotationHeaders_Branches_BranchId] FOREIGN KEY ([BranchId]) REFERENCES [Branches] ([Id]),
    CONSTRAINT [FK_QuotationHeaders_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id])
);
GO


CREATE TABLE [SalesReturnHeaders] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [ReturnNumber] nvarchar(50) NOT NULL,
    [ReturnDate] datetime2 NOT NULL,
    [CustomerId] int NULL,
    [InvoiceId] int NULL,
    [RefundMethod] int NOT NULL,
    [TotalAmount] decimal(18,2) NOT NULL,
    [TaxableAmount] decimal(18,2) NOT NULL,
    [CgstAmount] decimal(18,2) NOT NULL,
    [SgstAmount] decimal(18,2) NOT NULL,
    [IgstAmount] decimal(18,2) NOT NULL,
    [Discount] decimal(18,2) NOT NULL,
    [RoundOff] decimal(18,2) NOT NULL,
    [TaxType] nvarchar(10) NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [UpdatedByUserId] nvarchar(450) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_SalesReturnHeaders] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SalesReturnHeaders_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalesReturnHeaders_AspNetUsers_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalesReturnHeaders_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]),
    CONSTRAINT [FK_SalesReturnHeaders_SalesHeaders_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [SalesHeaders] ([Id])
);
GO


CREATE TABLE [SalesReturns] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [ReturnNumber] nvarchar(50) NOT NULL,
    [ReturnDate] datetime2 NOT NULL,
    [CustomerId] int NOT NULL,
    [InvoiceId] int NULL,
    [ItemId] int NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [Rate] decimal(18,2) NOT NULL,
    [Tax] decimal(18,2) NOT NULL,
    [RefundMethod] int NOT NULL,
    [Reason] nvarchar(200) NULL,
    [Remarks] nvarchar(500) NULL,
    [VariantId] int NULL,
    [Multiplier] decimal(18,4) NOT NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_SalesReturns] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SalesReturns_Customers_CustomerId] FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalesReturns_ItemVariants_VariantId] FOREIGN KEY ([VariantId]) REFERENCES [ItemVariants] ([Id]),
    CONSTRAINT [FK_SalesReturns_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_SalesReturns_SalesHeaders_InvoiceId] FOREIGN KEY ([InvoiceId]) REFERENCES [SalesHeaders] ([Id])
);
GO


CREATE TABLE [PaymentVoucherEntries] (
    [PaymentVoucherEntryId] int NOT NULL IDENTITY,
    [PaymentVoucherId] int NOT NULL,
    [LedgerId] int NOT NULL,
    [Narration] nvarchar(500) NULL,
    [Amount] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_PaymentVoucherEntries] PRIMARY KEY ([PaymentVoucherEntryId]),
    CONSTRAINT [FK_PaymentVoucherEntries_Ledgers_LedgerId] FOREIGN KEY ([LedgerId]) REFERENCES [Ledgers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PaymentVoucherEntries_PaymentVouchers_PaymentVoucherId] FOREIGN KEY ([PaymentVoucherId]) REFERENCES [PaymentVouchers] ([PaymentVoucherId]) ON DELETE CASCADE
);
GO


CREATE TABLE [ReceiptVoucherEntries] (
    [ReceiptVoucherEntryId] int NOT NULL IDENTITY,
    [ReceiptVoucherId] int NOT NULL,
    [LedgerId] int NOT NULL,
    [Narration] nvarchar(500) NULL,
    [Amount] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_ReceiptVoucherEntries] PRIMARY KEY ([ReceiptVoucherEntryId]),
    CONSTRAINT [FK_ReceiptVoucherEntries_Ledgers_LedgerId] FOREIGN KEY ([LedgerId]) REFERENCES [Ledgers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReceiptVoucherEntries_ReceiptVouchers_ReceiptVoucherId] FOREIGN KEY ([ReceiptVoucherId]) REFERENCES [ReceiptVouchers] ([ReceiptVoucherId]) ON DELETE CASCADE
);
GO


CREATE TABLE [PurchaseHeaders] (
    [PurchaseId] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [VendorId] int NOT NULL,
    [InvoiceNumber] nvarchar(100) NOT NULL,
    [InvoiceDate] datetime2 NOT NULL,
    [SubTotal] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [DiscountAmount] decimal(18,2) NOT NULL,
    [GrandTotal] decimal(18,2) NOT NULL,
    [ReturnedQuantityTotal] decimal(18,2) NOT NULL,
    [PaymentType] nvarchar(50) NOT NULL,
    [TaxType] nvarchar(20) NOT NULL,
    [Remarks] nvarchar(500) NULL,
    [CreatedByUserId] nvarchar(450) NULL,
    [UpdatedByUserId] nvarchar(450) NULL,
    [CreatedDate] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_PurchaseHeaders] PRIMARY KEY ([PurchaseId]),
    CONSTRAINT [FK_PurchaseHeaders_AspNetUsers_CreatedByUserId] FOREIGN KEY ([CreatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PurchaseHeaders_AspNetUsers_UpdatedByUserId] FOREIGN KEY ([UpdatedByUserId]) REFERENCES [AspNetUsers] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PurchaseHeaders_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [PurchaseOrderHeaders] (
    [PurchaseOrderId] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [VendorId] int NOT NULL,
    [OrderNumber] nvarchar(100) NOT NULL,
    [OrderDate] datetime2 NOT NULL,
    [SubTotal] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [DiscountAmount] decimal(18,2) NOT NULL,
    [GrandTotal] decimal(18,2) NOT NULL,
    [Remarks] nvarchar(500) NULL,
    [CreatedDate] datetime2 NOT NULL,
    CONSTRAINT [PK_PurchaseOrderHeaders] PRIMARY KEY ([PurchaseOrderId]),
    CONSTRAINT [FK_PurchaseOrderHeaders_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [ReceiptNotes] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [RNNumber] nvarchar(max) NOT NULL,
    [VendorId] int NOT NULL,
    [Date] datetime2 NOT NULL,
    [Reference] nvarchar(max) NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_ReceiptNotes] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ReceiptNotes_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [DeliveryNoteItems] (
    [Id] int NOT NULL IDENTITY,
    [DeliveryNoteId] int NOT NULL,
    [ItemId] int NOT NULL,
    [Quantity] int NOT NULL,
    [VariantId] int NULL,
    [Multiplier] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_DeliveryNoteItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_DeliveryNoteItems_DeliveryNotes_DeliveryNoteId] FOREIGN KEY ([DeliveryNoteId]) REFERENCES [DeliveryNotes] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_DeliveryNoteItems_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [QuotationItems] (
    [QuotationItemId] int NOT NULL IDENTITY,
    [QuotationId] int NOT NULL,
    [QuotationHeaderQuotationId] int NULL,
    [ItemId] int NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [Rate] decimal(18,2) NOT NULL,
    [Tax] decimal(18,2) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_QuotationItems] PRIMARY KEY ([QuotationItemId]),
    CONSTRAINT [FK_QuotationItems_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_QuotationItems_QuotationHeaders_QuotationHeaderQuotationId] FOREIGN KEY ([QuotationHeaderQuotationId]) REFERENCES [QuotationHeaders] ([QuotationId])
);
GO


CREATE TABLE [SalesReturnItems] (
    [Id] int NOT NULL IDENTITY,
    [SalesReturnHeaderId] int NOT NULL,
    [ItemId] int NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [Rate] decimal(18,2) NOT NULL,
    [Tax] decimal(18,2) NOT NULL,
    [Amount] decimal(18,2) NOT NULL,
    [CostRate] decimal(18,2) NOT NULL,
    [Reason] nvarchar(200) NULL,
    [Remarks] nvarchar(500) NULL,
    [VariantId] int NULL,
    [Multiplier] decimal(18,4) NOT NULL,
    CONSTRAINT [PK_SalesReturnItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_SalesReturnItems_ItemVariants_VariantId] FOREIGN KEY ([VariantId]) REFERENCES [ItemVariants] ([Id]),
    CONSTRAINT [FK_SalesReturnItems_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_SalesReturnItems_SalesReturnHeaders_SalesReturnHeaderId] FOREIGN KEY ([SalesReturnHeaderId]) REFERENCES [SalesReturnHeaders] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [PurchaseItems] (
    [PurchaseItemId] int NOT NULL IDENTITY,
    [PurchaseId] int NOT NULL,
    [ItemId] int NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [Rate] decimal(18,2) NOT NULL,
    [SaleRate] decimal(18,2) NOT NULL,
    [MRP] decimal(18,2) NOT NULL,
    [Cost] decimal(18,2) NOT NULL,
    [CostInc] decimal(18,2) NOT NULL,
    [Gross] decimal(18,2) NOT NULL,
    [TaxPercent] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [DiscountPercent] decimal(18,2) NOT NULL,
    [DiscountAmount] decimal(18,2) NOT NULL,
    [LineTotal] decimal(18,2) NOT NULL,
    [BatchNo] nvarchar(50) NULL,
    [ReceivedDate] datetime2 NULL,
    [SaleTaxInclusive] bit NOT NULL,
    [PurchaseTaxInclusive] bit NOT NULL,
    [VariantId] int NULL,
    [Multiplier] decimal(18,4) NOT NULL,
    CONSTRAINT [PK_PurchaseItems] PRIMARY KEY ([PurchaseItemId]),
    CONSTRAINT [FK_PurchaseItems_ItemVariants_VariantId] FOREIGN KEY ([VariantId]) REFERENCES [ItemVariants] ([Id]),
    CONSTRAINT [FK_PurchaseItems_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PurchaseItems_PurchaseHeaders_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [PurchaseHeaders] ([PurchaseId]) ON DELETE CASCADE
);
GO


CREATE TABLE [PurchaseReturns] (
    [PurchaseReturnId] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [PurchaseId] int NOT NULL,
    [ReturnNumber] nvarchar(100) NOT NULL,
    [ReturnDate] datetime2 NOT NULL,
    [VendorId] int NOT NULL,
    [SubTotal] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [GrandTotal] decimal(18,2) NOT NULL,
    [Reason] nvarchar(500) NULL,
    [Remarks] nvarchar(500) NULL,
    [PaymentType] nvarchar(50) NOT NULL,
    [TaxType] nvarchar(20) NOT NULL,
    [CreatedDate] datetime2 NOT NULL,
    [PurchaseHeaderPurchaseId] int NULL,
    CONSTRAINT [PK_PurchaseReturns] PRIMARY KEY ([PurchaseReturnId]),
    CONSTRAINT [FK_PurchaseReturns_PurchaseHeaders_PurchaseHeaderPurchaseId] FOREIGN KEY ([PurchaseHeaderPurchaseId]) REFERENCES [PurchaseHeaders] ([PurchaseId]),
    CONSTRAINT [FK_PurchaseReturns_PurchaseHeaders_PurchaseId] FOREIGN KEY ([PurchaseId]) REFERENCES [PurchaseHeaders] ([PurchaseId]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PurchaseReturns_Vendors_VendorId] FOREIGN KEY ([VendorId]) REFERENCES [Vendors] ([Id]) ON DELETE NO ACTION
);
GO


CREATE TABLE [PurchaseOrderItems] (
    [PurchaseOrderItemId] int NOT NULL IDENTITY,
    [PurchaseOrderId] int NOT NULL,
    [ItemId] int NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [Rate] decimal(18,2) NOT NULL,
    [PurchaseGstType] nvarchar(20) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [GrandTotal] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_PurchaseOrderItems] PRIMARY KEY ([PurchaseOrderItemId]),
    CONSTRAINT [FK_PurchaseOrderItems_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_PurchaseOrderItems_PurchaseOrderHeaders_PurchaseOrderId] FOREIGN KEY ([PurchaseOrderId]) REFERENCES [PurchaseOrderHeaders] ([PurchaseOrderId]) ON DELETE CASCADE
);
GO


CREATE TABLE [ReceiptNoteItems] (
    [Id] int NOT NULL IDENTITY,
    [ReceiptNoteId] int NOT NULL,
    [ItemId] int NOT NULL,
    [ReceiptQty] decimal(18,2) NOT NULL,
    [CurrentStock] decimal(18,2) NOT NULL,
    [VariantId] int NULL,
    [Multiplier] decimal(18,2) NOT NULL,
    CONSTRAINT [PK_ReceiptNoteItems] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_ReceiptNoteItems_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE NO ACTION,
    CONSTRAINT [FK_ReceiptNoteItems_ReceiptNotes_ReceiptNoteId] FOREIGN KEY ([ReceiptNoteId]) REFERENCES [ReceiptNotes] ([Id]) ON DELETE CASCADE
);
GO


CREATE TABLE [InventoryBatches] (
    [Id] int NOT NULL IDENTITY,
    [StoreId] int NULL,
    [BranchId] int NULL,
    [ItemId] int NOT NULL,
    [VariantId] int NULL,
    [PurchaseItemId] int NULL,
    [BatchNo] nvarchar(50) NULL,
    [CostRate] decimal(18,2) NOT NULL,
    [OriginalQuantity] decimal(18,2) NOT NULL,
    [RemainingQuantity] decimal(18,2) NOT NULL,
    [ReceivedDate] datetime2 NOT NULL,
    [ExpiryDate] datetime2 NULL,
    [CreatedAt] datetime2 NOT NULL,
    [UpdatedAt] datetime2 NOT NULL,
    CONSTRAINT [PK_InventoryBatches] PRIMARY KEY ([Id]),
    CONSTRAINT [FK_InventoryBatches_ItemVariants_VariantId] FOREIGN KEY ([VariantId]) REFERENCES [ItemVariants] ([Id]),
    CONSTRAINT [FK_InventoryBatches_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]) ON DELETE CASCADE,
    CONSTRAINT [FK_InventoryBatches_PurchaseItems_PurchaseItemId] FOREIGN KEY ([PurchaseItemId]) REFERENCES [PurchaseItems] ([PurchaseItemId])
);
GO


CREATE TABLE [PurchaseReturnItems] (
    [PurchaseReturnItemId] int NOT NULL IDENTITY,
    [PurchaseReturnId] int NOT NULL,
    [PurchaseItemId] int NOT NULL,
    [ItemId] int NOT NULL,
    [Quantity] decimal(18,2) NOT NULL,
    [Rate] decimal(18,2) NOT NULL,
    [TaxPercent] decimal(18,2) NOT NULL,
    [TaxAmount] decimal(18,2) NOT NULL,
    [LineTotal] decimal(18,2) NOT NULL,
    [Reason] nvarchar(500) NULL,
    [VariantId] int NULL,
    [Multiplier] decimal(18,4) NOT NULL,
    CONSTRAINT [PK_PurchaseReturnItems] PRIMARY KEY ([PurchaseReturnItemId]),
    CONSTRAINT [FK_PurchaseReturnItems_ItemVariants_VariantId] FOREIGN KEY ([VariantId]) REFERENCES [ItemVariants] ([Id]),
    CONSTRAINT [FK_PurchaseReturnItems_Items_ItemId] FOREIGN KEY ([ItemId]) REFERENCES [Items] ([Id]),
    CONSTRAINT [FK_PurchaseReturnItems_PurchaseItems_PurchaseItemId] FOREIGN KEY ([PurchaseItemId]) REFERENCES [PurchaseItems] ([PurchaseItemId]),
    CONSTRAINT [FK_PurchaseReturnItems_PurchaseReturns_PurchaseReturnId] FOREIGN KEY ([PurchaseReturnId]) REFERENCES [PurchaseReturns] ([PurchaseReturnId]) ON DELETE CASCADE
);
GO


IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'Description', N'IsActive', N'PermissionCode', N'PermissionName') AND [object_id] = OBJECT_ID(N'[Permissions]'))
    SET IDENTITY_INSERT [Permissions] ON;
INSERT INTO [Permissions] ([Id], [CreatedAt], [Description], [IsActive], [PermissionCode], [PermissionName])
VALUES (1, '2025-01-01T00:00:00.0000000Z', N'Allow user to modify item prices during billing', CAST(1 AS bit), N'UPDATE_PRICE_IN_BILL', N'Update Price in Bill'),
(2, '2025-01-01T00:00:00.0000000Z', N'Allow user to apply discount on individual items', CAST(1 AS bit), N'MANAGE_DISCOUNT', N'Item Discount'),
(3, '2025-01-01T00:00:00.0000000Z', N'Allow user to manage inventory and stock', CAST(1 AS bit), N'MANAGE_INVENTORY', N'Manage Inventory'),
(4, '2025-01-01T00:00:00.0000000Z', N'Allow user to manage customer details and profiles', CAST(1 AS bit), N'MANAGE_CUSTOMER', N'Manage Customer'),
(5, '2025-01-01T00:00:00.0000000Z', N'Allow user to apply discount on invoice total amount', CAST(1 AS bit), N'INVOICE_DISCOUNT', N'Invoice Discount');
IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'CreatedAt', N'Description', N'IsActive', N'PermissionCode', N'PermissionName') AND [object_id] = OBJECT_ID(N'[Permissions]'))
    SET IDENTITY_INSERT [Permissions] OFF;
GO


CREATE UNIQUE INDEX [IX_AccountGroups_GroupCode_StoreId] ON [AccountGroups] ([GroupCode], [StoreId]) WHERE [StoreId] IS NOT NULL;
GO


CREATE INDEX [IX_AspNetRoleClaims_RoleId] ON [AspNetRoleClaims] ([RoleId]);
GO


CREATE UNIQUE INDEX [RoleNameIndex] ON [AspNetRoles] ([NormalizedName]) WHERE [NormalizedName] IS NOT NULL;
GO


CREATE INDEX [IX_AspNetUserClaims_UserId] ON [AspNetUserClaims] ([UserId]);
GO


CREATE INDEX [IX_AspNetUserLogins_UserId] ON [AspNetUserLogins] ([UserId]);
GO


CREATE INDEX [IX_AspNetUserRoles_RoleId] ON [AspNetUserRoles] ([RoleId]);
GO


CREATE INDEX [EmailIndex] ON [AspNetUsers] ([NormalizedEmail]);
GO


CREATE UNIQUE INDEX [UserNameIndex] ON [AspNetUsers] ([NormalizedUserName]) WHERE [NormalizedUserName] IS NOT NULL;
GO


CREATE INDEX [IX_Customers_BranchId] ON [Customers] ([BranchId]);
GO


CREATE INDEX [IX_Customers_DealerId] ON [Customers] ([DealerId]);
GO


CREATE INDEX [IX_Customers_LedgerId] ON [Customers] ([LedgerId]);
GO


CREATE INDEX [IX_DeliveryNoteItems_DeliveryNoteId] ON [DeliveryNoteItems] ([DeliveryNoteId]);
GO


CREATE INDEX [IX_DeliveryNoteItems_ItemId] ON [DeliveryNoteItems] ([ItemId]);
GO


CREATE INDEX [IX_DeliveryNotes_CustomerId] ON [DeliveryNotes] ([CustomerId]);
GO


CREATE INDEX [IX_Distributors_UserId] ON [Distributors] ([UserId]);
GO


CREATE INDEX [IX_GeneralSettings_BranchId] ON [GeneralSettings] ([BranchId]);
GO


CREATE UNIQUE INDEX [IX_GeneralSettings_StoreId_BranchId] ON [GeneralSettings] ([StoreId], [BranchId]);
GO


CREATE INDEX [IX_InventoryBatches_ItemId] ON [InventoryBatches] ([ItemId]);
GO


CREATE INDEX [IX_InventoryBatches_PurchaseItemId] ON [InventoryBatches] ([PurchaseItemId]);
GO


CREATE INDEX [IX_InventoryBatches_VariantId] ON [InventoryBatches] ([VariantId]);
GO


CREATE INDEX [IX_InvoicePayments_CreatedByUserId] ON [InvoicePayments] ([CreatedByUserId]);
GO


CREATE INDEX [IX_InvoicePayments_CustomerId] ON [InvoicePayments] ([CustomerId]);
GO


CREATE INDEX [IX_InvoicePayments_InvoiceId] ON [InvoicePayments] ([InvoiceId]);
GO


CREATE INDEX [IX_InvoicePayments_ReceiptVoucherId] ON [InvoicePayments] ([ReceiptVoucherId]);
GO


CREATE INDEX [IX_InvoiceSettings_BranchId] ON [InvoiceSettings] ([BranchId]);
GO


CREATE UNIQUE INDEX [IX_InvoiceSettings_StoreId_BranchId] ON [InvoiceSettings] ([StoreId], [BranchId]) WHERE [StoreId] IS NOT NULL AND [BranchId] IS NOT NULL;
GO


CREATE INDEX [IX_Items_CategoryId] ON [Items] ([CategoryId]);
GO


CREATE INDEX [IX_Items_ManufacturerId] ON [Items] ([ManufacturerId]);
GO


CREATE INDEX [IX_ItemVariants_ItemId] ON [ItemVariants] ([ItemId]);
GO


CREATE INDEX [IX_JournalEntries_BranchId] ON [JournalEntries] ([BranchId]);
GO


CREATE INDEX [IX_JournalEntries_CreatedByUserId] ON [JournalEntries] ([CreatedByUserId]);
GO


CREATE INDEX [IX_JournalEntries_ModifiedByUserId] ON [JournalEntries] ([ModifiedByUserId]);
GO


CREATE INDEX [IX_JournalEntries_StoreId_BranchId] ON [JournalEntries] ([StoreId], [BranchId]);
GO


CREATE INDEX [IX_JournalEntries_VoucherNo] ON [JournalEntries] ([VoucherNo]);
GO


CREATE INDEX [IX_JournalEntryDetails_JournalEntryId] ON [JournalEntryDetails] ([JournalEntryId]);
GO


CREATE INDEX [IX_JournalEntryDetails_LedgerId] ON [JournalEntryDetails] ([LedgerId]);
GO


CREATE INDEX [IX_Ledgers_AccountGroupId] ON [Ledgers] ([AccountGroupId]);
GO


CREATE INDEX [IX_Ledgers_BranchId] ON [Ledgers] ([BranchId]);
GO


CREATE INDEX [IX_Ledgers_StoreId] ON [Ledgers] ([StoreId]);
GO


CREATE INDEX [IX_PaymentDetails_SalesHeaderId] ON [PaymentDetails] ([SalesHeaderId]);
GO


CREATE INDEX [IX_PaymentServices_BranchId] ON [PaymentServices] ([BranchId]);
GO


CREATE INDEX [IX_PaymentServices_StoreId] ON [PaymentServices] ([StoreId]);
GO


CREATE INDEX [IX_PaymentVoucherEntries_LedgerId] ON [PaymentVoucherEntries] ([LedgerId]);
GO


CREATE INDEX [IX_PaymentVoucherEntries_PaymentVoucherId] ON [PaymentVoucherEntries] ([PaymentVoucherId]);
GO


CREATE INDEX [IX_PaymentVouchers_BranchId] ON [PaymentVouchers] ([BranchId]);
GO


CREATE INDEX [IX_PaymentVouchers_CreatedByUserId] ON [PaymentVouchers] ([CreatedByUserId]);
GO


CREATE INDEX [IX_PaymentVouchers_PaymentLedgerId] ON [PaymentVouchers] ([PaymentLedgerId]);
GO


CREATE INDEX [IX_PaymentVouchers_StoreId] ON [PaymentVouchers] ([StoreId]);
GO


CREATE INDEX [IX_PaymentVouchers_UpdatedByUserId] ON [PaymentVouchers] ([UpdatedByUserId]);
GO


CREATE UNIQUE INDEX [IX_Permissions_PermissionCode] ON [Permissions] ([PermissionCode]);
GO


CREATE INDEX [IX_PosTerminals_BranchId] ON [PosTerminals] ([BranchId]);
GO


CREATE INDEX [IX_PosTerminals_StoreId] ON [PosTerminals] ([StoreId]);
GO


CREATE INDEX [IX_PurchaseHeaders_CreatedByUserId] ON [PurchaseHeaders] ([CreatedByUserId]);
GO


CREATE INDEX [IX_PurchaseHeaders_UpdatedByUserId] ON [PurchaseHeaders] ([UpdatedByUserId]);
GO


CREATE INDEX [IX_PurchaseHeaders_VendorId] ON [PurchaseHeaders] ([VendorId]);
GO


CREATE INDEX [IX_PurchaseItems_ItemId] ON [PurchaseItems] ([ItemId]);
GO


CREATE INDEX [IX_PurchaseItems_PurchaseId] ON [PurchaseItems] ([PurchaseId]);
GO


CREATE INDEX [IX_PurchaseItems_VariantId] ON [PurchaseItems] ([VariantId]);
GO


CREATE INDEX [IX_PurchaseOrderHeaders_VendorId] ON [PurchaseOrderHeaders] ([VendorId]);
GO


CREATE INDEX [IX_PurchaseOrderItems_ItemId] ON [PurchaseOrderItems] ([ItemId]);
GO


CREATE INDEX [IX_PurchaseOrderItems_PurchaseOrderId] ON [PurchaseOrderItems] ([PurchaseOrderId]);
GO


CREATE INDEX [IX_PurchaseReturnItems_ItemId] ON [PurchaseReturnItems] ([ItemId]);
GO


CREATE INDEX [IX_PurchaseReturnItems_PurchaseItemId] ON [PurchaseReturnItems] ([PurchaseItemId]);
GO


CREATE INDEX [IX_PurchaseReturnItems_PurchaseReturnId] ON [PurchaseReturnItems] ([PurchaseReturnId]);
GO


CREATE INDEX [IX_PurchaseReturnItems_VariantId] ON [PurchaseReturnItems] ([VariantId]);
GO


CREATE INDEX [IX_PurchaseReturns_PurchaseHeaderPurchaseId] ON [PurchaseReturns] ([PurchaseHeaderPurchaseId]);
GO


CREATE INDEX [IX_PurchaseReturns_PurchaseId] ON [PurchaseReturns] ([PurchaseId]);
GO


CREATE INDEX [IX_PurchaseReturns_VendorId] ON [PurchaseReturns] ([VendorId]);
GO


CREATE INDEX [IX_QuotationHeaders_BranchId] ON [QuotationHeaders] ([BranchId]);
GO


CREATE INDEX [IX_QuotationHeaders_CreatedByUserId] ON [QuotationHeaders] ([CreatedByUserId]);
GO


CREATE INDEX [IX_QuotationHeaders_CustomerId] ON [QuotationHeaders] ([CustomerId]);
GO


CREATE INDEX [IX_QuotationHeaders_UpdatedByUserId] ON [QuotationHeaders] ([UpdatedByUserId]);
GO


CREATE INDEX [IX_QuotationItems_ItemId] ON [QuotationItems] ([ItemId]);
GO


CREATE INDEX [IX_QuotationItems_QuotationHeaderQuotationId] ON [QuotationItems] ([QuotationHeaderQuotationId]);
GO


CREATE INDEX [IX_ReceiptNoteItems_ItemId] ON [ReceiptNoteItems] ([ItemId]);
GO


CREATE INDEX [IX_ReceiptNoteItems_ReceiptNoteId] ON [ReceiptNoteItems] ([ReceiptNoteId]);
GO


CREATE INDEX [IX_ReceiptNotes_VendorId] ON [ReceiptNotes] ([VendorId]);
GO


CREATE INDEX [IX_ReceiptSettings_BranchId] ON [ReceiptSettings] ([BranchId]);
GO


CREATE INDEX [IX_ReceiptSettings_StoreId] ON [ReceiptSettings] ([StoreId]);
GO


CREATE INDEX [IX_ReceiptVoucherEntries_LedgerId] ON [ReceiptVoucherEntries] ([LedgerId]);
GO


CREATE INDEX [IX_ReceiptVoucherEntries_ReceiptVoucherId] ON [ReceiptVoucherEntries] ([ReceiptVoucherId]);
GO


CREATE INDEX [IX_ReceiptVouchers_BranchId] ON [ReceiptVouchers] ([BranchId]);
GO


CREATE INDEX [IX_ReceiptVouchers_CreatedByUserId] ON [ReceiptVouchers] ([CreatedByUserId]);
GO


CREATE INDEX [IX_ReceiptVouchers_PaymentLedgerId] ON [ReceiptVouchers] ([PaymentLedgerId]);
GO


CREATE INDEX [IX_ReceiptVouchers_StoreId] ON [ReceiptVouchers] ([StoreId]);
GO


CREATE INDEX [IX_ReceiptVouchers_UpdatedByUserId] ON [ReceiptVouchers] ([UpdatedByUserId]);
GO


CREATE INDEX [IX_RefreshTokens_UserId] ON [RefreshTokens] ([UserId]);
GO


CREATE INDEX [IX_SalesHeaders_CreatedByUserId] ON [SalesHeaders] ([CreatedByUserId]);
GO


CREATE UNIQUE INDEX [IX_SalesHeaders_StoreId_BillNo] ON [SalesHeaders] ([StoreId], [BillNo]) WHERE [StoreId] IS NOT NULL AND [BillNo] IS NOT NULL;
GO


CREATE INDEX [IX_SalesHeaders_UpdatedByUserId] ON [SalesHeaders] ([UpdatedByUserId]);
GO


CREATE INDEX [IX_SalesItems_ItemId] ON [SalesItems] ([ItemId]);
GO


CREATE INDEX [IX_SalesItems_SalesHeaderId] ON [SalesItems] ([SalesHeaderId]);
GO


CREATE INDEX [IX_SalesItems_VariantId] ON [SalesItems] ([VariantId]);
GO


CREATE INDEX [IX_SalesReturnHeaders_CreatedByUserId] ON [SalesReturnHeaders] ([CreatedByUserId]);
GO


CREATE INDEX [IX_SalesReturnHeaders_CustomerId] ON [SalesReturnHeaders] ([CustomerId]);
GO


CREATE INDEX [IX_SalesReturnHeaders_InvoiceId] ON [SalesReturnHeaders] ([InvoiceId]);
GO


CREATE INDEX [IX_SalesReturnHeaders_UpdatedByUserId] ON [SalesReturnHeaders] ([UpdatedByUserId]);
GO


CREATE INDEX [IX_SalesReturnItems_ItemId] ON [SalesReturnItems] ([ItemId]);
GO


CREATE INDEX [IX_SalesReturnItems_SalesReturnHeaderId] ON [SalesReturnItems] ([SalesReturnHeaderId]);
GO


CREATE INDEX [IX_SalesReturnItems_VariantId] ON [SalesReturnItems] ([VariantId]);
GO


CREATE INDEX [IX_SalesReturns_CustomerId] ON [SalesReturns] ([CustomerId]);
GO


CREATE INDEX [IX_SalesReturns_InvoiceId] ON [SalesReturns] ([InvoiceId]);
GO


CREATE INDEX [IX_SalesReturns_ItemId] ON [SalesReturns] ([ItemId]);
GO


CREATE INDEX [IX_SalesReturns_VariantId] ON [SalesReturns] ([VariantId]);
GO


CREATE INDEX [IX_StoreUsers_StoreId] ON [StoreUsers] ([StoreId]);
GO


CREATE INDEX [IX_StoreUsers_UserId] ON [StoreUsers] ([UserId]);
GO


CREATE INDEX [IX_UpiAccounts_BranchId] ON [UpiAccounts] ([BranchId]);
GO


CREATE INDEX [IX_UpiAccounts_StoreId] ON [UpiAccounts] ([StoreId]);
GO


CREATE INDEX [IX_UserPermissions_BranchId] ON [UserPermissions] ([BranchId]);
GO


CREATE INDEX [IX_UserPermissions_PermissionId] ON [UserPermissions] ([PermissionId]);
GO


CREATE INDEX [IX_UserPermissions_StoreId] ON [UserPermissions] ([StoreId]);
GO


CREATE UNIQUE INDEX [IX_UserPermissions_UserId_PermissionId_StoreId_BranchId] ON [UserPermissions] ([UserId], [PermissionId], [StoreId], [BranchId]) WHERE [BranchId] IS NOT NULL;
GO


CREATE INDEX [IX_Vendors_LedgerId] ON [Vendors] ([LedgerId]);
GO


