using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class Module
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        [MaxLength(200)]
        public string ModuleName { get; set; } = string.Empty;

        public DateTime CreatedDate { get; set; } = DateTimeHelper.IndianNow;

        public DateTime UpdatedDate { get; set; } = DateTimeHelper.IndianNow;

        public bool IsActive { get; set; } = true;

        public string? CreatedBy { get; set; }

        public string? UpdatedBy { get; set; }
    }
}
