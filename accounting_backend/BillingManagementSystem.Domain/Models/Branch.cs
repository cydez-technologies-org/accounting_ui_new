using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Models
{
    public class Branch
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [MaxLength(100)]
        public string? AdminId { get; set; }

        [MaxLength(200)]
        public string? BranchName { get; set; }

        [MaxLength(50)]
        public string? BranchCode { get; set; }

        [MaxLength(50)]
        public string? BranchType { get; set; }

        [MaxLength(50)]
        public string? Status { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [MaxLength(100)]
        public string? City { get; set; }

        [MaxLength(100)]
        public string? State { get; set; }

        [MaxLength(10)]
        public string? Pincode { get; set; }

        /// <summary>
        /// Regional language code (e.g., en, hi, ml, ta)
        /// </summary>
        [MaxLength(10)]
        public string? RegionalLanguage { get; set; }

        /// <summary>
        /// Number of tables in this branch (for restaurant/dine-in). Defaults to 0.
        /// </summary>
        public int TableCount { get; set; } = 0;

        public DateTime CreatedAt { get; set; } = DateTime.Now;

        public DateTime UpdatedAt { get; set; } = DateTime.Now;

        [Timestamp]
        public byte[]? RowVersion { get; set; }
    }
}
