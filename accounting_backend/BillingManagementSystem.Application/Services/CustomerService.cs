using BillingManagementSystem.Application.Dtos.Customer;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class CustomerService : Interfaces.ICustomerService
    {
        private readonly ICustomerRepository repository;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _db;

        public CustomerService(ICustomerRepository repository, ITenantService tenantService, ApplicationDbContext db)
        {
            this.repository = repository;
            _tenantService = tenantService;
            _db = db;
        }

        public async Task<CustomerDto> CreateAsync(CreateCustomerDto dto)
        {
			var storeId = _tenantService.GetCurrentStoreId();
			// Only check for duplicate mobile number in the same store
			if (!string.IsNullOrEmpty(dto.MobileNumber))
			{
				var existingByMobile = await _db.Customers
					.Where(c => c.MobileNumber == dto.MobileNumber && c.StoreId == storeId)
					.FirstOrDefaultAsync();
				if (existingByMobile != null)
				{
					throw new InvalidOperationException($"A customer with mobile number '{dto.MobileNumber}' already exists.");
				}
			}

            // Auto-generate CustomersId
            string customersId = await GenerateCustomersIdAsync();

            var entity = new Customer
            {
                Name = dto.Name,
                CustomersId = customersId,
                MobileNumber = dto.MobileNumber,
                Email = dto.Email,
                Location = dto.Location,
                Address = dto.Address,
                Balance = 0, // Calculated from ledger
                TotalPurchases = 0, // Tracked via sales
                CreditLimit = dto.CreditLimit,
                CreditDuedate = dto.CreditDuedate,
                OpeningBalance = dto.OpeningBalance,
                GSTIN = dto.GSTIN,
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId // Required: Each customer must belong to a specific branch
            };

            await repository.AddAsync(entity);

            // Automatically create a ledger for the customer
            // Find the Customer account group — first look for store-specific, then global (StoreId == null)
            var storeId2 = _tenantService.GetCurrentStoreId();
            var customerGroup = await _db.AccountGroups
                .FirstOrDefaultAsync(ag => ag.GroupName == "Customer" && (ag.StoreId == storeId2 || ag.StoreId == null));

            // Auto-create the Customer account group for this store if it doesn't exist
            if (customerGroup == null)
            {
                var lastGroup = await _db.AccountGroups
                    .Where(g => g.StoreId == storeId2)
                    .OrderByDescending(g => g.Id)
                    .FirstOrDefaultAsync();

                int nextNumber = 1;
                if (lastGroup != null && lastGroup.GroupCode.StartsWith("GRP") &&
                    int.TryParse(lastGroup.GroupCode.Substring(3), out int lastNum))
                    nextNumber = lastNum + 1;

                customerGroup = new AccountGroup
                {
                    StoreId = storeId2,
                    GroupCode = $"GRP{nextNumber:D3}",
                    GroupName = "Customer",
                    BaseGroupId = 2, // Current Asset
                    Category = Domain.Enums.AccountGroupCategory.Asset
                };
                _db.AccountGroups.Add(customerGroup);
                await _db.SaveChangesAsync();
            }

            // Generate LedgerCode for customer
            var ledgerCode = await GenerateLedgerCodeAsync(_tenantService.GetCurrentStoreId());

            var ledger = new Ledger
            {
                LedgerCode = ledgerCode,
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId,
                Title = dto.Name,
                AccountGroupId = customerGroup.Id
            };

            _db.Ledgers.Add(ledger);
            await _db.SaveChangesAsync();

            // Link the ledger to the customer
            entity.LedgerId = ledger.Id;
            await repository.UpdateAsync(entity);

            // Auto-create opening balance journal entry if openingBalance > 0
            if (entity.OpeningBalance > 0)
            {
                // Get or create Opening Balance Equity ledger
                var equityLedger = await _db.Ledgers
                    .Where(l => l.StoreId == storeId2 && l.Title == "Opening Balance Equity")
                    .FirstOrDefaultAsync();

                if (equityLedger == null)
                {
                    var equityGroup = await _db.AccountGroups
                        .FirstOrDefaultAsync(ag => (ag.GroupName == "Capital" || ag.GroupName == "Equity") && (ag.StoreId == storeId2 || ag.StoreId == null));

                    var equityLedgerCode = await GenerateLedgerCodeAsync(storeId2);
                    equityLedger = new Ledger
                    {
                        LedgerCode = equityLedgerCode,
                        StoreId = storeId2,
                        BranchId = dto.BranchId,
                        Title = "Opening Balance Equity",
                        AccountGroupId = equityGroup?.Id ?? 1
                    };
                    _db.Ledgers.Add(equityLedger);
                    await _db.SaveChangesAsync();
                }

                var voucherNo = $"OB-{entity.Id:D6}";
                var journalEntry = new JournalEntry
                {
                    StoreId = storeId2,
                    BranchId = dto.BranchId,
                    VoucherNo = voucherNo,
                    VoucherDate = Domain.Helpers.DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    Description = $"Opening balance for customer: {entity.Name}",
                    ReferenceType = "OpeningBalance",
                    CreatedDate = Domain.Helpers.DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    CreatedByUserId = _tenantService.GetCurrentUserId(),
                    Details = new List<JournalEntryDetail>
                    {
                        new JournalEntryDetail
                        {
                            LedgerId = ledger.Id,
                            DebitAmount = entity.OpeningBalance,
                            CreditAmount = 0,
                            Narration = "Opening balance"
                        },
                        new JournalEntryDetail
                        {
                            LedgerId = equityLedger.Id,
                            DebitAmount = 0,
                            CreditAmount = entity.OpeningBalance,
                            Narration = "Opening balance"
                        }
                    }
                };
                _db.JournalEntries.Add(journalEntry);
                await _db.SaveChangesAsync();
            }

            // For new customers, outstanding = opening balance, available credit = credit limit - opening balance
            decimal availableCredit = 0;
            if (entity.CreditLimit > 0)
            {
                availableCredit = Math.Max(0, entity.CreditLimit - entity.OpeningBalance);
            }

            return new CustomerDto
            {
                Id = entity.Id,
                Name = entity.Name,
                CustomersId = entity.CustomersId,
                MobileNumber = entity.MobileNumber,
                Email = entity.Email,
                Location = entity.Location,
                Address = entity.Address,
                OutstandingBalance = entity.OpeningBalance,
                AvailableCredit = availableCredit,
                TotalPurchases = entity.TotalPurchases,
                CreditLimit = entity.CreditLimit,
                CreditDuedate = entity.CreditDuedate,
                OpeningBalance = entity.OpeningBalance,
                BranchId = entity.BranchId,
                BranchName = entity.Branch?.BranchName,
                GSTIN = entity.GSTIN
            };
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await repository.GetByIdAsync(id);
            if (existing == null) return false;

            // Block deletion when the customer is referenced by sales invoices or vouchers
            var references = new List<string>();

            var invoiceNos = await _db.SalesHeaders
                .Where(s => s.CustomerId == id && s.BillNo != null)
                .OrderBy(s => s.Id)
                .Select(s => s.BillNo!)
                .ToListAsync();
            references.AddRange(invoiceNos);

            if (existing.LedgerId.HasValue)
            {
                var ledgerId = existing.LedgerId.Value;

                var paymentVoucherNos = await _db.PaymentVoucherEntries
                    .Where(e => e.LedgerId == ledgerId && e.PaymentVoucher != null)
                    .Select(e => e.PaymentVoucher!.VoucherNo)
                    .Distinct()
                    .ToListAsync();
                references.AddRange(paymentVoucherNos.Where(v => !string.IsNullOrWhiteSpace(v)));

                var receiptVoucherNos = await _db.ReceiptVoucherEntries
                    .Where(e => e.LedgerId == ledgerId && e.ReceiptVoucher != null)
                    .Select(e => e.ReceiptVoucher!.VoucherNo)
                    .Distinct()
                    .ToListAsync();
                references.AddRange(receiptVoucherNos.Where(v => !string.IsNullOrWhiteSpace(v)));
            }

            if (references.Count > 0)
                throw new InvalidOperationException(
                    $"Customer details associated with {string.Join(", ", references)}");

            // Check if the associated ledger has any journal entries
            if (existing.LedgerId.HasValue)
            {
                var hasJournalEntries = await _db.JournalEntryDetails
                    .AnyAsync(jed => jed.LedgerId == existing.LedgerId.Value);

                if (!hasJournalEntries)
                {
                    // Safe to delete the ledger since it has no transactions
                    var ledger = await _db.Ledgers.FindAsync(existing.LedgerId.Value);
                    if (ledger != null)
                    {
                        _db.Ledgers.Remove(ledger);
                    }
                }
                // If it has journal entries, keep the ledger for historical records
            }

            await repository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<CustomerDto>> GetAllAsync()
        {
            var list = await repository.GetAllAsync();
            var storeId = _tenantService.GetCurrentStoreId();
            
            // Get all ledger IDs for customers
            var ledgerIds = list.Where(c => c.LedgerId.HasValue).Select(c => c.LedgerId!.Value).ToList();
            
            // Batch query: Get all ledger balances in one query (filtered by store)
            var ledgerBalances = await _db.JournalEntryDetails
                .Include(jed => jed.JournalEntry)
                .Where(jed => ledgerIds.Contains(jed.LedgerId) && jed.JournalEntry!.StoreId == storeId)
                .GroupBy(jed => jed.LedgerId)
                .Select(g => new { LedgerId = g.Key, Balance = g.Sum(jed => jed.DebitAmount - jed.CreditAmount) })
                .ToDictionaryAsync(x => x.LedgerId, x => x.Balance);

            // Batch query: Calculate total purchases from SalesHeaders for all customers
            var customerIdList = list.Select(c => c.Id).ToList();
            var totalPurchasesMap = await _db.SalesHeaders
                .Where(s => s.CustomerId.HasValue && customerIdList.Contains(s.CustomerId.Value)
                    && s.StoreId == storeId
                    && s.Status == Domain.Enums.InvoiceStatus.Active)
                .GroupBy(s => s.CustomerId!.Value)
                .Select(g => new { CustomerId = g.Key, Total = g.Sum(s => s.Total ?? 0m) })
                .ToDictionaryAsync(x => x.CustomerId, x => x.Total);

            var customerDtos = new List<CustomerDto>();

            foreach (var i in list)
            {
                // Get outstanding balance from pre-fetched data
                decimal outstandingBalance = 0;
                if (i.LedgerId.HasValue && ledgerBalances.TryGetValue(i.LedgerId.Value, out var balance))
                {
                    outstandingBalance = balance;
                }
                else if (!i.LedgerId.HasValue)
                {
                    // No ledger yet, use opening balance
                    outstandingBalance = i.OpeningBalance;
                }

                // Calculate available credit
                decimal availableCredit = 0;
                if (i.CreditLimit > 0)
                {
                    availableCredit = Math.Max(0, i.CreditLimit - outstandingBalance);
                }

                customerDtos.Add(new CustomerDto
                {
                    Id = i.Id,
                    Name = i.Name,
                    CustomersId = i.CustomersId,
                    MobileNumber = i.MobileNumber,
                    Email = i.Email,
                    Location = i.Location,
                    Address = i.Address,
                    OutstandingBalance = outstandingBalance,
                    AvailableCredit = availableCredit,
                    TotalPurchases = totalPurchasesMap.TryGetValue(i.Id, out var calcTotal) ? calcTotal : i.TotalPurchases,
                    CreditLimit = i.CreditLimit,
                    CreditDuedate = i.CreditDuedate,
                    OpeningBalance = i.OpeningBalance,
                    BranchId = i.BranchId,
                    BranchName = i.Branch?.BranchName,
                    GSTIN = i.GSTIN
                });
            }

            return customerDtos;
        }

        public async Task<CustomerDto?> GetByIdAsync(int id)
        {
            var i = await repository.GetByIdAsync(id);
            if (i == null) return null;

            var storeId = _tenantService.GetCurrentStoreId();

            // Calculate outstanding balance from ledger (filtered by store)
            decimal outstandingBalance = 0;
            if (i.LedgerId.HasValue)
            {
                outstandingBalance = await _db.JournalEntryDetails
                    .Include(jed => jed.JournalEntry)
                    .Where(jed => jed.LedgerId == i.LedgerId && jed.JournalEntry!.StoreId == storeId)
                    .SumAsync(jed => jed.DebitAmount - jed.CreditAmount);
            }
            else
            {
                // No ledger yet, use opening balance
                outstandingBalance = i.OpeningBalance;
            }

            // Calculate available credit
            decimal availableCredit = 0;
            if (i.CreditLimit > 0)
            {
                availableCredit = Math.Max(0, i.CreditLimit - outstandingBalance);
            }

            // Calculate total purchases from SalesHeaders
            var calcTotalPurchases = await _db.SalesHeaders
                .Where(s => s.CustomerId == i.Id && s.StoreId == storeId
                    && s.Status == Domain.Enums.InvoiceStatus.Active)
                .SumAsync(s => s.Total ?? 0m);

            return new CustomerDto
            {
                Id = i.Id,
                Name = i.Name,
                CustomersId = i.CustomersId,
                MobileNumber = i.MobileNumber,
                Email = i.Email,
                Location = i.Location,
                Address = i.Address,
                OutstandingBalance = outstandingBalance,
                AvailableCredit = availableCredit,
                TotalPurchases = calcTotalPurchases > 0 ? calcTotalPurchases : i.TotalPurchases,
                CreditLimit = i.CreditLimit,
                CreditDuedate = i.CreditDuedate,
                OpeningBalance = i.OpeningBalance,
                BranchId = i.BranchId,
                BranchName = i.Branch?.BranchName,
                GSTIN = i.GSTIN
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateCustomerDto dto)
        {
            var existing = await repository.GetByIdAsync(id);
            if (existing == null) return false;

            // Prevent updating mobile number to one that already exists for another customer in the same store
            if (!string.IsNullOrEmpty(dto.MobileNumber))
            {
                var storeId = _tenantService.GetCurrentStoreId();
                var duplicateMobile = await _db.Customers
                    .Where(c => c.Id != id && c.MobileNumber == dto.MobileNumber && c.StoreId == storeId)
                    .FirstOrDefaultAsync();

                if (duplicateMobile != null)
                {
                    throw new InvalidOperationException($"A customer with mobile number '{dto.MobileNumber}' already exists.");
                }
            }

            existing.Name = dto.Name;
            existing.CustomersId = dto.CustomersId;
            existing.MobileNumber = dto.MobileNumber;
            existing.Email = dto.Email;
            existing.Location = dto.Location;
            existing.Address = dto.Address;
            // Balance and TotalPurchases are calculated from ledger, not updated manually
            existing.CreditLimit = dto.CreditLimit;
            existing.CreditDuedate = dto.CreditDuedate;
            existing.OpeningBalance = dto.OpeningBalance;
            existing.GSTIN = dto.GSTIN;

            await repository.UpdateAsync(existing);

            // Update the associated ledger's title if it exists
            if (existing.LedgerId.HasValue)
            {
                var ledger = await _db.Ledgers.FindAsync(existing.LedgerId.Value);
                if (ledger != null)
                {
                    ledger.Title = dto.Name;
                    _db.Ledgers.Update(ledger);
                    await _db.SaveChangesAsync();
                }
            }

            return true;
        }

        private async Task<string> GenerateCustomersIdAsync()
        {
            var allCustomers = await repository.GetAllAsync();
            var customerCount = allCustomers.Count();
            var nextNumber = customerCount + 1;
            
            string newCustomersId;
            do
            {
                newCustomersId = $"CUST{nextNumber:D3}";
                var existing = await repository.GetByCustomersIdAsync(newCustomersId);
                if (existing == null || !existing.Any()) break;
                nextNumber++;
            } while (true);

            return newCustomersId;
        }

        private async Task<string> GenerateLedgerCodeAsync(int? storeId)
        {
            var allCodes = await _db.Ledgers
                .Where(l => l.StoreId == storeId && l.LedgerCode != null && l.LedgerCode.StartsWith("LEDG"))
                .Select(l => l.LedgerCode)
                .ToListAsync();

            int maxNumber = 0;
            foreach (var code in allCodes)
            {
                if (code != null && code.Length > 4 && int.TryParse(code.Substring(4), out int num) && num > maxNumber)
                    maxNumber = num;
            }

            return $"LEDG{maxNumber + 1:D4}";
        }
    }
}