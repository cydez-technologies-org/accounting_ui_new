using BillingManagementSystem.Application.Dtos.Store;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class StoreService : IStoreService
    {
        private readonly IStoreRepository _repository;
        private readonly ApplicationDbContext _context;
        private readonly IWebHostEnvironment _webHostEnvironment;
        private readonly ICategoryRepository _categoryRepository;
        private readonly IManufacturerRepository _manufacturerRepository;
        private readonly IVendorRepository _vendorRepository;
        private readonly IBranchRepository _branchRepository;
        private readonly IMemoryCache _cache;
        private readonly ITenantService _tenantService;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
        private const string CacheKeyPrefix = "Stores_";

        private static string NormalizeMasterName(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            return string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim().ToUpperInvariant();
        }

        private async Task<(string taxRegime, string currencyCode, string currencySymbol)> DeriveCountryDefaultsAsync(string? country)
        {
            var code = country?.ToUpperInvariant() ?? "IN";
            var config = await _context.CountryTaxSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.CountryCode == code);
            if (config != null)
                return (config.TaxName, config.Currency, config.CurrencySymbol);

            return code switch
            {
                "AE" => ("VAT", "AED", "AED."),
                "SA" => ("VAT", "SAR", "SAR."),
                "QA" => ("VAT", "QAR", "QAR."),
                "KW" => ("VAT", "KWD", "KWD."),
                "BH" => ("VAT", "BHD", "BHD."),
                "OM" => ("VAT", "OMR", "OMR."),
                "GB" => ("VAT", "GBP", "GBP."),
                _    => ("GST", "INR", "RS.")
            };
        }


        public StoreService(IStoreRepository repository, ApplicationDbContext context, IWebHostEnvironment webHostEnvironment, ICategoryRepository categoryRepository, IManufacturerRepository manufacturerRepository, IVendorRepository vendorRepository, IBranchRepository branchRepository, IMemoryCache cache, ITenantService tenantService)
        {
            _repository = repository;
            _context = context;
            _webHostEnvironment = webHostEnvironment;
            _categoryRepository = categoryRepository;
            _manufacturerRepository = manufacturerRepository;
            _vendorRepository = vendorRepository;
            _branchRepository = branchRepository;
            _cache = cache;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<StoreDto>> GetAllAsync()
        {
            var cacheKey = $"{CacheKeyPrefix}all";
            if (_cache.TryGetValue(cacheKey, out IEnumerable<StoreDto>? cached) && cached != null)
                return cached;

            var stores = await _repository.GetAllAsync();
            var result = stores.Select(s => new StoreDto
            {
                Id = s.Id,
                AdminId = s.AdminId,
                StoreName = s.StoreName,
                BusinessType = s.BusinessType,
                Phone = s.Phone,
                Email = s.Email,
                Address = s.Address,
                State = s.State,
                GSTIN = s.GSTIN,
                Logo = s.Logo,
                CreatedAt = s.CreatedAt,
                UpdatedAt = s.UpdatedAt
            }).ToList();

            _cache.Set(cacheKey, (IEnumerable<StoreDto>)result, CacheDuration);
            return result;
        }

        public async Task<StoreDto?> GetByIdAsync(int id)
        {
            var store = await _repository.GetByIdAsync(id);
            if (store == null) return null;

            return new StoreDto
            {
                Id = store.Id,
                AdminId = store.AdminId,
                StoreName = store.StoreName,
                BusinessType = store.BusinessType,
                Phone = store.Phone,
                Email = store.Email,
                Address = store.Address,
                State = store.State,
                GSTIN = store.GSTIN,
                Country = string.IsNullOrWhiteSpace(store.Country) ? "IN" : store.Country,
                TaxRegime = string.IsNullOrWhiteSpace(store.TaxRegime) ? "GST" : store.TaxRegime,
                CurrencyCode = string.IsNullOrWhiteSpace(store.CurrencyCode) ? "INR" : store.CurrencyCode,
                CurrencySymbol = string.IsNullOrWhiteSpace(store.CurrencySymbol) || store.CurrencySymbol == "₹" ? "RS." : store.CurrencySymbol,
                Logo = store.Logo,
                CreatedAt = store.CreatedAt,
                UpdatedAt = store.UpdatedAt
            };
        }

        public async Task<StoreDto> CreateAsync(CreateStoreDto dto)
        {
            // Save logo if provided
            string? logoPath = null;
            if (dto.Logo != null)
            {
                logoPath = await SaveLogoAsync(dto.Logo);
            }

            var store = new Store
            {
                AdminId = dto.AdminId,
                StoreName = dto.StoreName,
                BusinessType = dto.BusinessType,
                Phone = dto.Phone,
                Email = dto.Email,
                Address = dto.Address,
                State = dto.State,
                GSTIN = dto.GSTIN,
                Logo = logoPath
            };

            var created = await _repository.AddAsync(store);

            // Automatically create StoreUsers entry for the admin
            var storeUser = new StoreUser
            {
                UserId = dto.AdminId,
                StoreId = created.Id,
                BranchId = null, // Will be set when branch is created
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _context.StoreUsers.Add(storeUser);

            // Automatically create a default category for the store
            var defaultCategory = new Category
            {
                StoreId = created.Id,
                CategoryCode = "CAT01",
                CategoryName = "Default"
            };
            await _categoryRepository.AddAsync(defaultCategory);

            // Automatically create a default manufacturer for the store
            var defaultManufacturer = new Manufacturer
            {
                StoreId = created.Id,
                Code = "MFR01",
                Name = "Default"
            };
            await _manufacturerRepository.AddAsync(defaultManufacturer);

            // Automatically create a default vendor for the store
            var defaultVendor = new Vendor
            {
                StoreId = created.Id,
                VendorCode = "VND01",
                VendorName = "Default",
                ContactPerson = "",
                MobileNumber = "",
                Email = "",
                GstNumber = "",
                Address = "",
                OpeningBalance = 0,
                CurrentBalance = 0,
                CreditLimit = 0,
                BankName = "",
                AccountNumber = "",
                IfscCode = "",
                VendorType = "Regular"
            };
            await _vendorRepository.AddAsync(defaultVendor);

            await SeedCrmDefaultsAsync(created.Id);
            await _context.SaveChangesAsync();

            return new StoreDto
            {
                Id = created.Id,
                AdminId = created.AdminId,
                StoreName = created.StoreName,
                BusinessType = created.BusinessType,
                Phone = created.Phone,
                Email = created.Email,
                Address = created.Address,
                State = created.State,
                GSTIN = created.GSTIN,
                Logo = created.Logo,
                CreatedAt = created.CreatedAt,
                UpdatedAt = created.UpdatedAt
            };
        }

        private Task SeedCrmDefaultsAsync(int storeId)
        {
            return Task.CompletedTask;
        }

        /// <summary>
        /// Creates a store along with its branches in a single transaction
        /// </summary>
        public async Task<StoreWithBranchesResponseDto> CreateWithBranchesAsync(CreateStoreWithBranchesDto dto)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Save logo if provided
                string? logoPath = null;
                if (dto.Logo != null)
                {
                    logoPath = await SaveLogoAsync(dto.Logo);
                }

                // 1. Create the Store
                var (taxRegime, currencyCode, currencySymbol) = await DeriveCountryDefaultsAsync(dto.Country);
                var store = new Store
                {
                    AdminId = dto.AdminId,
                    StoreName = dto.StoreName,
                    BusinessType = dto.BusinessType,
                    Phone = dto.Phone,
                    Email = dto.Email,
                    Address = dto.Address,
                    State = dto.State ?? string.Empty,
                    GSTIN = dto.GSTIN,
                    Country = string.IsNullOrWhiteSpace(dto.Country) ? "IN" : dto.Country.ToUpperInvariant(),
                    TaxRegime = taxRegime,
                    CurrencyCode = currencyCode,
                    CurrencySymbol = currencySymbol,
                    Logo = logoPath
                };

                var createdStore = await _repository.AddAsync(store);

                // 2. Create StoreUsers entry for the admin
                var storeUser = new StoreUser
                {
                    UserId = dto.AdminId,
                    StoreId = createdStore.Id,
                    BranchId = null,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                _context.StoreUsers.Add(storeUser);

                // 3. Create default category
                var defaultCategory = new Category
                {
                    StoreId = createdStore.Id,
                    CategoryCode = "CAT01",
                    CategoryName = "Default"
                };
                await _categoryRepository.AddAsync(defaultCategory);

                // 4. Create default manufacturer
                var defaultManufacturer = new Manufacturer
                {
                    StoreId = createdStore.Id,
                    Code = "MFR01",
                    Name = "Default"
                };
                await _manufacturerRepository.AddAsync(defaultManufacturer);

                // 5. Create default vendor
                var defaultVendor = new Vendor
                {
                    StoreId = createdStore.Id,
                    VendorCode = "VND01",
                    VendorName = "Default",
                    ContactPerson = "",
                    MobileNumber = "",
                    Email = "",
                    GstNumber = "",
                    Address = "",
                    OpeningBalance = 0,
                    CurrentBalance = 0,
                    CreditLimit = 0,
                    BankName = "",
                    AccountNumber = "",
                    IfscCode = "",
                    VendorType = "Regular"
                };
                await _vendorRepository.AddAsync(defaultVendor);

                await SeedCrmDefaultsAsync(createdStore.Id);

                // 6. Validate no duplicate branch names
                var branchNames = dto.Branches.Select(b => b.BranchName.ToLower()).ToList();
                if (branchNames.Count != branchNames.Distinct().Count())
                {
                    throw new InvalidOperationException("Duplicate branch names are not allowed");
                }

                // 7. Create all branches
                var branchResponses = new List<BranchResponseDto>();
                foreach (var branchDto in dto.Branches)
                {
                    var branch = new Branch
                    {
                        StoreId = createdStore.Id,
                        AdminId = dto.AdminId,
                        BranchName = branchDto.BranchName,
                        BranchType = branchDto.BranchType ?? "Default",
                        Status = branchDto.Status ?? "Active",
                        Address = branchDto.Address,
                        City = branchDto.City,
                        State = branchDto.State,
                        Pincode = branchDto.Pincode,
                        RegionalLanguage = branchDto.RegionalLanguage,
                        TableCount = branchDto.TableCount ?? 0,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };

                    await _branchRepository.AddAsync(branch);

                    // 8. Create InvoiceSettings for each branch
                    var invoiceSettings = new InvoiceSettings
                    {
                        StoreId = createdStore.Id,
                        BranchId = branch.Id,
                        Prefix = branchDto.InvoicePrefix ?? "INV",
                        LastNumber = branchDto.InvoiceLastNumber ?? 0,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _context.InvoiceSettings.Add(invoiceSettings);

                    // 9. Create ReceiptSettings for each branch (with defaults)
                    var receiptSettings = new ReceiptSettings
                    {
                        StoreId = createdStore.Id,
                        BranchId = branch.Id
                    };
                    _context.ReceiptSettings.Add(receiptSettings);

                    branchResponses.Add(new BranchResponseDto
                    {
                        Id = branch.Id,
                        BranchName = branch.BranchName ?? "",
                        Status = branch.Status,
                        InvoicePrefix = invoiceSettings.Prefix,
                        InvoiceLastNumber = invoiceSettings.LastNumber,
                        TableCount = branch.TableCount
                    });
                }

                // 10. Create default AccountGroups & Ledgers for each branch
                var defaultGroups = new (string Code, string Name, int BaseGroupId, AccountGroupCategory Category)[]
                {
                    ("GRP004", "Cash",     2, AccountGroupCategory.Asset),
                    ("GRP003", "Bank",     2, AccountGroupCategory.Asset),
                    ("GRP011", "Sales",    5, AccountGroupCategory.Income),
                    ("GRP012", "Purchase", 4, AccountGroupCategory.Expense),
                    ("GRPEMP", "Employee", 8, AccountGroupCategory.Expense),
                };

                foreach (var grp in defaultGroups)
                {
                    // Find or create the account group (store-level, shared across branches)
                    var accountGroup = await _context.AccountGroups
                        .FirstOrDefaultAsync(ag => ag.GroupName == grp.Name
                            && (ag.StoreId == null || ag.StoreId == createdStore.Id));

                    if (accountGroup == null)
                    {
                        accountGroup = new AccountGroup
                        {
                            StoreId = createdStore.Id,
                            GroupCode = grp.Code,
                            GroupName = grp.Name,
                            BaseGroupId = grp.BaseGroupId,
                            Category = grp.Category,
                            CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
                        };
                        _context.AccountGroups.Add(accountGroup);
                        await _context.SaveChangesAsync(); // flush to get Id
                    }

                    // Create a ledger per branch
                    foreach (var br in branchResponses)
                    {
                        var ledgerExists = await _context.Ledgers
                            .AnyAsync(l => l.Title == grp.Name
                                && l.StoreId == createdStore.Id
                                && l.BranchId == br.Id);

                        if (!ledgerExists)
                        {
                            _context.Ledgers.Add(new Ledger
                            {
                                LedgerCode = $"{grp.Name.ToUpper().Replace(" ", "")}{br.Id:D3}",
                                StoreId = createdStore.Id,
                                BranchId = br.Id,
                                Title = grp.Name,
                                AccountGroupId = accountGroup.Id
                            });
                        }
                    }
                }

                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                return new StoreWithBranchesResponseDto
                {
                    StoreId = createdStore.Id,
                    StoreName = createdStore.StoreName ?? "",
                    Country = createdStore.Country,
                    TaxRegime = createdStore.TaxRegime,
                    CurrencyCode = createdStore.CurrencyCode,
                    CurrencySymbol = createdStore.CurrencySymbol,
                    Branches = branchResponses
                };
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                // Unwrap inner exceptions to aid debugging
                var innerMsg = ex.InnerException?.Message ?? ex.Message;
                var deepInner = ex.InnerException?.InnerException?.Message;
                var detail = deepInner != null ? $"{innerMsg} → {deepInner}" : innerMsg;
                throw new InvalidOperationException($"Store creation failed: {detail}", ex);
            }
        }

        public async Task<bool> UpdateAsync(int id, UpdateStoreDto dto)
        {
            var store = await _repository.GetByIdAsync(id);
            if (store == null) return false;

            // Save new logo if provided
            if (dto.Logo != null)
            {
                // Delete old logo if exists
                if (!string.IsNullOrEmpty(store.Logo))
                {
                    DeleteLogoFile(store.Logo);
                }
                store.Logo = await SaveLogoAsync(dto.Logo);
            }

            store.StoreName = dto.StoreName;
            store.BusinessType = dto.BusinessType;
            store.Phone = dto.Phone;
            store.Email = dto.Email;
            store.Address = dto.Address;
            store.State = dto.State ?? store.State;
            store.GSTIN = dto.GSTIN;
            if (!string.IsNullOrWhiteSpace(dto.Country))
            {
                var (taxRegime, currencyCode, currencySymbol) = await DeriveCountryDefaultsAsync(dto.Country);
                store.Country = dto.Country.ToUpperInvariant();
                store.TaxRegime = taxRegime;
                store.CurrencyCode = currencyCode;
                store.CurrencySymbol = currencySymbol;
            }

            var updated = await _repository.UpdateAsync(store);
            if (updated) _cache.Remove($"{CacheKeyPrefix}all");
            return updated;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var store = await _repository.GetByIdAsync(id);
            if (store != null && !string.IsNullOrEmpty(store.Logo))
            {
                DeleteLogoFile(store.Logo);
            }
            var deleted = await _repository.DeleteAsync(id);
            if (deleted) _cache.Remove($"{CacheKeyPrefix}all");
            return deleted;
        }

        private async Task<string> SaveLogoAsync(IFormFile logo)
        {
            var uploadsFolder = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "logos");
            Directory.CreateDirectory(uploadsFolder);

            var uniqueFileName = $"{Guid.NewGuid()}_{logo.FileName}";
            var filePath = Path.Combine(uploadsFolder, uniqueFileName);

            using (var fileStream = new FileStream(filePath, FileMode.Create))
            {
                await logo.CopyToAsync(fileStream);
            }

            return $"/uploads/logos/{uniqueFileName}";
        }

        private void DeleteLogoFile(string logoUrl)
        {
            try
            {
                var fileName = logoUrl.Replace("/uploads/logos/", "");
                var filePath = Path.Combine(_webHostEnvironment.WebRootPath, "uploads", "logos", fileName);
                if (File.Exists(filePath))
                {
                    File.Delete(filePath);
                }
            }
            catch
            {
                // Silently fail if file deletion fails
            }
        }
    }
}
