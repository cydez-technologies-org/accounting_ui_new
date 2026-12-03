using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Domain.Models
{
    public class DeliveryNote
    {
        public int Id { get; set; }
        public int? StoreId { get; set; }
        public int? BranchId { get; set; }
        public string DeliveryNoteID { get; set; }
        public int CustomerId { get; set; }
        public DateTime Date { get; set; }
        public string Remarks { get; set; }
        public virtual Customer Customer { get; set; }
        public virtual ICollection<DeliveryNoteItem> Items { get; set; }
    }

    public class DeliveryNoteItem
    {
        public int Id { get; set; }
        public int DeliveryNoteId { get; set; }
        public int ItemId { get; set; }
        public int Quantity { get; set; }
        public int? VariantId { get; set; }
        public decimal Multiplier { get; set; } = 1;
        public virtual DeliveryNote DeliveryNote { get; set; }
        public virtual Item Item { get; set; }
    }
}