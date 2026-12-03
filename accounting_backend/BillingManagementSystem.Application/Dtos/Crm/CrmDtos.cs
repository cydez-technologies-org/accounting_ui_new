using BillingManagementSystem.Domain.Enums;
using Microsoft.AspNetCore.Http;

namespace BillingManagementSystem.Application.Dtos.Crm
{
    public class CrmLeadDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? WhatsAppNumber { get; set; }
        public string? CustomerType { get; set; }
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? LeadSource { get; set; }
        public string? ReferredByUserId { get; set; }
        public string? ReferredByName { get; set; }
        public string? Action { get; set; }
        public DateTime? ActionDate { get; set; }
        public string? ActionTime { get; set; }
        public string? Company { get; set; }
        public int? LeadStageId { get; set; }
        public string? LeadStageName { get; set; }
        public int? PriorityId { get; set; }
        public string? PriorityName { get; set; }
        public int? LeadStatusId { get; set; }
        public string? LeadStatusName { get; set; }
        public string? OwnerId { get; set; }
        public string? OwnerName { get; set; }
        public string? Notes { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsActive { get; set; }
        public int PendingTasksCount { get; set; }
        public bool IsConverted { get; set; }
        public DateTime? ConvertedAt { get; set; }
        public int? ConvertedCustomerId { get; set; }
        public int? LinkedItemId { get; set; }
        public int? CrmProductId { get; set; }
        public string? ProductName { get; set; }
        public string? ProductDescription { get; set; }
        public decimal? ProductAmount { get; set; }
    }

    public class CrmLeadDetailDto : CrmLeadDto
    {
        public List<CrmLeadInteractionDto> Interactions { get; set; } = new();
        public List<CrmTaskDto> Tasks { get; set; } = new();
        public List<CrmProposalDto> Proposals { get; set; } = new();
    }

