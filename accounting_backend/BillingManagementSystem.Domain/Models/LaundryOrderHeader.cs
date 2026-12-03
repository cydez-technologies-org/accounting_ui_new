using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class LaundryOrderHeader
    {
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }

        [MaxLength(20)]
        public string? ReferenceNo { get; set; }

        [MaxLength(200)]
        public string? CustomerName { get; set; }

        [MaxLength(20)]
        public string? CustomerPhone { get; set; }

        public DateTime? OrderDate { get; set; }
        public DateTime? ExpectedDeliveryDate { get; set; }

        [MaxLength(50)]
        public string? ServiceType { get; set; }

        [MaxLength(20)]
        public string Status { get; set; } = "collected";

        [Column(TypeName = "decimal(18,2)")]
        public decimal AdvancePaymentAmount { get; set; }

        [MaxLength(50)]
        public string? AdvancePaymentMethod { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal DiscountAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal BalanceDue { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal ExcessAmount { get; set; }

        [MaxLength(50)]
        public string? ExcessAmountVoucher { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal VoucherAmount { get; set; }

        [MaxLength(50)]
        public string? PaymentMethod { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Subtotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Tax { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal Total { get; set; }

        [MaxLength(10)]
        public string? TaxType { get; set; }

        [MaxLength(20)]
        public string SaleType { get; set; } = "laundry";

        [MaxLength(20)]
        public string? Invoice { get; set; }

        public string? CreatedByUserId { get; set; }
        public virtual ApplicationUser? CreatedByUser { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public virtual Customer? Customer { get; set; }
        public virtual Branch? Branch { get; set; }
        public virtual ICollection<LaundryOrderItem>? LaundryOrderItems { get; set; }
        public virtual ICollection<LaundryOrderPaymentDetail>? LaundryOrderPaymentDetails { get; set; }
    }
}
