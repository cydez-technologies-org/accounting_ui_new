using BillingManagementSystem.Application.Dtos.Vendor;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class VendorService : IVendorService
    {
        private readonly IVendorRepository _repository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _db;

        public VendorService(IVendorRepository repository, ITenantService tenantService, ApplicationDbContext db)
        {
            _repository = repository;
            _tenantService = tenantService;
            _db = db;
        }

        public async Task<VendorDto> CreateAsync(CreateVendorDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();

            // Check for duplicate vendor by name in the same store
            var existingByName = await _db.Vendors
                .Where(v => v.VendorName == dto.VendorName && v.StoreId == storeId)
                .FirstOrDefaultAsync();
            if (existingByName != null)
            {
                throw new InvalidOperationException($"A vendor with the name '{dto.VendorName}' already exists.");
            }

            // Auto-generate VendorCode
            string vendorCode = await GenerateVendorCodeAsync();

            var entity = new Vendor
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                VendorCode = vendorCode,
                VendorName = dto.VendorName,
                ContactPerson = dto.ContactPerson,
                MobileNumber = dto.MobileNumber,
                Email = dto.Email,
                GstNumber = dto.GstNumber,
                OpeningBalance = dto.OpeningBalance
            };

            await _repository.AddAsync(entity);

            // Automatically create a ledger for the vendor
            // Find the Supplier account group
            var supplierGroup = await _db.AccountGroups
                .FirstOrDefaultAsync(ag => 
                    (ag.GroupName == "Supplier" || ag.GroupName == "Suppliers" || 
                     ag.GroupName == "Vendor" || ag.GroupName == "Sundry Creditors" ||
                     ag.GroupName == "Sundry Creditor" || ag.GroupName == "Creditors" ||
                     ag.GroupName == "Accounts Payable") && 
                    (ag.StoreId == null || ag.StoreId == _tenantService.GetCurrentStoreId()));

            // If no supplier/vendor group found, create one automatically
            if (supplierGroup == null)
            {
                supplierGroup = new AccountGroup
                {
                    GroupCode = "SUPPLIER",
                    GroupName = "Sundry Creditors",
                    BaseGroupId = 0,
                    Category = Domain.Enums.AccountGroupCategory.Liability,
                    StoreId = _tenantService.GetCurrentStoreId(),
                    CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                _db.AccountGroups.Add(supplierGroup);
                await _db.SaveChangesAsync();
            }

            // Generate ledger code
            var ledgerCode = await GenerateLedgerCodeAsync(dto.VendorName, _tenantService.GetCurrentStoreId());

            var ledger = new Ledger
            {
                LedgerCode = ledgerCode,
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = _tenantService.GetCurrentBranchId(),
                Title = dto.VendorName,
                AccountGroupId = supplierGroup.Id
            };

            _db.Ledgers.Add(ledger);
            await _db.SaveChangesAsync();

            // Link the ledger to the vendor
            entity.LedgerId = ledger.Id;
            await _repository.UpdateAsync(entity);

            // Auto-create opening balance journal entry if openingBalance > 0
            if (entity.OpeningBalance > 0)
            {
                var currentStoreId = _tenantService.GetCurrentStoreId();

                // Get or create Opening Balance Equity ledger
                var equityLedger = await _db.Ledgers
                    .Where(l => l.StoreId == currentStoreId && l.Title == "Opening Balance Equity")
                    .FirstOrDefaultAsync();

                if (equityLedger == null)
                {
                    var equityGroup = await _db.AccountGroups
                        .FirstOrDefaultAsync(ag => (ag.GroupName == "Capital" || ag.GroupName == "Equity") && (ag.StoreId == currentStoreId || ag.StoreId == null));

                    var equityLedgerCode = await GenerateLedgerCodeAsync("Opening Balance Equity", currentStoreId);
                    equityLedger = new Ledger
                    {
                        LedgerCode = equityLedgerCode,
                        StoreId = currentStoreId,
                        BranchId = _tenantService.GetCurrentBranchId(),
                        Title = "Opening Balance Equity",
                        AccountGroupId = equityGroup?.Id ?? 1
                    };
                    _db.Ledgers.Add(equityLedger);
                    await _db.SaveChangesAsync();
                }

                var voucherNo = $"OB-V{entity.Id:D6}";
                var journalEntry = new JournalEntry
                {
                    StoreId = currentStoreId,
                    BranchId = _tenantService.GetCurrentBranchId(),
                    VoucherNo = voucherNo,
                    VoucherDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    Description = $"Opening balance for vendor: {entity.VendorName}",
                    ReferenceType = "OpeningBalance",
                    CreatedDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    Details = new List<JournalEntryDetail>
                    {
                        new JournalEntryDetail
                        {
                            LedgerId = equityLedger.Id,
                            DebitAmount = entity.OpeningBalance,
                            CreditAmount = 0,
                            Narration = "Opening balance"
                        },
                        new JournalEntryDetail
                        {
                            LedgerId = ledger.Id,
                            DebitAmount = 0,
                            CreditAmount = entity.OpeningBalance,
                            Narration = "Opening balance"
                        }
                    }
                };
                _db.JournalEntries.Add(journalEntry);
                await _db.SaveChangesAsync();
            }

            return new VendorDto
            {
                Id = entity.Id,
                VendorCode = entity.VendorCode,
                VendorName = entity.VendorName,
                ContactPerson = entity.ContactPerson,
                MobileNumber = entity.MobileNumber,
                Email = entity.Email,
                GstNumber = entity.GstNumber
            };
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            await _repository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<VendorDto>> GetAllAsync()
        {
            var list = await _repository.GetAllAsync();
            
            // If no vendors exist for this store, create a default one
            if (!list.Any())
            {
                var defaultVendor = new Vendor
                {
                    StoreId = _tenantService.GetCurrentStoreId(),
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
                await _repository.AddAsync(defaultVendor);
                
                // Refresh the list
                list = await _repository.GetAllAsync();
            }
            
            return list.Select(v => new VendorDto
            {
                Id = v.Id,
                VendorCode = v.VendorCode,
                VendorName = v.VendorName,
                ContactPerson = v.ContactPerson,
                MobileNumber = v.MobileNumber,
                Email = v.Email,
                GstNumber = v.GstNumber
            });
        }

        public async Task<VendorDto?> GetByIdAsync(int id)
        {
            var v = await _repository.GetByIdAsync(id);
            if (v == null) return null;

            return new VendorDto
            {
                Id = v.Id,
                VendorCode = v.VendorCode,
                VendorName = v.VendorName,
                ContactPerson = v.ContactPerson,
                MobileNumber = v.MobileNumber,
                Email = v.Email,
                GstNumber = v.GstNumber
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateVendorDto dto)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            existing.VendorName = dto.VendorName;
            existing.ContactPerson = dto.ContactPerson;
            existing.MobileNumber = dto.MobileNumber;
            existing.Email = dto.Email;
            existing.GstNumber = dto.GstNumber;

            await _repository.UpdateAsync(existing);
            return true;
        }

        private async Task<string> GenerateVendorCodeAsync()
        {
            var allVendors = await _repository.GetAllAsync();
            var vendorCount = allVendors.Count();
            var nextNumber = vendorCount + 1;
            
            string newVendorCode;
            do
            {
                newVendorCode = $"VEN{nextNumber:D3}";
                var existing = await _repository.GetByCodeAsync(newVendorCode);
                if (existing == null) break;
                nextNumber++;
            } while (true);

            return newVendorCode;
        }

        /// <summary>
        /// Generates a unique ledger code for vendor.
        /// Format: VND-XXXX (e.g., VND-0001, VND-0002)
        /// </summary>
        private async Task<string> GenerateLedgerCodeAsync(string vendorName, int? storeId)
        {
            const string prefix = "VND";

            // Find the last ledger code with VND prefix
            var lastLedger = await _db.Ledgers
                .Where(l => l.LedgerCode != null && l.LedgerCode.StartsWith(prefix) && (l.StoreId == storeId || l.StoreId == null))
                .OrderByDescending(l => l.LedgerCode)
                .FirstOrDefaultAsync();

            int nextNumber = 1;
            if (lastLedger != null && !string.IsNullOrEmpty(lastLedger.LedgerCode))
            {
                var parts = lastLedger.LedgerCode.Split('-');
                if (parts.Length > 1 && int.TryParse(parts[^1], out int lastNumber))
                {
                    nextNumber = lastNumber + 1;
                }
            }

            return $"{prefix}-{nextNumber:D4}";
        }
    }
}
