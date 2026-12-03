using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using BillingManagementSystem.Domain.Helpers;

namespace BillingManagementSystem.Domain.Models
{
    public class SaloonAppointmentHeader
    {
        [Key]
        public int Id { get; set; }

        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public int? CustomerId { get; set; }
        public int? ChannelId { get; set; }

        [MaxLength(20)]
        public string? ReferenceNo { get; set; }

        public DateTime AppointmentDate { get; set; }

        [MaxLength(10)]
        public string? FromTime { get; set; }

        [Column(TypeName = "decimal(5,2)")]
        public decimal DurationHours { get; set; }

        [MaxLength(10)]
        public string? ToTime { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? AdvanceAmount { get; set; }

        [MaxLength(50)]
        public string? AdvanceAmountMethod { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal? RemainingAmount { get; set; }

        [MaxLength(50)]
        public string? RemainingAmountMethod { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal SubTotal { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal TaxAmount { get; set; }

        [Column(TypeName = "decimal(18,2)")]
        public decimal GrandTotal { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        [MaxLength(20)]
        public string Status { get; set; } = "pending"; // "pending" or "completed"

        public string? CreatedByUserId { get; set; }
        public virtual ApplicationUser? CreatedByUser { get; set; }

        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;

        public virtual Customer? Customer { get; set; }
        public virtual Branch? Branch { get; set; }
        public virtual Channel? Channel { get; set; }
        public virtual ICollection<SaloonAppointmentItem>? SaloonAppointmentItems { get; set; }
    }
}
