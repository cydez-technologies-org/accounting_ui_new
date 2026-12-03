using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.Quotation
{
    public class UpdateQuotationDto
    {
        [Required]
        public int QuotationId { get; set; }
        public int? CustomerId { get; set; }
        public DateTime QuotationDate { get; set; }
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal GrandTotal { get; set; }
        public string Remarks { get; set; } = string.Empty;
        public List<CreateQuotationItemDto> Items { get; set; } = new List<CreateQuotationItemDto>();

        public bool OpticalMode { get; set; } = false;

        // Optional transport/delivery details
        public string? TransportMode { get; set; }
        public string? VehicleNumber { get; set; }
        public string? DeliveryLocation { get; set; }
        public DateTime? DeliveryDate { get; set; }

        // Optical module fields (only used when opticalModule is enabled)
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
