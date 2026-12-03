using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Kot
{
    public class GenerateKotDto
    {
        public int? CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int? BranchId { get; set; }
        public int? OrderTypeId { get; set; }
        public List<string> TableNo { get; set; } = new();
        public required List<KotSaleItemDto> Items { get; set; }
        public decimal Subtotal { get; set; }
        public decimal Tax { get; set; }
        public decimal Total { get; set; }
        [JsonPropertyName("billDate")]
        public DateTime BillDates { get; set; }
        public string? KotNote { get; set; }
        public int? RoomId { get; set; }
    }
}