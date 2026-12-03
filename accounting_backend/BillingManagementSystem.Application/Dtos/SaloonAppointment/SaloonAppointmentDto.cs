using System;
using System.Collections.Generic;

namespace BillingManagementSystem.Application.Dtos.SaloonAppointment
{
    public class SaloonAppointmentDto
    {
        public int Id { get; set; }
        public string? ReferenceNo { get; set; }
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int? BranchId { get; set; }
        public int? ChannelId { get; set; }
        public string? ChannelName { get; set; }
        public DateTime AppointmentDate { get; set; }
        public string? FromTime { get; set; }
        public decimal DurationHours { get; set; }
        public string? ToTime { get; set; }
        public decimal? AdvanceAmount { get; set; }
        public string? AdvanceAmountMethod { get; set; }
        public decimal? RemainingAmount { get; set; }
        public string? RemainingAmountMethod { get; set; }
        public decimal SubTotal { get; set; }
        public decimal TaxAmount { get; set; }
        public decimal GrandTotal { get; set; }
        public string? Remarks { get; set; }
        public string Status { get; set; } = "pending";
        public DateTime CreatedAt { get; set; }
        public List<SaloonAppointmentItemDto> Items { get; set; } = new();
    }

    public class SaloonAppointmentItemDto
    {
        public int Id { get; set; }
        public int ItemId { get; set; }
        public string? ItemName { get; set; }
        public decimal Quantity { get; set; }
        public decimal Rate { get; set; }
        public decimal Tax { get; set; }
        public decimal Amount { get; set; }
    }

    public class SaloonAppointmentResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public int SaloonAppointmentId { get; set; }
        public string? ReferenceNo { get; set; }
        public bool Conflict { get; set; }
    }
}
