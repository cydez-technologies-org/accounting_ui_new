using System;
using System.Collections.Generic;
using BillingManagementSystem.Domain.Enums;

namespace BillingManagementSystem.Application.Dtos.Pos
{
    public class SaleDetailsDto
    {
        public int Id { get; set; }
        public int? CustomerId { get; set; }
        public string CustomerName { get; set; }
        public string? CustomerPhone { get; set; }
        public int? VendorId { get; set; }
        public string? VendorName { get; set; }
        public string? VendorPhone { get; set; }
        public string BillNo { get; set; }
        public DateTime BillDates { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public string PaymentMethod { get; set; }
        public List<PaymentDetailResponseDto>? PaymentDetails { get; set; } // For split payments
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        public decimal Discount { get; set; } // Invoice discount amount
        public decimal CashDiscountAmount { get; set; } // Discount from invoiceDiscountPercent
        public decimal InvoiceDiscountAmount { get; set; } // Discount from invoiceItemsDiscountPercent
        public decimal InvoiceDiscountPercent { get; set; } // Invoice discount percentage
        public decimal InvoiceItemsDiscountPercent { get; set; } // Invoice items discount percentage
        public string? TaxType { get; set; }
        public decimal CgstAmount { get; set; }
        public decimal SgstAmount { get; set; }
        public decimal IgstAmount { get; set; }
        public decimal VatAmount { get; set; }
        public decimal CashGiven { get; set; }
        public decimal BalanceGiven { get; set; }
        public string? TotalInWords { get; set; }
        public InvoiceStatus Status { get; set; }
        public string? CreatedByUserId { get; set; }
        public string? CreatedByUserName { get; set; }
        public string? CreatedByUserEmail { get; set; }
        public string? StaffId { get; set; }
        public string? StaffName { get; set; }
        public decimal TotalSavings { get; set; } // Total savings (MRP - Selling Price) * Quantity

        // Optional transport/delivery details
        public string? TransportMode { get; set; }
        public string? VehicleNumber { get; set; }
        public string? DeliveryLocation { get; set; }
        public DateTime? DeliveryDate { get; set; }

        public decimal ServiceCharge { get; set; }

        // Selected ice production sub-racks for this sale
        public List<IceProductionRackItemDto>? IceProductionRack { get; set; }

        public List<SaleItemDetailsDto> Items { get; set; }

        // Store/Company Details
        public StoreDetailsDto? StoreDetails { get; set; }

        // Barcode data for invoice lookup (Bill Number encoded)
        public string? BarcodeData { get; set; }

        // QR Code data for UPI payment
        public string? QrCodeData { get; set; }
    }

    public class StoreDetailsDto
    {
        public string? StoreName { get; set; }
        public string? Logo { get; set; } // URL/Path to company logo
        public string? Address { get; set; }
        public string? City { get; set; }
        public string? Phone { get; set; }
        public string? Email { get; set; }
        public string? GSTIN { get; set; }
        public string? UpiId { get; set; } // For QR code generation
        public string? BankAccountNumber { get; set; }
    }

    public class SaleItemDetailsDto
    {
        public int ItemId { get; set; }
        public string ItemName { get; set; }
        public string? RegionalName { get; set; }
        public bool SalesInclusive { get; set; }
        public string? HSNCode { get; set; }
        public decimal Quantity { get; set; }
        public decimal ReturnedQuantity { get; set; }
        public decimal MRP { get; set; } // Maximum Retail Price
        public decimal Rate { get; set; } // Selling price
        public decimal SalesRate { get; set; } // Item master sales rate
        public decimal Savings { get; set; } // (MRP - Rate) * Quantity
        public decimal DiscountPercent { get; set; }
        public decimal TaxPercent { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }

        // ============================================
        // VARIANT SUPPORT
        // ============================================

        /// <summary>
        /// Variant ID if this sale was for a specific variant
        /// </summary>
        public int? VariantId { get; set; }

        /// <summary>
        /// Multiplier for qty variant calculation
        /// </summary>
        public decimal Multiplier { get; set; } = 1;

        /// <summary>
        /// Variant name for display (e.g., "2kg", "Red - M")
        /// </summary>
        public string? VariantName { get; set; }

        /// <summary>
        /// Serial numbers captured for this sale line.
        /// </summary>
        public List<string>? SerialNumbers { get; set; }

        /// <summary>
        /// Serial numbers still available in inventory for this item/variant.
        /// </summary>
        public List<string>? RemainingSerialNumbers { get; set; }

        public string? StaffId { get; set; }
        public string? StaffName { get; set; }
    }

    public class PaymentDetailResponseDto
    {
        public string PaymentMethod { get; set; }
        public decimal Amount { get; set; }
    }

    public class IceProductionRackItemDto
    {
        public int SubRackId { get; set; }
        public string SubRackName { get; set; } = string.Empty;
    }
}