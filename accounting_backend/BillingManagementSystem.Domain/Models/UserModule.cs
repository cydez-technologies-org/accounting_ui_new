using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class UserModule
    {
        [Key]
        [DatabaseGenerated(DatabaseGeneratedOption.Identity)]
        public int Id { get; set; }

        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required]
        public int StoreId { get; set; }

        [Required]
        public int ModuleId { get; set; }

        [Required]
        [MaxLength(200)]
        public string ModuleName { get; set; } = string.Empty;

        public bool IsActive { get; set; } = true;

        public DateTime AssignedDate { get; set; } = DateTimeHelper.IndianNow;
    }
}
