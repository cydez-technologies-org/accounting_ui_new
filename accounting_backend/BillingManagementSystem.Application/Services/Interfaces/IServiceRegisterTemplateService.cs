using BillingManagementSystem.Application.Dtos.ServiceRegisterTemplate;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IServiceRegisterTemplateService
    {
        Task<IEnumerable<ServiceRegisterTemplateSummaryDto>> GetAllAsync();
        Task<ServiceRegisterTemplateDto?> GetByIdAsync(int id);
        Task<ServiceRegisterTemplateDto> CreateAsync(CreateServiceRegisterTemplateDto dto);
        Task<bool> UpdateAsync(int id, UpdateServiceRegisterTemplateDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
