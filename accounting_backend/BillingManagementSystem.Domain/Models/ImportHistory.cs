using System.ComponentModel.DataAnnotations;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class ImportHistory
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        /// <summary>
        /// Comma-separated branch IDs that items were imported to
        /// </summary>
        [MaxLength(200)]
        public string BranchIds { get; set; } = "";

        public int TotalRows { get; set; }
        public int Imported { get; set; }
        public int Skipped { get; set; }
        public int Errors { get; set; }

        /// <summary>
        /// Source: "excel" or "json"
        /// </summary>
        [MaxLength(20)]
        public string Source { get; set; } = "json";

        /// <summary>
        /// Original file name (for Excel imports)
        /// </summary>
        [MaxLength(200)]
        public string? FileName { get; set; }

        public DateTime ImportedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
