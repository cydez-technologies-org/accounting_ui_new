using BillingManagementSystem.Application.Dtos.KeyManagement;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class KeyManagementService : IKeyManagementService
    {
        private readonly IKeyTransactionRepository _repository;
        private readonly IDealerRepository _dealerRepository;
        private readonly IKeyUsageRepository _keyUsageRepository;
        private readonly ApplicationDbContext _context;

        public KeyManagementService(
            IKeyTransactionRepository repository,
            IDealerRepository dealerRepository,
            IKeyUsageRepository keyUsageRepository,
            ApplicationDbContext context)
        {
            _repository = repository;
            _dealerRepository = dealerRepository;
            _keyUsageRepository = keyUsageRepository;
            _context = context;
        }

        public async Task<IEnumerable<KeyTransactionDto>> GetAllAsync()
        {
            var transactions = await _repository.GetAllAsync();
            return transactions.Select(MapToDto);
        }

        public async Task<KeyTransactionDto?> GetByIdAsync(int id)
        {
            var transaction = await _repository.GetByIdAsync(id);
            return transaction != null ? MapToDto(transaction) : null;
        }

        public async Task<IEnumerable<KeyTransactionDto>> GetByDealerIdAsync(int dealerId)
        {
            var transactions = await _repository.GetByDealerIdAsync(dealerId);
            return transactions.Select(MapToDto);
        }

        public async Task<IEnumerable<KeyTransactionDto>> GetByDistributorIdAsync(int distributorId)
        {
            var transactions = await _repository.GetByDistributorIdAsync(distributorId);
            return transactions.Select(MapToDto);
        }

        public async Task<DealerKeySummaryDto> GetDealerKeySummaryAsync(int dealerId)
        {
            var dealer = await _dealerRepository.GetByIdAsync(dealerId);
            if (dealer == null)
                throw new KeyNotFoundException($"Dealer with ID {dealerId} not found.");

            var transactions = await _repository.GetByDealerIdAsync(dealerId);
            var transactionList = transactions.ToList();

            // Get wallet balance
            var balance = await _context.DealerKeyBalances
                .FirstOrDefaultAsync(b => b.DealerId == dealerId);

            return new DealerKeySummaryDto
            {
                DealerId = dealerId,
                DealerCompanyName = dealer.DealerCompanyName,
                KeyId = balance?.KeyId ?? string.Empty,
                TotalKeysPurchased = balance?.TotalKeysPurchased ?? 0,
                TotalKeysUsed = balance?.TotalKeysUsed ?? 0,
                AvailableKeys = balance?.AvailableKeys ?? 0,
                TotalAmountPaid = transactionList.Sum(t => t.AmountPaid),
                TotalTransactions = transactionList.Count
            };
        }

        public async Task<DealerKeySummaryDto> GetDealerKeyBalanceAsync(int dealerId)
        {
            var dealer = await _dealerRepository.GetByIdAsync(dealerId);
            if (dealer == null)
                throw new KeyNotFoundException($"Dealer with ID {dealerId} not found.");

            var balance = await _context.DealerKeyBalances
                .FirstOrDefaultAsync(b => b.DealerId == dealerId);

            var transactions = await _repository.GetByDealerIdAsync(dealerId);
            var transactionList = transactions.ToList();

            return new DealerKeySummaryDto
            {
                DealerId = dealerId,
                DealerCompanyName = dealer.DealerCompanyName,
                KeyId = balance?.KeyId ?? string.Empty,
                TotalKeysPurchased = balance?.TotalKeysPurchased ?? 0,
                TotalKeysUsed = balance?.TotalKeysUsed ?? 0,
                AvailableKeys = balance?.AvailableKeys ?? 0,
                TotalAmountPaid = transactionList.Sum(t => t.AmountPaid),
                TotalTransactions = transactionList.Count
            };
        }

        public async Task<KeyTransactionDto> BuyKeysAsync(CreateKeyTransactionDto dto)
        {
            // Validate
            if (dto.AmountPaid < 0)
                throw new InvalidOperationException("Amount paid cannot be negative.");

            if (dto.NumberOfKeys <= 0)
                throw new InvalidOperationException("Number of keys must be at least 1.");

            var dealer = await _dealerRepository.GetByIdAsync(dto.DealerId);
            if (dealer == null)
                throw new KeyNotFoundException($"Dealer with ID {dto.DealerId} not found.");

            // Create the transaction record
            var transaction = new KeyTransaction
            {
                DealerId = dto.DealerId,
                DistributorId = dto.DistributorId,
                AmountPaid = dto.AmountPaid,
                KeysPurchased = dto.NumberOfKeys,
                PlanId = dto.PlanId,
                Notes = dto.Notes,
                KeyType = dto.KeyType ?? "Commercial"
            };

            await _repository.AddAsync(transaction);

            // Generate sequential key codes for each key
            var keyCodes = await GenerateKeyCodesAsync(dto.NumberOfKeys);
            var dealerKeys = new List<DealerKey>();
            for (int i = 0; i < dto.NumberOfKeys; i++)
            {
                dealerKeys.Add(new DealerKey
                {
                    KeyCode = keyCodes[i],
                    DealerId = dto.DealerId,
                    KeyTransactionId = transaction.Id,
                    PlanId = dto.PlanId,
                    KeyType = dto.KeyType ?? "Commercial",
                    IsUsed = false,
                    CreatedAt = DateTimeHelper.IndianNow
                });
            }
            _context.DealerKeys.AddRange(dealerKeys);

            // Upsert DealerKeyBalance (wallet)
            var balance = await _context.DealerKeyBalances
                .FirstOrDefaultAsync(b => b.DealerId == dto.DealerId);

            if (balance == null)
            {
                var nextId = await _context.DealerKeyBalances.CountAsync() + 1;
                balance = new DealerKeyBalance
                {
                    KeyId = $"KEY-{nextId:D5}",
                    DealerId = dto.DealerId,
                    TotalKeysPurchased = dto.NumberOfKeys,
                    TotalKeysUsed = 0,
                    AvailableKeys = dto.NumberOfKeys,
                    CreatedAt = DateTimeHelper.IndianNow,
                    UpdatedAt = DateTimeHelper.IndianNow
                };
                _context.DealerKeyBalances.Add(balance);
            }
            else
            {
                balance.TotalKeysPurchased += dto.NumberOfKeys;
                balance.AvailableKeys += dto.NumberOfKeys;
                balance.UpdatedAt = DateTimeHelper.IndianNow;
            }

            await _context.SaveChangesAsync();

            // Reload with navigation properties
            var saved = await _repository.GetByIdAsync(transaction.Id);
            var result = MapToDto(saved!);
            result.KeyCodes = dealerKeys.Select(k => k.KeyCode).ToList();
            return result;
        }

        public async Task<KeyTransactionDto> UpdateAsync(int id, UpdateKeyTransactionDto dto)
        {
            var transaction = await _repository.GetByIdAsync(id);
            if (transaction == null)
                throw new KeyNotFoundException($"Key transaction with ID {id} not found.");

            if (dto.AmountPaid < 0)
                throw new InvalidOperationException("Amount paid cannot be negative.");

            if (dto.NumberOfKeys <= 0)
                throw new InvalidOperationException("Number of keys must be at least 1.");

            int oldKeyCount = transaction.KeysPurchased;
            int newKeyCount = dto.NumberOfKeys;
            int keyDifference = newKeyCount - oldKeyCount;

            transaction.AmountPaid = dto.AmountPaid;
            transaction.KeysPurchased = newKeyCount;
            transaction.Notes = dto.Notes;
            transaction.UpdatedAt = DateTimeHelper.IndianNow;

            await _repository.UpdateAsync(transaction);

            // Handle key difference
            if (keyDifference > 0)
            {
                // Add new keys
                var newKeyCodes = await GenerateKeyCodesAsync(keyDifference);
                var newKeys = new List<DealerKey>();
                for (int i = 0; i < keyDifference; i++)
                {
                    newKeys.Add(new DealerKey
                    {
                        KeyCode = newKeyCodes[i],
                        DealerId = transaction.DealerId,
                        KeyTransactionId = transaction.Id,
                        IsUsed = false,
                        CreatedAt = DateTimeHelper.IndianNow
                    });
                }
                _context.DealerKeys.AddRange(newKeys);
            }
            else if (keyDifference < 0)
            {
                // Remove unused keys (only non-used ones)
                var unusedKeys = await _context.DealerKeys
                    .Where(k => k.KeyTransactionId == id && !k.IsUsed)
                    .OrderByDescending(k => k.CreatedAt)
                    .Take(Math.Abs(keyDifference))
                    .ToListAsync();
                _context.DealerKeys.RemoveRange(unusedKeys);
            }

            // Update wallet balance
            if (keyDifference != 0)
            {
                var balance = await _context.DealerKeyBalances
                    .FirstOrDefaultAsync(b => b.DealerId == transaction.DealerId);
                if (balance != null)
                {
                    balance.TotalKeysPurchased += keyDifference;
                    balance.AvailableKeys += keyDifference;
                    balance.UpdatedAt = DateTimeHelper.IndianNow;
                }
            }

            await _context.SaveChangesAsync();

            var updated = await _repository.GetByIdAsync(transaction.Id);
            return MapToDto(updated!);
        }

        public async Task DeleteAsync(int id)
        {
            var transaction = await _repository.GetByIdAsync(id);
            if (transaction == null)
                throw new KeyNotFoundException($"Key transaction with ID {id} not found.");

            await _repository.DeleteAsync(id);
        }

        public async Task<int> GetAvailableKeysAsync(int dealerId)
        {
            var balance = await _context.DealerKeyBalances
                .FirstOrDefaultAsync(b => b.DealerId == dealerId);
            return balance?.AvailableKeys ?? 0;
        }

        public async Task DeductKeysAsync(int dealerId, int dealerUserAssignmentId, decimal totalCost)
        {
            if (totalCost < 0)
                throw new InvalidOperationException("Total cost cannot be negative.");

            // For key deduction, we consume 1 key per assignment
            int keysNeeded = 1;

            // Read from wallet
            var balance = await _context.DealerKeyBalances
                .FirstOrDefaultAsync(b => b.DealerId == dealerId);

            int availableKeys = balance?.AvailableKeys ?? 0;

            if (keysNeeded > availableKeys)
                throw new InvalidOperationException($"Insufficient keys. Required: {keysNeeded}, Available: {availableKeys}. Please purchase more keys.");

            // Create usage record for history
            var usage = new KeyUsage
            {
                DealerId = dealerId,
                DealerUserAssignmentId = dealerUserAssignmentId,
                KeysUsed = keysNeeded,
                TotalCost = totalCost,
                PaymentMode = "Cash"
            };

            await _keyUsageRepository.AddAsync(usage);

            // Mark one unused key as consumed
            var unusedKey = await _context.DealerKeys
                .Where(k => k.DealerId == dealerId && !k.IsUsed)
                .OrderBy(k => k.CreatedAt)
                .FirstOrDefaultAsync();

            if (unusedKey != null)
            {
                unusedKey.IsUsed = true;
                unusedKey.UsedAt = DateTimeHelper.IndianNow;
                unusedKey.KeyUsageId = usage.Id;
            }

            // Update wallet balance
            balance!.TotalKeysUsed += keysNeeded;
            balance.AvailableKeys -= keysNeeded;
            balance.UpdatedAt = DateTimeHelper.IndianNow;

            await _context.SaveChangesAsync();
        }

        /// <summary>
        /// Gets the next available key number, then generates <paramref name="count"/> sequential codes.
        /// e.g. "IN-1000", "IN-1001", "IN-1002" ...
        /// </summary>
        private async Task<List<string>> GenerateKeyCodesAsync(int count)
        {
            const int startNumber = 1000;
            var lastKey = await _context.DealerKeys
                .Where(k => k.KeyCode.StartsWith("IN-"))
                .OrderByDescending(k => k.Id)
                .Select(k => k.KeyCode)
                .FirstOrDefaultAsync();

            int nextNumber = startNumber;
            if (lastKey != null && lastKey.StartsWith("IN-") && int.TryParse(lastKey.Substring(3), out int lastNumber))
            {
                nextNumber = lastNumber + 1;
            }

            var codes = new List<string>(count);
            for (int i = 0; i < count; i++)
            {
                codes.Add($"IN-{nextNumber + i}");
            }
            return codes;
        }

        private static KeyTransactionDto MapToDto(KeyTransaction transaction)
        {
            return new KeyTransactionDto
            {
                Id = transaction.Id,
                TransactionId = transaction.TransactionId,
                DealerId = transaction.DealerId,
                DealerCompanyName = transaction.Dealer?.DealerCompanyName ?? string.Empty,
                DistributorId = transaction.DistributorId,
                DistributorCompanyName = transaction.Distributor?.CompanyName ?? string.Empty,
                AmountPaid = transaction.AmountPaid,
                KeysPurchased = transaction.KeysPurchased,
                KeyType = transaction.KeyType ?? "Commercial",
                Notes = transaction.Notes,
                TransactionDate = transaction.TransactionDate,
                CreatedAt = transaction.CreatedAt,
                UpdatedAt = transaction.UpdatedAt,
                KeyCodes = transaction.DealerKeys?.Select(k => k.KeyCode).ToList() ?? new List<string>()
            };
        }

        public async Task<IEnumerable<KeyLedgerEntryDto>> GetDealerLedgerAsync(int dealerId)
        {
            var dealer = await _dealerRepository.GetByIdAsync(dealerId);
            if (dealer == null)
                throw new KeyNotFoundException($"Dealer with ID {dealerId} not found.");

            // Fetch all key purchases (top-ups)
            var transactions = await _repository.GetByDealerIdAsync(dealerId);

            // Load DealerKeys for each transaction
            var transactionIds = transactions.Select(t => t.Id).ToList();
            var transactionKeys = await _context.DealerKeys
                .Where(dk => transactionIds.Contains(dk.KeyTransactionId))
                .ToListAsync();
            var keysByTransaction = transactionKeys.GroupBy(dk => dk.KeyTransactionId)
                .ToDictionary(g => g.Key, g => g.Select(dk => dk.KeyCode).ToList());

            // Fetch all key usages (deductions) with DealerUserAssignment → User navigation
            var usages = await _context.KeyUsages
                .Include(ku => ku.DealerUserAssignment)
                    .ThenInclude(dua => dua!.User)
                .Where(ku => ku.DealerId == dealerId)
                .OrderByDescending(ku => ku.CreatedAt)
                .ToListAsync();

            // Load DealerKeys consumed by each usage
            var usageIds = usages.Select(u => u.Id).ToList();
            var consumedKeys = await _context.DealerKeys
                .Where(dk => dk.KeyUsageId != null && usageIds.Contains(dk.KeyUsageId.Value))
                .ToListAsync();
            var keysByUsage = consumedKeys.GroupBy(dk => dk.KeyUsageId!.Value)
                .ToDictionary(g => g.Key, g => g.Select(dk => dk.KeyCode).ToList());

            var ledgerEntries = new List<KeyLedgerEntryDto>();

            // Map top-ups
            foreach (var t in transactions)
            {
                ledgerEntries.Add(new KeyLedgerEntryDto
                {
                    Id = t.Id,
                    Type = "topup",
                    DateTime = t.TransactionDate,
                    Customer = "—",
                    ActivationId = t.TransactionId,
                    Amount = t.AmountPaid,
                    KeysDelta = t.KeysPurchased,
                    Status = "Completed",
                    Notes = t.Notes ?? "Key purchase from distributor",
                    KeyCodes = keysByTransaction.TryGetValue(t.Id, out var codes) ? codes : new List<string>()
                });
            }

            // Map deductions
            foreach (var u in usages)
            {
                var customerName = u.DealerUserAssignment?.User?.FullName
                    ?? u.DealerUserAssignment?.User?.Email
                    ?? "Customer";

                ledgerEntries.Add(new KeyLedgerEntryDto
                {
                    Id = u.Id,
                    Type = "deducted",
                    DateTime = u.CreatedAt,
                    Customer = customerName,
                    ActivationId = $"ACT-{u.DealerUserAssignmentId:D4}",
                    Amount = u.TotalCost,
                    KeysDelta = -u.KeysUsed,
                    Status = "Completed",
                    Notes = $"Cash activation — {u.KeysUsed} key(s) deducted",
                    KeyCodes = keysByUsage.TryGetValue(u.Id, out var ucodes) ? ucodes : new List<string>()
                });
            }

            // Sort chronologically descending and compute running balance
            ledgerEntries = ledgerEntries.OrderBy(e => e.DateTime).ToList();

            int runningBalance = 0;
            foreach (var entry in ledgerEntries)
            {
                runningBalance += entry.KeysDelta;
                entry.BalanceAfter = runningBalance;
            }

            // Return newest first
            ledgerEntries.Reverse();
            return ledgerEntries;
        }

        public async Task<IEnumerable<DistributorKeyLedgerEntryDto>> GetDistributorLedgerAsync(int distributorId)
        {
            // Get all transactions (key issuances) for this distributor
            var transactions = await _context.KeyTransactions
                .Include(t => t.Dealer)
                .Include(t => t.DealerKeys)
                .Where(t => t.DistributorId == distributorId)
                .OrderByDescending(t => t.TransactionDate)
                .ToListAsync();

            // Get dealer IDs under this distributor
            var dealerIds = transactions.Select(t => t.DealerId).Distinct().ToList();

            // Get all key usages (consumptions) for those dealers
            var usages = await _context.KeyUsages
                .Include(ku => ku.Dealer)
                .Include(ku => ku.DealerUserAssignment)
                    .ThenInclude(dua => dua!.User)
                .Where(ku => dealerIds.Contains(ku.DealerId))
                .OrderByDescending(ku => ku.CreatedAt)
                .ToListAsync();

            // Load DealerKeyBalance for each dealer to get their unique KeyId
            var dealerKeyBalances = await _context.DealerKeyBalances
                .Where(b => dealerIds.Contains(b.DealerId))
                .ToDictionaryAsync(b => b.DealerId, b => b.KeyId);

            var ledger = new List<DistributorKeyLedgerEntryDto>();

            // Map transactions as "Issued"
            foreach (var t in transactions)
            {
                // Use the dealer's unique KeyId from DealerKeyBalance
                var keyId = dealerKeyBalances.TryGetValue(t.DealerId, out var kid) ? kid : $"KEY-{t.DealerId}";
                ledger.Add(new DistributorKeyLedgerEntryDto
                {
                    Id = t.Id,
                    KeyLedgerId = keyId,
                    DateTime = t.TransactionDate,
                    Type = "Issued",
                    DealerName = t.Dealer?.DealerCompanyName ?? $"Dealer #{t.DealerId}",
                    DealerId = t.DealerId,
                    CustomerName = "—",
                    CustomerBusiness = "",
                    KeysIssued = t.KeysPurchased,
                    KeyCodes = t.DealerKeys?.Select(dk => dk.KeyCode).ToList() ?? new List<string>(),
                    KeyType = t.KeyType ?? "Commercial"
                });
            }

            // Load DealerKeys consumed by each usage (via KeyUsageId)
            var usageIds = usages.Select(u => u.Id).ToList();
            var consumedKeys = await _context.DealerKeys
                .Where(dk => dk.KeyUsageId != null && usageIds.Contains(dk.KeyUsageId.Value))
                .ToListAsync();
            var consumedKeysByUsage = consumedKeys.GroupBy(dk => dk.KeyUsageId!.Value)
                .ToDictionary(g => g.Key, g => g.Select(dk => dk.KeyCode).ToList());

            // Also build a lookup of consumed key types
            var consumedKeyTypeByUsage = consumedKeys.GroupBy(dk => dk.KeyUsageId!.Value)
                .ToDictionary(g => g.Key, g => g.First().KeyType ?? "Commercial");

            // Map usages as "Consumed"
            foreach (var u in usages)
            {
                var keyId = dealerKeyBalances.TryGetValue(u.DealerId, out var kid) ? kid : $"KEY-{u.DealerId}";
                var customerName = u.DealerUserAssignment?.User?.FullName
                    ?? u.DealerUserAssignment?.User?.Email
                    ?? "Customer";
                var customerBusiness = "";

                ledger.Add(new DistributorKeyLedgerEntryDto
                {
                    Id = u.Id,
                    KeyLedgerId = keyId,
                    DateTime = u.CreatedAt,
                    Type = "Consumed",
                    DealerName = u.Dealer?.DealerCompanyName ?? $"Dealer #{u.DealerId}",
                    DealerId = u.DealerId,
                    CustomerName = customerName,
                    CustomerBusiness = customerBusiness,
                    KeysIssued = -u.KeysUsed,
                    KeyCodes = consumedKeysByUsage.TryGetValue(u.Id, out var codes) ? codes : new List<string>(),
                    KeyType = consumedKeyTypeByUsage.TryGetValue(u.Id, out var kt) ? kt : "Commercial"
                });
            }

            // Sort by date descending
            ledger = ledger.OrderByDescending(e => e.DateTime).ToList();

            return ledger;
        }

        public async Task<IEnumerable<AvailableDealerKeyDto>> GetAvailableKeysByDealerAsync(int dealerId)
        {
            var keys = await _context.DealerKeys
                .Include(k => k.Plan)
                .Where(k => k.DealerId == dealerId && !k.IsUsed)
                .OrderBy(k => k.CreatedAt)
                .Select(k => new AvailableDealerKeyDto
                {
                    Id = k.Id,
                    KeyCode = k.KeyCode,
                    PlanId = k.PlanId,
                    PlanName = k.Plan != null ? k.Plan.PlanName : null,
                    CreatedAt = k.CreatedAt
                })
                .ToListAsync();

            return keys;
        }
    }
}
