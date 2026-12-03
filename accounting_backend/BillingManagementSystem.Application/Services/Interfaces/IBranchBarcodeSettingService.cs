using BillingManagementSystem.Application.Dtos.BranchBarcodeSetting;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IBranchBarcodeSettingService
    {
        Task<BranchBarcodeSettingDto?> GetByBranchIdAsync(int branchId);
        Task<bool> UpdateAsync(int branchId, UpdateBranchBarcodeSettingDto dto);
    }
}
