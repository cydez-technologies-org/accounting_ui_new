using System.ComponentModel.DataAnnotations;
using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.ServiceRegisterTemplate
{
    // ─── Response DTOs ───────────────────────────────────────────────────────────

    public class ServiceRegisterTemplateDto
    {
        public int TemplateId { get; set; }
        public string TemplateName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ItemsHeader { get; set; }
        public bool IsActive { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<ServiceRegisterHeaderDto> Headers { get; set; } = new();
        public List<string> AcknowledgementSections { get; set; } = new();
        public List<string> TermsAndConditions { get; set; } = new();
    }

    public class ServiceRegisterTemplateSummaryDto
    {
        public int TemplateId { get; set; }
        public string TemplateName { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? ItemsHeader { get; set; }
        public bool IsActive { get; set; }
        public int HeaderCount { get; set; }
        public DateTime CreatedAt { get; set; }
    }

    public class ServiceRegisterHeaderDto
    {
        public int HeaderId { get; set; }
        public string HeaderName { get; set; } = string.Empty;
        public int DisplayOrder { get; set; }
        public List<ServiceRegisterFieldDto> Fields { get; set; } = new();
    }

    public class ServiceRegisterFieldDto
    {
        public int FieldId { get; set; }
        public string FieldName { get; set; } = string.Empty;
        public string ValueType { get; set; } = string.Empty;
        public bool IsRequired { get; set; }
        public int DisplayOrder { get; set; }
        public List<string> Options { get; set; } = new();
    }

    // ─── Create DTOs ─────────────────────────────────────────────────────────────

    public class CreateServiceRegisterTemplateDto
    {
        [Required]
        [MaxLength(150)]
        public required string TemplateName { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public string? ItemsHeader { get; set; }

        public List<CreateServiceRegisterHeaderDto> Headers { get; set; } = new();
        public List<string> AcknowledgementSections { get; set; } = new();
        public List<string> TermsAndConditions { get; set; } = new();
    }

    public class CreateServiceRegisterHeaderDto
    {
        [Required]
        [MaxLength(150)]
        public required string HeaderName { get; set; }

        public int DisplayOrder { get; set; } = 0;

        public List<CreateServiceRegisterFieldDto> Fields { get; set; } = new();
    }

    public class CreateServiceRegisterFieldDto
    {
        [Required]
        [MaxLength(150)]
        public required string FieldName { get; set; }

        public FieldValueType ValueType { get; set; } = FieldValueType.String;

        public bool IsRequired { get; set; } = false;

        public int DisplayOrder { get; set; } = 0;

        /// <summary>Options for Dropdown and RadioButton field types.</summary>
        public List<string> Options { get; set; } = new();
    }

    // ─── Update DTOs ─────────────────────────────────────────────────────────────

    public class UpdateServiceRegisterTemplateDto
    {
        [Required]
        [MaxLength(150)]
        public required string TemplateName { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        public string? ItemsHeader { get; set; }

        public bool IsActive { get; set; } = true;

        public List<CreateServiceRegisterHeaderDto> Headers { get; set; } = new();
        public List<string> AcknowledgementSections { get; set; } = new();
        public List<string> TermsAndConditions { get; set; } = new();
    }

    // ─── Form Submission DTO ─────────────────────────────────────────────────────

    public class ServiceRegisterSubmissionDto
    {
        [Required]
        public int TemplateId { get; set; }

        public List<ServiceRegisterFieldValueDto> Data { get; set; } = new();
    }

    public class ServiceRegisterFieldValueDto
    {
        [Required]
        public int FieldId { get; set; }

        public string? Value { get; set; }
    }
}
