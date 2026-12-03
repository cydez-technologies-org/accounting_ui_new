using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Plan
{
    public class PlanDto
    {
        public int Id { get; set; }

        [Required(ErrorMessage = "Plan name is required")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Plan name must be between 3 and 100 characters")]
        public string PlanName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required")]
        [StringLength(500, MinimumLength = 10, ErrorMessage = "Description must be between 10 and 500 characters")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Sale rate is required")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Sale rate must be greater than 0")]
        public decimal SaleRate { get; set; }

        [Required(ErrorMessage = "Discount rate is required")]
        [Range(0, 100, ErrorMessage = "Discount rate must be between 0 and 100")]
        public decimal DiscountRate { get; set; }

        public int DurationInDays { get; set; }

        public string ProductType { get; set; } = "Product";

        public string PlanType { get; set; } = "Online"; // "Online" or "Offline"

        public List<string> Images { get; set; } = new();

        public DateTime CreatedDate { get; set; }

        public DateTime UpdatedDate { get; set; }

        public bool IsActive { get; set; }

        public string? CreatedBy { get; set; }

        public string? UpdatedBy { get; set; }

        public int? DistributorId { get; set; }

        public string PlanId => $"PLN-{Id:D3}";
    }

    public class CreatePlanDto
    {
        [Required(ErrorMessage = "Plan name is required")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Plan name must be between 3 and 100 characters")]
        public string PlanName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required")]
        [StringLength(500, MinimumLength = 10, ErrorMessage = "Description must be between 10 and 500 characters")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Sale rate is required")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Sale rate must be greater than 0")]
        public decimal SaleRate { get; set; }

        [Required(ErrorMessage = "Discount rate is required")]
        [Range(0, 100, ErrorMessage = "Discount rate must be between 0 and 100")]
        public decimal DiscountRate { get; set; }

        [Required(ErrorMessage = "Duration in days is required")]
        [Range(1, 3650, ErrorMessage = "Duration must be between 1 and 3650 days")]
        public int DurationInDays { get; set; } = 30;

        public string ProductType { get; set; } = "Retail";

        public string PlanType { get; set; } = "Online"; // "Online" or "Offline"

        public List<string>? Images { get; set; }
    }

    public class UpdatePlanDto
    {
        [Required(ErrorMessage = "Plan name is required")]
        [StringLength(100, MinimumLength = 3, ErrorMessage = "Plan name must be between 3 and 100 characters")]
        public string PlanName { get; set; } = string.Empty;

        [Required(ErrorMessage = "Description is required")]
        [StringLength(500, MinimumLength = 10, ErrorMessage = "Description must be between 10 and 500 characters")]
        public string Description { get; set; } = string.Empty;

        [Required(ErrorMessage = "Sale rate is required")]
        [Range(0.01, double.MaxValue, ErrorMessage = "Sale rate must be greater than 0")]
        public decimal SaleRate { get; set; }

        [Required(ErrorMessage = "Discount rate is required")]
        [Range(0, 100, ErrorMessage = "Discount rate must be between 0 and 100")]
        public decimal DiscountRate { get; set; }

        [Required(ErrorMessage = "Duration in days is required")]
        [Range(1, 3650, ErrorMessage = "Duration must be between 1 and 3650 days")]
        public int DurationInDays { get; set; } = 30;

        public string ProductType { get; set; } = "Retail";

        public string PlanType { get; set; } = "Online"; // "Online" or "Offline"

        public List<string>? Images { get; set; }
    }
}
