using System.ComponentModel.DataAnnotations;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterTemplate
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [Required]
        [MaxLength(150)]
        public required string TemplateName { get; set; }

        [MaxLength(500)]
        public string? Description { get; set; }

        [MaxLength(500)]
        public string? ItemsHeader { get; set; }

        public bool IsActive { get; set; } = true;

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;

        // Navigation
        public ICollection<ServiceRegisterHeader> Headers { get; set; } = new List<ServiceRegisterHeader>();
        public ICollection<ServiceRegisterTemplateAcknowledgementSection> AcknowledgementSections { get; set; } = new List<ServiceRegisterTemplateAcknowledgementSection>();
        public ICollection<ServiceRegisterTemplateTerm> Terms { get; set; } = new List<ServiceRegisterTemplateTerm>();
    }
}
