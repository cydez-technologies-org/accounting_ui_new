using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Domain.Models
{
    public class Vendor
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }

        [Required]
        [MaxLength(50)]
        public required string VendorCode { get; set; }

        [Required]
        [MaxLength(200)]
        public required string VendorName { get; set; }

        [MaxLength(150)]
        public string? ContactPerson { get; set; }

        [Phone]
        [MaxLength(20)]
        public string? MobileNumber { get; set; }

        [EmailAddress]
        [MaxLength(150)]
        public string? Email { get; set; }
        [MaxLength(50)]
        public string? GstNumber { get; set; }

        [MaxLength(500)]
        public string? Address { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal OpeningBalance { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CurrentBalance { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal CreditLimit { get; set; }

        [MaxLength(200)]
        public string? BankName { get; set; }

        [MaxLength(100)]
        public string? AccountNumber { get; set; }

        [MaxLength(50)]
        public string? IfscCode { get; set; }

        [MaxLength(100)]
        public string? VendorType { get; set; }

        // Ledger linkage
        public int? LedgerId { get; set; }

        // Navigation property
        [ForeignKey("LedgerId")]
        public virtual Ledger? Ledger { get; set; }
    }
}

