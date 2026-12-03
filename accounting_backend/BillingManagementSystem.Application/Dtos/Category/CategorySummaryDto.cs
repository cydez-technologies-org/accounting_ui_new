namespace BillingManagementSystem.Application.Dtos.Category
{
    /// <summary>
    /// Lightweight DTO for category list (without items) — used by POS category tabs
    /// </summary>
    public class CategorySummaryDto
    {
        public int Id { get; set; }
        public string CategoryCode { get; set; } = string.Empty;
        public string CategoryName { get; set; } = string.Empty;
        public int ItemCount { get; set; }
    }
}
