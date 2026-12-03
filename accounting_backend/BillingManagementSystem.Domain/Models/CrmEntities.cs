using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class CrmLead
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [Required]
        [MaxLength(200)]
        public string Name { get; set; } = string.Empty;

        [EmailAddress]
        [MaxLength(200)]
        public string? Email { get; set; }

        [Phone]
        [MaxLength(50)]
        public string? Phone { get; set; }

        [MaxLength(200)]
        public string? Company { get; set; }

        public int? LeadStageId { get; set; }

        [ForeignKey(nameof(LeadStageId))]
        public CrmLeadStage? LeadStage { get; set; }

        public int? PriorityId { get; set; }

        [ForeignKey(nameof(PriorityId))]
        public CrmLeadPriority? Priority { get; set; }

        public int? LeadStatusId { get; set; }

        public string? OwnerId { get; set; }

        [ForeignKey(nameof(OwnerId))]
        public ApplicationUser? Owner { get; set; }

        public string? Notes { get; set; }

        [MaxLength(50)]
        public string? WhatsAppNumber { get; set; }

        [MaxLength(50)]
        public string? CustomerType { get; set; }

        [MaxLength(300)]
        public string? Address { get; set; }

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(100)]
        public string? LeadSource { get; set; }

        [MaxLength(450)]
        public string? ReferredByUserId { get; set; }

        [ForeignKey(nameof(ReferredByUserId))]
        public ApplicationUser? ReferredByUser { get; set; }

        [MaxLength(300)]
        public string? Action { get; set; }

        public DateTime? ActionDate { get; set; }

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public bool IsActive { get; set; } = true;

        public bool IsConverted { get; set; } = false;

        public DateTime? ConvertedAt { get; set; }

        public int? ConvertedCustomerId { get; set; }

        public int? LinkedItemId { get; set; }

        [ForeignKey(nameof(LinkedItemId))]
        public Item? LinkedItem { get; set; }

        public int? CrmProductId { get; set; }

        [ForeignKey(nameof(CrmProductId))]
        public CrmProduct? CrmProduct { get; set; }
    }

    public class CrmLeadStage
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [Required]
        [MaxLength(200)]
        public string StageName { get; set; } = string.Empty;

        public int Order { get; set; }

        public bool IsActive { get; set; } = true;

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class CrmLeadPriority
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [Required]
        [MaxLength(100)]
        public string PriorityName { get; set; } = string.Empty;

        public int Order { get; set; }

        public bool IsActive { get; set; } = true;

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class CrmLeadStatus
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [Required]
        [MaxLength(100)]
        public string StatusName { get; set; } = string.Empty;

        public int Order { get; set; }

        public bool IsActive { get; set; } = true;

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class CrmLeadInteraction
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int LeadId { get; set; }

        [ForeignKey(nameof(LeadId))]
        public CrmLead? Lead { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        public CrmLeadInteractionType InteractionType { get; set; }

        public int? Duration { get; set; }

        public string? Notes { get; set; }

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public bool IsActive { get; set; } = true;
    }

    public class CrmTask
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int LeadId { get; set; }

        [ForeignKey(nameof(LeadId))]
        public CrmLead? Lead { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        public CrmTaskType TaskType { get; set; }

        [MaxLength(200)]
        public string? Title { get; set; }

        public string? Description { get; set; }

        public string? Notes { get; set; }

        public DateTime? ActionDate { get; set; }

        public TimeSpan? ActionTime { get; set; }

        public CrmTaskStatus Status { get; set; } = CrmTaskStatus.Pending;

        public string? AssignedToUserId { get; set; }

        [ForeignKey(nameof(AssignedToUserId))]
        public ApplicationUser? AssignedToUser { get; set; }

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public bool IsActive { get; set; } = true;
    }

    public class CrmProposal
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int LeadId { get; set; }

        [ForeignKey(nameof(LeadId))]
        public CrmLead? Lead { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [MaxLength(100)]
        public string? ProposalNumber { get; set; }

        [MaxLength(200)]
        public string? ProposalName { get; set; }

        [MaxLength(200)]
        public string? ProposalTitle { get; set; }

        public int? ProposalStageId { get; set; }

        [ForeignKey(nameof(ProposalStageId))]
        public CrmProposalStage? ProposalStage { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SubTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GrandTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? ExpectedAmount { get; set; }

        [MaxLength(100)]
        public string? Priority { get; set; }

        public DateTime? ExpectedClosingDate { get; set; }

        public string? Description { get; set; }

        public int RevisionNumber { get; set; } = 0;

        public int? ParentProposalId { get; set; }

        [ForeignKey(nameof(ParentProposalId))]
        public CrmProposal? ParentProposal { get; set; }

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public bool IsActive { get; set; } = true;

        public string? TermsAndConditions { get; set; }

        public ICollection<CrmProposalItem> Items { get; set; } = new List<CrmProposalItem>();
    }

    public class CrmProposalItem
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int ProposalId { get; set; }

        [ForeignKey(nameof(ProposalId))]
        public CrmProposal? Proposal { get; set; }

        public int StoreId { get; set; }

        [Required]
        public int ItemId { get; set; }

        [ForeignKey(nameof(ItemId))]
        public Item? Item { get; set; }

        public int? VariantId { get; set; }

        [MaxLength(300)]
        public string? ItemName { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Quantity { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Rate { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Amount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Mrp { get; set; }

        public string? Remarks { get; set; }
    }

    public class CrmProposalStage
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [Required]
        [MaxLength(200)]
        public string StageName { get; set; } = string.Empty;

        public int Order { get; set; }

        public bool IsActive { get; set; } = true;

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class CrmLeadAssignment
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int LeadId { get; set; }

        [ForeignKey(nameof(LeadId))]
        public CrmLead? Lead { get; set; }

        public string? AssignedToUserId { get; set; }

        [ForeignKey(nameof(AssignedToUserId))]
        public ApplicationUser? AssignedToUser { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [MaxLength(450)]
        public string? AssignedBy { get; set; }

        public DateTime AssignedAt { get; set; } = DateTimeHelper.IndianNow;

        public bool IsActive { get; set; } = true;

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class CrmProduct
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [Required]
        [MaxLength(300)]
        public string ProductName { get; set; } = string.Empty;

        public string? Description { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? Amount { get; set; }

        public int? CategoryId { get; set; }

        [ForeignKey(nameof(CategoryId))]
        public Category? Category { get; set; }

        public bool IsActive { get; set; } = true;

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class CrmProductCategory
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [Required]
        [MaxLength(200)]
        public string CategoryName { get; set; } = string.Empty;

        public int Order { get; set; }

        public bool IsActive { get; set; } = true;

        [MaxLength(450)]
        public string? CreatedBy { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public ICollection<CrmProduct> Products { get; set; } = new List<CrmProduct>();
    }

    public class CrmProposalSetting
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int StoreId { get; set; }

        [ForeignKey(nameof(StoreId))]
        public Store? Store { get; set; }

        [MaxLength(50)]
        public string? Prefix { get; set; }

        [MaxLength(50)]
        public string? Suffix { get; set; }

        // Company Info
        [MaxLength(200)]
        public string? CompanyName { get; set; }

        [MaxLength(500)]
        public string? CompanyAddress { get; set; }

        [MaxLength(100)]
        public string? CompanyPhone { get; set; }

        [MaxLength(200)]
        public string? CompanyEmail { get; set; }

        [MaxLength(500)]
        public string? CompanyLogoUrl { get; set; }

        // Bank Account Details
        [MaxLength(50)]
        public string? AccountNumber { get; set; }

        [MaxLength(200)]
        public string? AccountHolderName { get; set; }

        [MaxLength(100)]
        public string? BankName { get; set; }

        [MaxLength(100)]
        public string? BranchName { get; set; }

        [MaxLength(20)]
        public string? IfscCode { get; set; }

        // UPI / Google Pay
        [MaxLength(100)]
        public string? UpiId { get; set; }

        [MaxLength(200)]
        public string? UpiName { get; set; }

        // Payment Terms
        public string? PaymentTerms { get; set; }

        // General Terms & Conditions
        public string? TermsAndConditions { get; set; }

        // General Summary
        public string? GeneralSummary { get; set; }

        // Company Seal
        [MaxLength(500)]
        public string? CompanySealUrl { get; set; }

        [MaxLength(450)]
        public string? UpdatedBy { get; set; }

        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}

