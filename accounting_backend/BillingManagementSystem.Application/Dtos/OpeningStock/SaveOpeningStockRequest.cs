using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.OpeningStock
{
    public class SaveOpeningStockRequest
    {
        public List<OpeningStockItemDto> Items { get; set; } = new();
        public DateTime OpeningDate { get; set; }
    }

    public class OpeningStockItemDto
    {
        public int ItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Cost { get; set; }
    }
}