using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.Invoice
{
    public enum DeleteInvoiceType
    {
        All,
        Sale,
        Purchase,
        LocalSale
    }

    public class BulkDeleteInvoiceDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        public DateTime FromDate { get; set; }

        [Required]
        public DateTime ToDate { get; set; }

        [Required]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public DeleteInvoiceType DeleteInvoiceType { get; set; }
    }

    public class BulkDeleteInvoiceResultDto
    {
        public bool Success { get; set; }
        public string Message { get; set; } = string.Empty;
        public DeletedCountsDto DeletedCounts { get; set; } = new();
        public List<string> Skipped { get; set; } = new();
    }

    public class DeletedCountsDto
    {
        public int Sale { get; set; }
        public int LocalSale { get; set; }
        public int Purchase { get; set; }
    }
}
