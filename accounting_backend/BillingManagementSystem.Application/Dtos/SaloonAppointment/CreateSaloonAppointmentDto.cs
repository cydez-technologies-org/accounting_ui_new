using System;
using System.Collections.Generic;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.SaloonAppointment
{
    public class CreateSaloonAppointmentDto
    {
        public int? CustomerId { get; set; }
        public int? BranchId { get; set; }
        public DateTime AppointmentDate { get; set; }
        public int? ChannelId { get; set; }
        public string? FromTime { get; set; }
        public decimal DurationHours { get; set; }

        [JsonPropertyName("aduvanceAmount")]
        public decimal? AdvanceAmount { get; set; }

        [JsonPropertyName("aduvanceAmountmethod")]
        public string? AdvanceAmountMethod { get; set; }

        public decimal? RemainingAmount { get; set; }
        public string? RemainingAmountMethod { get; set; }

        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal GrandTotal { get; set; }

        public string? Remarks { get; set; }
        public string? Status { get; set; } = "pending";

        public List<CreateSaloonAppointmentItemDto> Items { get; set; } = new();
    }

    public class CreateSaloonAppointmentItemDto
    {
        public int ItemId { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
    }
}
