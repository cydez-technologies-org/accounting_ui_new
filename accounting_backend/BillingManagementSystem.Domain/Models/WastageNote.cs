using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class DeliveryItemNote
    {
        [Key]
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }
        [Required]
        public string DINNumber { get; set; } = string.Empty;
        [Required]
        public DateTime Date { get; set; }
        public string? Reason { get; set; }
        public string? Reference { get; set; }
        public int? LedgerId { get; set; }
        public Ledger? Ledger { get; set; }
        public List<DeliveryItemNoteItem> Items { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class DeliveryItemNoteItem
    {
        [Key]
        public int Id { get; set; }
        [Required]
        public int DeliveryItemNoteId { get; set; }
        public DeliveryItemNote? DeliveryItemNote { get; set; }
        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }
        [Required]
        public decimal WastageQty { get; set; }
        public decimal CurrentStock { get; set; }

        // Variant support
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }
}
