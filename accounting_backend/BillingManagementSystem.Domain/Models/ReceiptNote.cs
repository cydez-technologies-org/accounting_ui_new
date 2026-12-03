using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Domain.Models
{
    public class ReceiptNote
    {
        [Key]
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public Branch? Branch { get; set; }
        [Required]
        public string RNNumber { get; set; } = string.Empty;
        [Required]
        public DateTime Date { get; set; }
        public string? Reason { get; set; }
        public string? Reference { get; set; }
        public int? LedgerId { get; set; }
        public Ledger? Ledger { get; set; }
        public List<ReceiptNoteItem> Items { get; set; } = new();
        public DateTime CreatedAt { get; set; } = DateTimeHelper.IndianNow;
        public DateTime UpdatedAt { get; set; } = DateTimeHelper.IndianNow;
    }

    public class ReceiptNoteItem
    {
        [Key]
        public int Id { get; set; }
        [Required]
        public int ReceiptNoteId { get; set; }
        public ReceiptNote? ReceiptNote { get; set; }
        [Required]
        public int ItemId { get; set; }
        public Item? Item { get; set; }
        [Required]
        public decimal ReceiptQty { get; set; }
        public decimal CurrentStock { get; set; }
        
        // Variant support
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }
}