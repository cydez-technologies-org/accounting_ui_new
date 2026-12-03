using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.Item
{
    public class ItemStockMovementHistoryDto
    {
        public int ItemId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public decimal CurrentStock { get; set; }
        public List<StockMovementEntryDto> Movements { get; set; } = new();
    }

    public class StockMovementEntryDto
    {
        /// <summary>
        /// Type of movement: Purchase, PurchaseReturn, Sales, SalesReturn, OpeningStock, etc.
        /// </summary>
        public string MovementType { get; set; } = string.Empty;

        /// <summary>
        /// Reference document number (Invoice number, Return number, etc.)
        /// </summary>
        public string ReferenceNumber { get; set; } = string.Empty;

        /// <summary>
        /// Reference ID (PurchaseId, PurchaseReturnId, etc.)
        /// </summary>
        public int ReferenceId { get; set; }

        /// <summary>
        /// Quantity changed (positive for inflow, negative for outflow)
        /// </summary>
        public decimal QuantityMoved { get; set; }

        /// <summary>
        /// Stock quantity after this movement
        /// </summary>
        public decimal StockAfterMovement { get; set; }

        /// <summary>
        /// Unit price/rate
        /// </summary>
        public decimal Rate { get; set; }

        /// <summary>
        /// Tax percentage
        /// </summary>
        public decimal TaxPercent { get; set; }

        /// <summary>
        /// Tax amount
        /// </summary>
        public decimal TaxAmount { get; set; }

        /// <summary>
        /// Total amount (Quantity * Rate) + Tax
        /// </summary>
        public decimal TotalAmount { get; set; }

        /// <summary>
        /// Date of movement
        /// </summary>
        public DateTime MovementDate { get; set; }

        /// <summary>
        /// Related party (Vendor for purchase, Customer for sales)
        /// </summary>
        public string PartyName { get; set; } = string.Empty;

        /// <summary>
        /// Remarks/Reason
        /// </summary>
        public string? Remarks { get; set; }
    }
}