    public class CreateCrmLeadDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? WhatsAppNumber { get; set; }
        public string? CustomerType { get; set; }
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? LeadSource { get; set; }
        public string? ReferredByUserId { get; set; }
        public string? Action { get; set; }
        public DateTime? ActionDate { get; set; }
        public string? ActionTime { get; set; }
        public string? Company { get; set; }
        public int? LeadStageId { get; set; }
        public int? PriorityId { get; set; }
        public int? LeadStatusId { get; set; }
        public string? OwnerId { get; set; }
        public string? Notes { get; set; }
        public bool IsActive { get; set; } = true;
        public int? LinkedItemId { get; set; }
        public int? CrmProductId { get; set; }
    }

    public class UpdateCrmLeadDto
    {
        public string? Name { get; set; }
        public string? Email { get; set; }
        public string? Phone { get; set; }
        public string? WhatsAppNumber { get; set; }
        public string? CustomerType { get; set; }
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? LeadSource { get; set; }
        public string? ReferredByUserId { get; set; }
        public string? Action { get; set; }
        public DateTime? ActionDate { get; set; }
        public string? Company { get; set; }
        public int? LeadStageId { get; set; }
        public int? PriorityId { get; set; }
        public int? LeadStatusId { get; set; }
        public string? OwnerId { get; set; }
        public string? Notes { get; set; }
        public bool? IsActive { get; set; }
        public int? LinkedItemId { get; set; }
        public int? CrmProductId { get; set; }
    }

    public class ImportCrmLeadRowDto
    {
        public string Name { get; set; } = string.Empty;
        public string? Phone { get; set; }
        public string? WhatsAppNumber { get; set; }
        public string? Company { get; set; }
        public string? CustomerType { get; set; }
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? AssignedSalesExecutive { get; set; }
        public string? LeadSource { get; set; }
        public string? LeadStatus { get; set; }
        public string? NextFollowUpDate { get; set; }
        public string? Remarks { get; set; }
    }

    public class CrmLeadImportResultDto
    {
        public int Imported { get; set; }
        public int Skipped { get; set; }
        public List<string> Errors { get; set; } = new();
    }

    public class CrmLeadStageDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public string StageName { get; set; } = string.Empty;
        public int Order { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CreateCrmLeadStageDto
    {
        public int? StoreId { get; set; }
        public string StageName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public class UpdateCrmLeadStageDto
    {
        public string? StageName { get; set; }
        public bool? IsActive { get; set; }
    }

    public class CrmLeadPriorityDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public string PriorityName { get; set; } = string.Empty;
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CreateCrmLeadPriorityDto
    {
        public int? StoreId { get; set; }
        public string PriorityName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public class UpdateCrmLeadPriorityDto
    {
        public string? PriorityName { get; set; }
        public bool? IsActive { get; set; }
    }

    public class CrmLeadStatusDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public string StatusName { get; set; } = string.Empty;
        public int Order { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CreateCrmLeadStatusDto
    {
        public int? StoreId { get; set; }
        public string StatusName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public class UpdateCrmLeadStatusDto
    {
        public string? StatusName { get; set; }
        public bool? IsActive { get; set; }
    }

    public class CrmLeadInteractionDto
    {
        public int Id { get; set; }
        public int LeadId { get; set; }
        public string? LeadName { get; set; }
        public int StoreId { get; set; }
        public string InteractionType { get; set; } = string.Empty;
        public int? Duration { get; set; }
        public string? Notes { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsActive { get; set; }
    }

    public class CreateCrmLeadInteractionDto
    {
        public int? LeadId { get; set; }
        public int? StoreId { get; set; }
        public string InteractionType { get; set; } = string.Empty;
        public int? Duration { get; set; }
        public string? Notes { get; set; }
    }

    public class UpdateCrmLeadInteractionDto
    {
        public string? InteractionType { get; set; }
        public int? Duration { get; set; }
        public string? Notes { get; set; }
    }

    public class CrmTaskDto
    {
        public int Id { get; set; }
        public int LeadId { get; set; }
        public int StoreId { get; set; }
        public string TaskType { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? Notes { get; set; }
        public DateTime? ActionDate { get; set; }
        public string? ActionTime { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? AssignedToUserId { get; set; }
        public string? AssignedToUserName { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsActive { get; set; }
    }

    public class CreateCrmTaskDto
    {
        public int? LeadId { get; set; }
        public int? StoreId { get; set; }
        public string TaskType { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? Notes { get; set; }
        public DateTime? ActionDate { get; set; }
        public string? ActionTime { get; set; }
        public string Status { get; set; } = "Pending";
        public string? AssignedToUserId { get; set; }
    }

    public class UpdateCrmTaskDto
    {
        public string? TaskType { get; set; }
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? Notes { get; set; }
        public DateTime? ActionDate { get; set; }
        public string? ActionTime { get; set; }
        public string? Status { get; set; }
        public string? AssignedToUserId { get; set; }
    }

    // Completes a task and optionally schedules a follow-up task (NextAction = Rescheduled)
    public class CompleteCrmTaskDto
    {
        public string NextAction { get; set; } = string.Empty; // Rescheduled | Rejected
        public DateTime? NextActionDate { get; set; }
        public string? NextActionTaskType { get; set; } // Call, Meeting, OnSiteVisit, GoogleMeet, Other
        public string? NextActionTime { get; set; }
        public string? NextActionRemark { get; set; }
    }

    public class CompleteCrmTaskResultDto
    {
        public CrmTaskDto CompletedTask { get; set; } = null!;
        public CrmTaskDto? NextTask { get; set; }
        public CrmLeadInteractionDto? LoggedInteraction { get; set; }
    }

    public class CrmProposalDto
    {
        public int Id { get; set; }
        public int LeadId { get; set; }
        public string? LeadName { get; set; }
        public int StoreId { get; set; }
        public string? ProposalNumber { get; set; }
        public string? ProposalName { get; set; }
        public int? ProposalStageId { get; set; }
        public string? ProposalStageName { get; set; }
        public decimal? ExpectedAmount { get; set; }
        public DateTime? ExpectedClosingDate { get; set; }
        public string? Description { get; set; }
        public int RevisionNumber { get; set; }
        public int? ParentProposalId { get; set; }
        public bool IsRevision { get; set; }
        public bool IsRevised { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
        public bool IsActive { get; set; }
        public string? TermsAndConditions { get; set; }
        public List<CrmProposalItemDto> Items { get; set; } = new();
    }

    public class CrmProposalItemDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string? ItemName { get; set; }
        public int? VariantId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Mrp { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? Remarks { get; set; }
        public decimal SalesRate { get; set; }
        public string? ItemRemarks { get; set; }
    }

    public class CreateCrmProposalDto
    {
        public int? LeadId { get; set; }
        public int? StoreId { get; set; }
        public string? ProposalTitle { get; set; }
        public string? ProposalName { get; set; }
        public int? ProposalStageId { get; set; }
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal GrandTotal { get; set; }
        public decimal? ExpectedAmount { get; set; }
        public DateTime? ExpectedClosingDate { get; set; }
        public string? Description { get; set; }
        public string? TermsAndConditions { get; set; }
        public List<CreateCrmProposalItemDto> Items { get; set; } = new();
    }

    public class CreateCrmProposalItemDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public string? ItemName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Mrp { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
        public string? Remarks { get; set; }
    }

    public class UpdateCrmProposalDto
    {
        public string? ProposalName { get; set; }
        public int? ProposalStageId { get; set; }
        public decimal? ExpectedAmount { get; set; }
        public DateTime? ExpectedClosingDate { get; set; }
        public string? Description { get; set; }
        public string? TermsAndConditions { get; set; }
        public List<CreateCrmProposalItemDto>? Items { get; set; }
    }

    public class ReviseProposalDto
    {
        public string? ProposalName { get; set; }
        public int? ProposalStageId { get; set; }
        public decimal? ExpectedAmount { get; set; }
        public DateTime? ExpectedClosingDate { get; set; }
        public string? Description { get; set; }
        public string? TermsAndConditions { get; set; }
        public List<CreateCrmProposalItemDto>? Items { get; set; }
    }

    public class CrmProposalStageDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public string StageName { get; set; } = string.Empty;
        public int Order { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class CreateCrmProposalStageDto
    {
        public int? StoreId { get; set; }
        public string StageName { get; set; } = string.Empty;
        public bool IsActive { get; set; } = true;
    }

    public class UpdateCrmProposalStageDto
    {
        public string? StageName { get; set; }
        public bool? IsActive { get; set; }
    }

    public class CrmLeadAssignmentDto
    {
        public int Id { get; set; }
        public int LeadId { get; set; }
        public string? AssignedToUserId { get; set; }
        public string? AssignedToUserName { get; set; }
        public int StoreId { get; set; }
        public string? AssignedBy { get; set; }
        public DateTime AssignedAt { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class AssignCrmLeadDto
    {
        public int LeadId { get; set; }
        public string AssignedToUserId { get; set; } = string.Empty;
        public int? StoreId { get; set; }
    }

    public class CrmTaskNotificationItemDto
    {
        public int Id { get; set; }
        public int LeadId { get; set; }
        public string LeadName { get; set; } = string.Empty;
        public string TaskType { get; set; } = string.Empty;
        public string? Title { get; set; }
        public string? Description { get; set; }
        public string? Notes { get; set; }
        public DateTime? ActionDate { get; set; }
        public string? ActionTime { get; set; }
        public string Status { get; set; } = string.Empty;
        public string? AssignedToUserId { get; set; }
        public string? AssignedToUserName { get; set; }
        public bool IsMissed { get; set; }
    }

    public class CrmNotificationDto
    {
        public int TodayTasksCount { get; set; }
        public int MissedTasksCount { get; set; }
        public int TotalCount { get; set; }
        public List<CrmTaskNotificationItemDto> TodayTasks { get; set; } = new();
        public List<CrmTaskNotificationItemDto> MissedTasks { get; set; } = new();
    }

    public class CrmDashboardSummaryDto
    {
        public int TotalLeads { get; set; }
        public int CallsMade { get; set; }
        public int WhatsAppSent { get; set; }
        public int SmsSent { get; set; }
        public int EmailsSent { get; set; }
        public int ProposalsSent { get; set; }
        public int MeetingsCompleted { get; set; }
        public int TodayTasksCount { get; set; }
        public int MissedTasksCount { get; set; }
    }

    public class CrmDashboardUserDto
    {
        public string UserId { get; set; } = string.Empty;
        public int LeadsHeld { get; set; }
        public int CallsMade { get; set; }
        public int WhatsAppSent { get; set; }
        public int ProposalsSent { get; set; }
        public int MeetingsCompleted { get; set; }
        public int TodayTasksCount { get; set; }
        public int MissedTasksCount { get; set; }
    }

    public class CrmProductDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal? Amount { get; set; }
        public decimal? Mrp { get; set; }
        public decimal? Tax { get; set; }
        public int? CategoryId { get; set; }
        public string? CategoryName { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
        /// <summary>"crm" for CRM products, "pos" for POS items</summary>
        public string Source { get; set; } = "crm";
    }

    public class CreateCrmProductDto
    {
        public int? StoreId { get; set; }
        public string ProductName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal? Amount { get; set; }
        public int? CategoryId { get; set; }
    }

    public class UpdateCrmProductDto
    {
        public string? ProductName { get; set; }
        public string? Description { get; set; }
        public decimal? Amount { get; set; }
        public int? CategoryId { get; set; }
        public bool? IsActive { get; set; }
    }

    public class CrmProductCategoryDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int Order { get; set; }
        public int ProductCount { get; set; }
        public bool IsActive { get; set; }
        public string? CreatedBy { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class CreateCrmProductCategoryDto
    {
        public int? StoreId { get; set; }
        public string CategoryName { get; set; } = string.Empty;
        public int Order { get; set; }
    }

    public class UpdateCrmProductCategoryDto
    {
        public string? CategoryName { get; set; }
        public int? Order { get; set; }
        public bool? IsActive { get; set; }
    }

    public class CrmProductDropdownItemDto
    {
        public int Id { get; set; }
        public string Type { get; set; } = string.Empty; // "item" or "product"
        public string Name { get; set; } = string.Empty;
        public string? Description { get; set; }
        public decimal? Amount { get; set; }
    }

    public class CrmProposalSettingDto
    {
        public int Id { get; set; }
        public int StoreId { get; set; }
        public string? Prefix { get; set; }
        public string? Suffix { get; set; }
        // Company Info
        public string? CompanyName { get; set; }
        public string? CompanyAddress { get; set; }
        public string? CompanyPhone { get; set; }
        public string? CompanyEmail { get; set; }
        public string? CompanyLogoUrl { get; set; }
        // Bank Account
        public string? AccountNumber { get; set; }
        public string? AccountHolderName { get; set; }
        public string? BankName { get; set; }
        public string? BranchName { get; set; }
        public string? IfscCode { get; set; }
        // UPI
        public string? UpiId { get; set; }
        public string? UpiName { get; set; }
        // Terms
        public string? PaymentTerms { get; set; }
        public string? TermsAndConditions { get; set; }
        public string? GeneralSummary { get; set; }
        public string? CompanySealUrl { get; set; }
        public string? UpdatedBy { get; set; }
        public DateTime UpdatedAt { get; set; }
    }

    public class UpsertCrmProposalSettingDto
    {
        public string? Prefix { get; set; }
        public string? Suffix { get; set; }
        // Company Info
        public string? CompanyName { get; set; }
        public string? CompanyAddress { get; set; }
        public string? CompanyPhone { get; set; }
        public string? CompanyEmail { get; set; }
        public string? CompanyLogoUrl { get; set; }
        // Bank Account
        public string? AccountNumber { get; set; }
        public string? AccountHolderName { get; set; }
        public string? BankName { get; set; }
        public string? BranchName { get; set; }
        public string? IfscCode { get; set; }
        // UPI
        public string? UpiId { get; set; }
        public string? UpiName { get; set; }
        // Terms
        public string? PaymentTerms { get; set; }
        public string? TermsAndConditions { get; set; }
        public string? GeneralSummary { get; set; }
        public string? CompanySealUrl { get; set; }
        // File uploads
        public IFormFile? CompanyLogoFile { get; set; }
        public IFormFile? CompanySealFile { get; set; }
    }

    public class CrmSettingKeyDto
    {
        public int Id { get; set; }
        public string Name { get; set; } = string.Empty;
    }

    public class CrmActivityTypeDto
    {
        public string Key { get; set; } = string.Empty;
        public string Label { get; set; } = string.Empty;
    }

    public class CrmAllSettingsDto
    {
        public List<string> LeadStages { get; set; } = new();
        public List<string> Priorities { get; set; } = new();
        public List<string> Statuses { get; set; } = new();
        public List<string> ProposalStages { get; set; } = new();
        public List<string> CrmProducts { get; set; } = new();
        public object? ActivityLog { get; set; }
        public CrmProposalSettingDto? ProposalSetting { get; set; }
    }
}
