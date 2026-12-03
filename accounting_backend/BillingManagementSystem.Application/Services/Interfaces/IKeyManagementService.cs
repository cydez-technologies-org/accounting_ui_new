using BillingManagementSystem.Application.Dtos.KeyManagement;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IKeyManagementService
    {
        Task<IEnumerable<KeyTransactionDto>> GetAllAsync();
        Task<KeyTransactionDto?> GetByIdAsync(int id);
        Task<IEnumerable<KeyTransactionDto>> GetByDealerIdAsync(int dealerId);
        Task<IEnumerable<KeyTransactionDto>> GetByDistributorIdAsync(int distributorId);
        Task<DealerKeySummaryDto> GetDealerKeySummaryAsync(int dealerId);
        Task<DealerKeySummaryDto> GetDealerKeyBalanceAsync(int dealerId);
        Task<KeyTransactionDto> BuyKeysAsync(CreateKeyTransactionDto dto);
        Task<KeyTransactionDto> UpdateAsync(int id, UpdateKeyTransactionDto dto);
        Task DeleteAsync(int id);
        Task<int> GetAvailableKeysAsync(int dealerId);
        Task DeductKeysAsync(int dealerId, int dealerUserAssignmentId, decimal totalCost);
        Task<IEnumerable<KeyLedgerEntryDto>> GetDealerLedgerAsync(int dealerId);
        Task<IEnumerable<DistributorKeyLedgerEntryDto>> GetDistributorLedgerAsync(int distributorId);
        Task<IEnumerable<AvailableDealerKeyDto>> GetAvailableKeysByDealerAsync(int dealerId);
    }
}
