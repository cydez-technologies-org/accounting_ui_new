using BillingManagementSystem.Domain.Interfaces;

namespace BillingManagementSystem.Infrastructure.Services
{
    public class TenantService : ITenantService
    {
        private int? _storeId;
        private int? _branchId;
        private string? _userId;
        private int? _distributorId;
        private string? _countryCode;

        public int? GetCurrentStoreId() => _storeId;
        public void SetStoreId(int? storeId) => _storeId = storeId;

        public string? GetCountryCode() => _countryCode;
        public void SetCountryCode(string? countryCode) => _countryCode = countryCode;

        public int? GetCurrentBranchId() => _branchId;
        public void SetBranchId(int? branchId) => _branchId = branchId;

        public string? GetCurrentUserId() => _userId;
        public void SetUserId(string? userId) => _userId = userId;

        public int? GetCurrentDistributorId() => _distributorId;
        public void SetDistributorId(int? distributorId) => _distributorId = distributorId;

        public bool IsSuperAdminDomain { get; set; }
    }
}
