using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Purchase
{
    public class UpdatePurchaseOrderDto
    {
        [Required]
        public int VendorId { get; set; }

        [Required]
        public DateTime OrderDate { get; set; }

        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal DiscountAmount { get; set; }
        public decimal GrandTotal { get; set; }

        [MaxLength(50)]
        public string? PaymentType { get; set; }

        [MaxLength(20)]
        public string? TaxType { get; set; }

        [MaxLength(500)]
        public string? Remarks { get; set; }

        [Required]
        [MinLength(1, ErrorMessage = "At least one order item is required")]
        public List<CreatePurchaseOrderItemDto> PurchaseOrderItems { get; set; } = new();
    }
}
