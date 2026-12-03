using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Module
{
    public class ModuleDto
    {
        public int Id { get; set; }

        public string ModuleId => $"MOD-{Id:D3}";

        public string ModuleName { get; set; } = string.Empty;

        public bool IsActive { get; set; }

        public string? CreatedBy { get; set; }

        public string? UpdatedBy { get; set; }

        public DateTime CreatedDate { get; set; }

        public DateTime UpdatedDate { get; set; }
    }

    public class CreateModuleDto
    {
        [Required(ErrorMessage = "Module name is required")]
        [StringLength(200, MinimumLength = 3, ErrorMessage = "Module name must be between 3 and 200 characters")]
        public string ModuleName { get; set; } = string.Empty;
    }

    public class UpdateModuleDto
    {
        [Required(ErrorMessage = "Module name is required")]
        [StringLength(200, MinimumLength = 3, ErrorMessage = "Module name must be between 3 and 200 characters")]
        public string ModuleName { get; set; } = string.Empty;
    }
}
