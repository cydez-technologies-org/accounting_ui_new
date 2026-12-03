using System.ComponentModel.DataAnnotations;
using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Domain.Models
{
    public class ServiceRegisterField
    {
        [Key]
        public int Id { get; set; }

        public int HeaderId { get; set; }

        [Required]
        [MaxLength(150)]
        public required string FieldName { get; set; }

        public FieldValueType ValueType { get; set; } = FieldValueType.String;

        public bool IsRequired { get; set; } = false;

        public int DisplayOrder { get; set; } = 0;

        // Navigation
        public ServiceRegisterHeader? Header { get; set; }
        public ICollection<ServiceRegisterFieldOption> Options { get; set; } = new List<ServiceRegisterFieldOption>();
    }
}
