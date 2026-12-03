using BillingManagementSystem.Application.Dtos.Crm;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ICrmService
    {
        Task<object> GetLeadsAsync(int? storeId, int? stageId, int? priorityId, int? statusId, string? ownerId, string? search, DateTime? actionDateFrom, DateTime? actionDateTo, string? taskFilter, bool isAdmin, string? currentUserId, int page, int pageSize);
        Task<CrmLeadDto?> GetLeadByIdAsync(int id, int? storeId, bool isAdmin, string? currentUserId);
        Task<CrmLeadDto> CreateLeadAsync(CreateCrmLeadDto dto, int? storeId, string? userId);
        Task<CrmLeadDto?> UpdateLeadAsync(int id, UpdateCrmLeadDto dto, int? storeId, string? userId, bool isAdmin, string? currentUserId);
        Task<bool> DeleteLeadAsync(int id, int? storeId, string? userId, bool isAdmin, string? currentUserId);
        Task<CrmLeadDto?> CloseLeadAsync(int id, int? storeId, string? userId);
        Task<CrmLeadDto?> OpenLeadAsync(int id, int? storeId, string? userId);
        Task<bool> CanManageLeadAsync(int leadId, int? storeId, bool isAdmin, string? currentUserId);
        Task<(CrmLeadDto lead, int customerId)?> ConvertLeadToCustomerAsync(int id, int? storeId, string? userId);

        Task<List<CrmLeadStageDto>> GetLeadStagesAsync(int? storeId);
        Task<CrmLeadStageDto> CreateLeadStageAsync(CreateCrmLeadStageDto dto, int? storeId, string? userId);
        Task<CrmLeadStageDto?> UpdateLeadStageAsync(int id, UpdateCrmLeadStageDto dto, int? storeId, string? userId);
        Task<bool> DeleteLeadStageAsync(int id, int? storeId, string? userId);

        Task<List<CrmLeadPriorityDto>> GetLeadPrioritiesAsync(int? storeId);
        Task<CrmLeadPriorityDto> CreateLeadPriorityAsync(CreateCrmLeadPriorityDto dto, int? storeId, string? userId);
        Task<CrmLeadPriorityDto?> UpdateLeadPriorityAsync(int id, UpdateCrmLeadPriorityDto dto, int? storeId, string? userId);
        Task<bool> DeleteLeadPriorityAsync(int id, int? storeId, string? userId);

        Task<List<CrmLeadStatusDto>> GetLeadStatusesAsync(int? storeId);
        Task<CrmLeadStatusDto> CreateLeadStatusAsync(CreateCrmLeadStatusDto dto, int? storeId, string? userId);
        Task<CrmLeadStatusDto?> UpdateLeadStatusAsync(int id, UpdateCrmLeadStatusDto dto, int? storeId, string? userId);
        Task<bool> DeleteLeadStatusAsync(int id, int? storeId, string? userId);

        Task<object> GetLeadInteractionsAsync(int leadId, int? storeId, int page, int pageSize);
        Task<CrmLeadInteractionDto> CreateLeadInteractionAsync(CreateCrmLeadInteractionDto dto, int? storeId, string? userId);
        Task<CrmLeadInteractionDto?> UpdateLeadInteractionAsync(int id, UpdateCrmLeadInteractionDto dto, int? storeId, string? userId);

        Task<object> GetTasksAsync(int leadId, int? storeId, int page, int pageSize);
        Task<CrmTaskDto> CreateTaskAsync(CreateCrmTaskDto dto, int? storeId, string? userId);
        Task<CrmTaskDto?> UpdateTaskAsync(int id, UpdateCrmTaskDto dto, int? storeId, string? userId);
        Task<bool> DeleteTaskAsync(int id, int? storeId, string? userId);

        Task<CompleteCrmTaskResultDto?> CompleteTaskAsync(int id, CompleteCrmTaskDto dto, int? storeId, string? userId);

        Task<object> GetProposalsAsync(int leadId, int? storeId, int page, int pageSize);
        Task<CrmProposalDto> CreateProposalAsync(CreateCrmProposalDto dto, int? storeId, string? userId);
        Task<CrmProposalDto?> UpdateProposalAsync(int id, UpdateCrmProposalDto dto, int? storeId, string? userId);
        Task<bool> DeleteProposalAsync(int id, int? storeId, string? userId);
        Task<CrmProposalDto> ReviseProposalAsync(int id, ReviseProposalDto? dto, int? storeId, string? userId);

        Task<List<CrmProposalStageDto>> GetProposalStagesAsync(int? storeId);
        Task<CrmProposalStageDto> CreateProposalStageAsync(CreateCrmProposalStageDto dto, int? storeId, string? userId);
        Task<CrmProposalStageDto?> UpdateProposalStageAsync(int id, UpdateCrmProposalStageDto dto, int? storeId, string? userId);
        Task<bool> DeleteProposalStageAsync(int id, int? storeId, string? userId);

        Task<CrmLeadAssignmentDto> AssignLeadAsync(AssignCrmLeadDto dto, int? storeId, string? userId);
        Task<List<CrmLeadAssignmentDto>> GetLeadAssignmentsAsync(int leadId, int? storeId);

        Task<CrmDashboardSummaryDto> GetDashboardSummaryAsync(int? storeId);
        Task<CrmDashboardUserDto> GetUserDashboardAsync(string userId, int? storeId, bool isAdmin = false);
        Task<CrmNotificationDto> GetNotificationsAsync(int? storeId, bool isAdmin, string? userId);
        Task<int> GetNotificationsCountAsync(int? storeId, bool isAdmin, string? userId);
        Task<CrmLeadImportResultDto> ImportLeadsAsync(Stream fileStream, int? storeId, string? userId);

        Task<object> GetUserTaskDetailAsync(string userId, int? storeId, string filter, int page, int pageSize, bool isAdmin = false);
        Task<object> GetUserInteractionDetailAsync(string userId, int? storeId, string? type, int page, int pageSize);
        Task<object> GetUserProposalDetailAsync(string userId, int? storeId, int page, int pageSize);
        Task<object> GetUserLeadDetailAsync(string userId, int? storeId, bool isAdmin, int page, int pageSize);

        Task<object> GetCrmProductsAsync(int? storeId, string? search, int page, int pageSize);
        Task<CrmProductDto> CreateCrmProductAsync(CreateCrmProductDto dto, int? storeId, string? userId);
        Task<CrmProductDto?> UpdateCrmProductAsync(int id, UpdateCrmProductDto dto, int? storeId, string? userId);
        Task<object> GetProductDropdownAsync(int? storeId, string? search, int page, int pageSize);
        Task<int> BackfillCrmProductCategoriesAsync(int? storeId);

        Task<List<CrmProductCategoryDto>> GetCrmProductCategoriesAsync(int? storeId);
        Task<CrmProductCategoryDto> CreateCrmProductCategoryAsync(CreateCrmProductCategoryDto dto, int? storeId, string? userId);
        Task<CrmProductCategoryDto?> UpdateCrmProductCategoryAsync(int id, UpdateCrmProductCategoryDto dto, int? storeId, string? userId);
        Task<bool> DeleteCrmProductCategoryAsync(int id, int? storeId);
        Task<object> GetProductsByCategoryAsync(int categoryId, int? storeId, int? branchId, string? search, int page, int pageSize);

        Task<CrmProposalSettingDto?> GetProposalSettingAsync(int? storeId);
        Task<CrmProposalSettingDto> UpsertProposalSettingAsync(UpsertCrmProposalSettingDto dto, int? storeId, string? userId);

        Task<CrmAllSettingsDto> GetAllSettingsAsync(int? storeId);
    }
}
