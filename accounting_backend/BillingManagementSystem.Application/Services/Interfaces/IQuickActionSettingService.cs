using BillingManagementSystem.Application.Dtos.QuickAction;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IQuickActionSettingService
    {
        Task<QuickActionSettingDto> GetAsync();
        Task<QuickActionSettingDto> SaveAsync(QuickActionSettingDto dto);
    }
}
