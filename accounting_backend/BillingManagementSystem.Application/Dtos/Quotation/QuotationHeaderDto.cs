using System;
using System.Collections.Generic;
namespace BillingManagementSystem.Application.Dtos.Quotation
{
    public class QuotationHeaderDto
    {
        public int QuotationId { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerMobile { get; set; }
        public string? CustomerEmail { get; set; }
        public string? CustomerLocation { get; set; }
        public int? BranchId { get; set; }
        public string? BranchName { get; set; }
        public string QuotationNo { get; set; }
        public DateTime QuotationDate { get; set; }
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal GrandTotal { get; set; }
        public string Remarks { get; set; }
        public List<QuotationItemDto> Items { get; set; }

        // Optional transport/delivery details
        public string? TransportMode { get; set; }
        public string? VehicleNumber { get; set; }
        public string? DeliveryLocation { get; set; }
        public DateTime? DeliveryDate { get; set; }
        public DateTime CreatedDate { get; set; }
        public DateTime UpdatedAt { get; set; }
        public string? CreatedByUserId { get; set; }
        public string? CreatedByUserName { get; set; }
        public string? CreatedByUserEmail { get; set; }
        public string? UpdatedByUserId { get; set; }
        public string? UpdatedByUserName { get; set; }
        public string? UpdatedByUserEmail { get; set; }

        public bool OpticalMode { get; set; }

        // Conversion tracking
        public bool IsConvertedToSale { get; set; }
        public int? ConvertedSaleId { get; set; }
        public DateTime? ConvertedAt { get; set; }

        // Optical module fields
        public OpticalEyeDto? EyeRight { get; set; }
        public OpticalEyeDto? EyeLeft { get; set; }
        public decimal? ReadingAddition { get; set; }
        public decimal? TotalPd { get; set; }

        // Advance payment
        public decimal? AdvancePaymentAmount { get; set; }
        public string? AdvancePaymentMethod { get; set; }
        public List<AdvancePaymentDetailDto>? AdvancePaymentDetails { get; set; }
    }
}