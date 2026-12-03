using BillingManagementSystem.Domain.Enums;
using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.ServiceRegisterEntry
{
    // ─── Response DTOs ────────────────────────────────────────────────────────────

    public class ServiceRegisterEntryDto
    {
        public int EntryId { get; set; }
        public string ReferenceNumber { get; set; } = string.Empty;
        public int TemplateId { get; set; }
        public string TemplateName { get; set; } = string.Empty;
        public string Status { get; set; } = string.Empty;
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<ServiceRegisterEntryFieldDto> Entries { get; set; } = new();
        public List<ServiceRegisterEntryItemDto> Items { get; set; } = new();
        public decimal ItemsTotalAmount { get; set; }
        public decimal TotalAmount { get; set; }
        public bool InvoiceGenerated { get; set; }
        public string? InvoiceBillNo { get; set; }
        public string? InvoiceNumber { get; set; }
        public List<string> AcknowledgementSections { get; set; } = new();
        public List<string> TermsAndConditions { get; set; } = new();
    }

    public class ServiceRegisterEntrySummaryDto
    {
        public int EntryId { get; set; }
        public string ReferenceNumber { get; set; } = string.Empty;
        public int TemplateId { get; set; }
        public string TemplateName { get; set; } = string.Empty;
        public string? CustomerName { get; set; }
        public string? InvoiceNumber { get; set; }
        public string Status { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
        public decimal ItemsTotalAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class ServiceRegisterEntryFieldDto
    {
        public int FieldId { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public string? Value { get; set; }
        public string? ValueType { get; set; }
        public string? SectionName { get; set; }
    }

    public class ServiceRegisterEntryItemDto
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Amount { get; set; }
        public decimal Tax { get; set; }
        public List<string> SerialNumbers { get; set; } = new();
    }

    // ─── Request DTOs ─────────────────────────────────────────────────────────────

    public class CreateServiceRegisterEntryDto
    {
        [Required]
        public int TemplateId { get; set; }

        [Required]
        [MaxLength(150)]
        public required string TemplateName { get; set; }

        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }

        public List<CreateServiceRegisterEntryFieldDto> Entries { get; set; } = new();
        public List<CreateServiceRegisterEntryItemDto> Items { get; set; } = new();

        public decimal ItemsTotalAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class UpdateServiceRegisterEntryDto
    {
        [Required]
        [MaxLength(150)]
        public required string TemplateName { get; set; }

        public ServiceRegisterEntryStatus Status { get; set; } = ServiceRegisterEntryStatus.Pending;

        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }

        public List<CreateServiceRegisterEntryFieldDto> Entries { get; set; } = new();
        public List<CreateServiceRegisterEntryItemDto> Items { get; set; } = new();

        public decimal ItemsTotalAmount { get; set; }
        public decimal TotalAmount { get; set; }
    }

    public class CreateServiceRegisterEntryFieldDto
    {
        [Required]
        public int FieldId { get; set; }

        [Required]
        [MaxLength(150)]
        public required string FieldName { get; set; }

        public string? Value { get; set; }
    }

    public class CreateServiceRegisterEntryItemDto
    {
        [Required]
        public int ItemId { get; set; }

        [Required]
        [MaxLength(200)]
        public required string ItemName { get; set; }

        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Amount { get; set; }

        /// <summary>GST percentage for this item (e.g. 9 = 9%).</summary>
        public decimal Tax { get; set; } = 0m;

        public List<string> SerialNumbers { get; set; } = new();
    }

    public class PatchServiceRegisterEntryStatusDto
    {
        [Required]
        public required string Status { get; set; }
    }

    // ─── Generate Invoice ─────────────────────────────────────────────────────────

    public class GenerateInvoiceFromEntryDto
    {
        /// <summary>0 or null for walk-in customer.</summary>
        public int? CustomerId { get; set; }

        [Required]
        public int BranchId { get; set; }

        /// <summary>Cash | Card | UPI | Credit | Split Payment</summary>
        [Required]
        public required string PaymentMethod { get; set; }

        /// <summary>Required only when PaymentMethod is "Split Payment".</summary>
        public List<InvoicePaymentDetailDto>? PaymentDetails { get; set; }

        /// <summary>
        /// Optional per-item metadata while generating invoice.
        /// If omitted, generate-invoice behaves exactly as before.
        /// </summary>
        public List<GenerateInvoiceItemDto>? Items { get; set; }

        /// <summary>Inclusive | Exclusive | NoTax</summary>
        public string TaxType { get; set; } = "Inclusive";

        public DateTime? BillDate { get; set; }
    }

    public class GenerateInvoiceItemDto
    {
        [Required]
        public int ItemId { get; set; }

        public List<string>? SerialNumbers { get; set; }
    }

    public class InvoicePaymentDetailDto
    {
        [Required]
        public required string PaymentMethod { get; set; }
        public decimal Amount { get; set; }
    }
}
