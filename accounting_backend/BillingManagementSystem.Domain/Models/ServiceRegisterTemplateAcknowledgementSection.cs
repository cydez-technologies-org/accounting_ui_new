using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterTemplateAcknowledgementSection
    {
        [Key]
        public int Id { get; set; }

        public int TemplateId { get; set; }

        [Required]
        [MaxLength(150)]
        public required string SectionName { get; set; }

        public int DisplayOrder { get; set; }

        // Navigation
        public ServiceRegisterTemplate Template { get; set; } = null!;
    }
}
