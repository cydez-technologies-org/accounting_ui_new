using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.UserModule
{
    public class UserModuleDto
    {
        public int Id { get; set; }

        public string UserId { get; set; } = string.Empty;

        public int StoreId { get; set; }

        public int ModuleId { get; set; }

        public string ModuleName { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public DateTime AssignedDate { get; set; }
    }

    public class CreateUserModuleDto
    {
        [Required(ErrorMessage = "Module ID is required")]
        public int ModuleId { get; set; }
    }
}
