using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using BillingManagementSystem.Domain.Enums;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class SalesReturnHeader
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }

        [Required]
        [MaxLength(50)]
        public required string ReturnNumber { get; set; }

        [Required]
        public DateTime ReturnDate { get; set; }

        public int? CustomerId { get; set; }
        public Customer? Customer { get; set; }

        public int? InvoiceId { get; set; }
        public SalesHeader? Invoice { get; set; }

        [Required]
        public RefundMethod RefundMethod { get; set; } = RefundMethod.CashRefund;

        public decimal TotalAmount { get; set; }

        public decimal TaxableAmount { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal Discount { get; set; }
        public decimal RoundOff { get; set; }

        [MaxLength(10)]
        public string? TaxType { get; set; }

        public string? CreatedByUserId { get; set; }
        public virtual ApplicationUser? CreatedByUser { get; set; }
        public string? UpdatedByUserId { get; set; }
        public virtual ApplicationUser? UpdatedByUser { get; set; }

        public virtual ICollection<SalesReturnItem> Items { get; set; } = new List<SalesReturnItem>();

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }
}
