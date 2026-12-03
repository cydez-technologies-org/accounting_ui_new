namespace BillingManagementSystem.Domain.Interfaces
{
    public interface ITenantService
    {
        int? GetCurrentStoreId();
        void SetStoreId(int? storeId);
        int? GetCurrentBranchId();
        void SetBranchId(int? branchId);
        string? GetCurrentUserId();
        void SetUserId(string? userId);

        /// <summary>ISO country code (e.g. "IN", "AE") of the current store. Used for timezone-aware timestamps.</summary>
        string? GetCountryCode();
        void SetCountryCode(string? countryCode);

        /// <summary>The distributor resolved from the request's Host header. Null for SuperAdmin domain.</summary>
        int? GetCurrentDistributorId();
        void SetDistributorId(int? distributorId);

        /// <summary>True when the request comes from the SuperAdmin domain.</summary>
        bool IsSuperAdminDomain { get; set; }
    }
}
