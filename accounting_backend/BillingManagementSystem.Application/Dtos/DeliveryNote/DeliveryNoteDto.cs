using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.DeliveryNote
{
    public class CreateDeliveryNoteDto
    {
        public int CustomerId { get; set; }
        public int? BranchId { get; set; } // Required for admin, optional for branch users
        public DateTime Date { get; set; }
        public string Remarks { get; set; }
        public List<DeliveryNoteItemDto> Items { get; set; }
    }

    public class DeliveryNoteDto
    {
        public int Id { get; set; }
        public string DeliveryNoteID { get; set; }
        public int CustomerId { get; set; }
        public DateTime Date { get; set; }
        public string Remarks { get; set; }
        public List<DeliveryNoteItemDto> Items { get; set; }
    }

    public class DeliveryNoteResponseDto
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string CustomerName { get; set; }
        public string DeliveryNoteID { get; set; }
        public DateTime Date { get; set; }
        public string Remarks { get; set; }
        public List<DeliveryNoteItemResponseDto> Items { get; set; }
    }

    public class DeliveryNoteItemDto
    {
        public int ItemId { get; set; }
        public int Quantity { get; set; }
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
    }

    public class DeliveryNoteItemResponseDto
    {
        public int Id { get; set; }
        public int DeliveryNoteId { get; set; }
        public int ItemId { get; set; }
        public string ItemName { get; set; }
        public string ImageUrl { get; set; }
        public int Quantity { get; set; }
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
        public string? VariantName { get; set; }
    }
}