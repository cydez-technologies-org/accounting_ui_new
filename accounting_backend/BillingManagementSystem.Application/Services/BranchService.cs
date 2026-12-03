using BillingManagementSystem.Application.Dtos.Branch;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class BranchService : IBranchService
    {
        private readonly IBranchRepository _repository;
        private readonly ApplicationDbContext _context;
        private readonly IMemoryCache _cache;
        private readonly ISubscriptionService _subscriptionService;
        private readonly ILogger<BranchService> _logger;
        private readonly ITenantService _tenantService;
        private readonly ILedgerService _ledgerService;
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);
        private const string CacheKeyPrefix = "Branches_";

        public BranchService(IBranchRepository repository, ApplicationDbContext context, IMemoryCache cache, ISubscriptionService subscriptionService, ILogger<BranchService> logger, ITenantService tenantService, ILedgerService ledgerService)
        {
            _repository = repository;
            _context = context;
            _cache = cache;
            _subscriptionService = subscriptionService;
            _logger = logger;
            _tenantService = tenantService;
            _ledgerService = ledgerService;
        }

        private string GetCacheKey(int? storeId) => $"{CacheKeyPrefix}{storeId}";

        private void InvalidateCache(int? storeId) => _cache.Remove(GetCacheKey(storeId));

        public async Task<BranchDto> CreateAsync(CreateBranchDto dto)
        {
            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var entity = new Branch
                {
                    StoreId = dto.StoreId,
                    AdminId = dto.AdminId,
                    BranchName = dto.BranchName,
                    BranchType = "Default",
                    Status = dto.Status,
                    Address = dto.Address,
                    State = dto.State,
                    Pincode = dto.Pincode,
                    RegionalLanguage = dto.RegionalLanguage,
                    TableCount = dto.TableCount ?? 0,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };

                await _repository.AddAsync(entity);

                // Create InvoiceSettings for the new branch (use provided values or defaults)
                var invoiceSettings = new InvoiceSettings
                {
                    StoreId = dto.StoreId,
                    BranchId = entity.Id,
                    Prefix = string.IsNullOrEmpty(dto.InvoicePrefix) ? "INV" : dto.InvoicePrefix,
                    LastNumber = dto.InvoiceLastNumber ?? 0,
                    LocalSalesInvoicePrefix = dto.LocalSalesInvoicePrefix,
                    LocalSalesInvoiceLastNumber = dto.LocalSalesInvoiceLastNumber ?? 0,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                _context.InvoiceSettings.Add(invoiceSettings);

                // Create ReceiptSettings for the new branch (with defaults)
                var receiptSettings = new ReceiptSettings
                {
                    StoreId = dto.StoreId,
                    BranchId = entity.Id
                };
                _context.ReceiptSettings.Add(receiptSettings);

                // Create BranchBarcodeSetting for the new branch (with defaults)
                var barcodeSetting = new BranchBarcodeSetting
                {
                    BranchId = entity.Id,
                    StoreId = dto.StoreId ?? 0,
                    BarcodePrefix = "BAR",
                    StartingNumber = 1,
                    CreatedAt = DateTime.Now,
                    UpdatedAt = DateTime.Now
                };
                _context.BranchBarcodeSettings.Add(barcodeSetting);

                await _context.SaveChangesAsync();

                if (dto.StoreId.HasValue)
                    await _ledgerService.EnsureEmployeeLedgerAsync(dto.StoreId.Value, entity.Id);

                await transaction.CommitAsync();
                _cache.Remove($"{CacheKeyPrefix}all");

                // Auto-activate 7-day free trial for the new branch
                try
                {
                    if (dto.StoreId.HasValue)
                        await _subscriptionService.StartTrialAsync(dto.AdminId, dto.StoreId.Value, entity.Id);
                }
                catch (Exception ex)
                {
                    // Trial activation failure should not block branch creation
                    _logger.LogWarning(ex, "Failed to auto-activate free trial for branch {BranchId}", entity.Id);
                }

                // Don't update BranchId for administrators - they should access all branches
                // BranchId will remain null for admins, granting access to all branches in their store

                return new BranchDto
                {
                    Id = entity.Id,
                    StoreId = entity.StoreId,
                    BranchName = entity.BranchName,
                    Status = entity.Status,
                    Address = entity.Address,
                    State = entity.State,
                    Pincode = entity.Pincode,
                    RegionalLanguage = entity.RegionalLanguage,
                    InvoicePrefix = string.IsNullOrEmpty(invoiceSettings.Prefix) ? "INV" : invoiceSettings.Prefix,
                    InvoiceLastNumber = invoiceSettings.LastNumber,
                    LocalSalesInvoicePrefix = invoiceSettings.LocalSalesInvoicePrefix,
                    LocalSalesInvoiceLastNumber = invoiceSettings.LocalSalesInvoiceLastNumber,
                    TableCount = entity.TableCount,
                    CreatedAt = entity.CreatedAt,
                    UpdatedAt = entity.UpdatedAt
                };
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            await _repository.DeleteAsync(id);
            _cache.Remove($"{CacheKeyPrefix}all");
            return true;
        }

        public async Task<IEnumerable<BranchDto>> GetAllAsync()
        {
            var cacheKey = $"{CacheKeyPrefix}all";
            if (_cache.TryGetValue(cacheKey, out IEnumerable<BranchDto>? cached) && cached != null)
                return cached;

            var list = await _repository.GetAllAsync();
            var branchIds = list.Select(b => b.Id).ToList();
            var invoiceSettingsMap = await _context.InvoiceSettings
                .Where(s => s.BranchId.HasValue && branchIds.Contains(s.BranchId.Value))
                .ToDictionaryAsync(s => s.BranchId!.Value);

            var result = list.Select(b => {
                invoiceSettingsMap.TryGetValue(b.Id, out var inv);
                return new BranchDto
                {
                    Id = b.Id,
                    StoreId = b.StoreId,
                    BranchName = b.BranchName,
                    Status = b.Status,
                    Address = b.Address,
                    State = b.State,
                    Pincode = b.Pincode,
                    RegionalLanguage = b.RegionalLanguage,
                    InvoicePrefix = string.IsNullOrEmpty(inv?.Prefix) ? "INV" : inv.Prefix,
                    InvoiceLastNumber = inv?.LastNumber,
                    LocalSalesInvoicePrefix = inv?.LocalSalesInvoicePrefix,
                    LocalSalesInvoiceLastNumber = inv?.LocalSalesInvoiceLastNumber ?? 0,
                    TableCount = b.TableCount,
                    CreatedAt = b.CreatedAt,
                    UpdatedAt = b.UpdatedAt
                };
            }).ToList();

            _cache.Set(cacheKey, (IEnumerable<BranchDto>)result, CacheDuration);
            return result;
        }

        public async Task<BranchDto?> GetByIdAsync(int id)
        {
            var entity = await _repository.GetByIdAsync(id);
            if (entity == null) return null;

            var inv = await _context.InvoiceSettings
                .FirstOrDefaultAsync(s => s.BranchId == entity.Id);

            var invoiceLanguage = await _context.GeneralSettings
                .Where(s => s.BranchId == entity.Id)
                .Select(s => s.InvoiceLanguage)
                .FirstOrDefaultAsync();

            return new BranchDto
            {
                Id = entity.Id,
                StoreId = entity.StoreId,
                BranchName = entity.BranchName,
                Status = entity.Status,
                Address = entity.Address,
                State = entity.State,
                Pincode = entity.Pincode,
                RegionalLanguage = entity.RegionalLanguage,
                InvoicePrefix = string.IsNullOrEmpty(inv?.Prefix) ? "INV" : inv.Prefix,
                InvoiceLastNumber = inv?.LastNumber,
                LocalSalesInvoicePrefix = inv?.LocalSalesInvoicePrefix,
                LocalSalesInvoiceLastNumber = inv?.LocalSalesInvoiceLastNumber ?? 0,
                TableCount = entity.TableCount,
                InvoiceLanguage = string.IsNullOrEmpty(invoiceLanguage) ? "English" : invoiceLanguage,
                CreatedAt = entity.CreatedAt,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<IEnumerable<BranchDto>> GetByAdminIdAsync(string adminId)
        {
            var list = await _repository.GetByAdminIdAsync(adminId);
            var branchIds = list.Select(b => b.Id).ToList();
            var invoiceSettingsMap = await _context.InvoiceSettings
                .Where(s => s.BranchId.HasValue && branchIds.Contains(s.BranchId.Value))
                .ToDictionaryAsync(s => s.BranchId!.Value);

            var invoiceLanguageMap = await _context.GeneralSettings
                .Where(s => branchIds.Contains(s.BranchId))
                .ToDictionaryAsync(s => s.BranchId, s => s.InvoiceLanguage);

            return list.Select(b => {
                invoiceSettingsMap.TryGetValue(b.Id, out var inv);
                invoiceLanguageMap.TryGetValue(b.Id, out var invoiceLanguage);
                return new BranchDto
                {
                    Id = b.Id,
                    StoreId = b.StoreId,
                    BranchName = b.BranchName,
                    Status = b.Status,
                    Address = b.Address,
                    State = b.State,
                    Pincode = b.Pincode,
                    RegionalLanguage = b.RegionalLanguage,
                    InvoicePrefix = string.IsNullOrEmpty(inv?.Prefix) ? "INV" : inv.Prefix,
                    InvoiceLastNumber = inv?.LastNumber,
                    LocalSalesInvoicePrefix = inv?.LocalSalesInvoicePrefix,
                    LocalSalesInvoiceLastNumber = inv?.LocalSalesInvoiceLastNumber ?? 0,
                    TableCount = b.TableCount,
                    InvoiceLanguage = string.IsNullOrEmpty(invoiceLanguage) ? "English" : invoiceLanguage,
                    CreatedAt = b.CreatedAt,
                    UpdatedAt = b.UpdatedAt
                };
            }).ToList();
        }

        public async Task<bool> UpdateAsync(int id, UpdateBranchDto dto)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            if (!string.IsNullOrEmpty(dto.AdminId))
                existing.AdminId = dto.AdminId;
            if (!string.IsNullOrEmpty(dto.BranchName))
                existing.BranchName = dto.BranchName;
            if (!string.IsNullOrEmpty(dto.Status))
                existing.Status = dto.Status;
            if (!string.IsNullOrEmpty(dto.Address))
                existing.Address = dto.Address;
            if (!string.IsNullOrEmpty(dto.State))
                existing.State = dto.State;
            if (!string.IsNullOrEmpty(dto.Pincode))
                existing.Pincode = dto.Pincode;
            if (dto.TableCount.HasValue)
                existing.TableCount = dto.TableCount.Value;

            existing.UpdatedAt = DateTime.Now;

            await _repository.UpdateAsync(existing);
            _cache.Remove($"{CacheKeyPrefix}all");

            // Update InvoiceSettings if provided
            if (!string.IsNullOrEmpty(dto.InvoicePrefix) || dto.InvoiceLastNumber.HasValue
                || dto.LocalSalesInvoicePrefix != null || dto.LocalSalesInvoiceLastNumber.HasValue)
            {
                var invoiceSettings = await _context.InvoiceSettings
                    .FirstOrDefaultAsync(s => s.BranchId == id);

                if (invoiceSettings != null)
                {
                    if (!string.IsNullOrEmpty(dto.InvoicePrefix))
                        invoiceSettings.Prefix = dto.InvoicePrefix;
                    if (dto.InvoiceLastNumber.HasValue)
                        invoiceSettings.LastNumber = dto.InvoiceLastNumber.Value;
                    if (dto.LocalSalesInvoicePrefix != null)
                        invoiceSettings.LocalSalesInvoicePrefix = dto.LocalSalesInvoicePrefix;
                    if (dto.LocalSalesInvoiceLastNumber.HasValue)
                        invoiceSettings.LocalSalesInvoiceLastNumber = dto.LocalSalesInvoiceLastNumber.Value;
                    invoiceSettings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }
                else
                {
                    // Create if doesn't exist
                    invoiceSettings = new InvoiceSettings
                    {
                        StoreId = existing.StoreId,
                        BranchId = id,
                        Prefix = string.IsNullOrEmpty(dto.InvoicePrefix) ? "INV" : dto.InvoicePrefix,
                        LastNumber = dto.InvoiceLastNumber ?? 0,
                        LocalSalesInvoicePrefix = dto.LocalSalesInvoicePrefix,
                        LocalSalesInvoiceLastNumber = dto.LocalSalesInvoiceLastNumber ?? 0,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _context.InvoiceSettings.Add(invoiceSettings);
                }
                await _context.SaveChangesAsync();
            }

            return true;
        }

        public async Task<IEnumerable<BranchDto>> UpdateMultipleAsync(UpdateMultipleBranchesDto dto)
        {
            var updatedBranches = new List<BranchDto>();

            foreach (var branchUpdate in dto.Branches)
            {
                var existing = await _repository.GetByIdAsync(branchUpdate.Id);
                if (existing == null)
                    continue; // Skip branches that don't exist

                if (!string.IsNullOrEmpty(branchUpdate.BranchName))
                    existing.BranchName = branchUpdate.BranchName;
                if (!string.IsNullOrEmpty(branchUpdate.Status))
                    existing.Status = branchUpdate.Status;
                if (!string.IsNullOrEmpty(branchUpdate.Address))
                    existing.Address = branchUpdate.Address;
                if (!string.IsNullOrEmpty(branchUpdate.State))
                    existing.State = branchUpdate.State;
                if (!string.IsNullOrEmpty(branchUpdate.Pincode))
                    existing.Pincode = branchUpdate.Pincode;
                if (!string.IsNullOrEmpty(branchUpdate.RegionalLanguage))
                    existing.RegionalLanguage = branchUpdate.RegionalLanguage;
                if (branchUpdate.TableCount.HasValue)
                    existing.TableCount = branchUpdate.TableCount.Value;

                existing.UpdatedAt = DateTime.Now;

                await _repository.UpdateAsync(existing);

                // Update InvoiceSettings if provided
                if (!string.IsNullOrEmpty(branchUpdate.InvoicePrefix) || branchUpdate.InvoiceLastNumber.HasValue
                    || branchUpdate.LocalSalesInvoicePrefix != null || branchUpdate.LocalSalesInvoiceLastNumber.HasValue)
                {
                    var invoiceSettings = await _context.InvoiceSettings
                        .FirstOrDefaultAsync(s => s.BranchId == branchUpdate.Id);

                    if (invoiceSettings != null)
                    {
                        if (!string.IsNullOrEmpty(branchUpdate.InvoicePrefix))
                            invoiceSettings.Prefix = branchUpdate.InvoicePrefix;
                        if (branchUpdate.InvoiceLastNumber.HasValue)
                            invoiceSettings.LastNumber = branchUpdate.InvoiceLastNumber.Value;
                        if (branchUpdate.LocalSalesInvoicePrefix != null)
                            invoiceSettings.LocalSalesInvoicePrefix = branchUpdate.LocalSalesInvoicePrefix;
                        if (branchUpdate.LocalSalesInvoiceLastNumber.HasValue)
                            invoiceSettings.LocalSalesInvoiceLastNumber = branchUpdate.LocalSalesInvoiceLastNumber.Value;
                        invoiceSettings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                    }
                    else
                    {
                        // Create if doesn't exist
                        invoiceSettings = new InvoiceSettings
                        {
                            StoreId = existing.StoreId,
                            BranchId = branchUpdate.Id,
                            Prefix = string.IsNullOrEmpty(branchUpdate.InvoicePrefix) ? "INV" : branchUpdate.InvoicePrefix,
                            LastNumber = branchUpdate.InvoiceLastNumber ?? 0,
                            LocalSalesInvoicePrefix = branchUpdate.LocalSalesInvoicePrefix,
                            LocalSalesInvoiceLastNumber = branchUpdate.LocalSalesInvoiceLastNumber ?? 0,
                            CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                            UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                        };
                        _context.InvoiceSettings.Add(invoiceSettings);
                    }
                    await _context.SaveChangesAsync();
                }

                var inv = await _context.InvoiceSettings
                    .FirstOrDefaultAsync(s => s.BranchId == existing.Id);

                updatedBranches.Add(new BranchDto
                {
                    Id = existing.Id,
                    StoreId = existing.StoreId,
                    BranchName = existing.BranchName,
                    Status = existing.Status,
                    Address = existing.Address,
                    State = existing.State,
                    Pincode = existing.Pincode,
                    RegionalLanguage = existing.RegionalLanguage,
                    InvoicePrefix = string.IsNullOrEmpty(inv?.Prefix) ? "INV" : inv.Prefix,
                    InvoiceLastNumber = inv?.LastNumber,
                    LocalSalesInvoicePrefix = inv?.LocalSalesInvoicePrefix,
                    LocalSalesInvoiceLastNumber = inv?.LocalSalesInvoiceLastNumber ?? 0,
                    TableCount = existing.TableCount,
                    CreatedAt = existing.CreatedAt,
                    UpdatedAt = existing.UpdatedAt
                });
            }

            return updatedBranches;
        }
    }
}
