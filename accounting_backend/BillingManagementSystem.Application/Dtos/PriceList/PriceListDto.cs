using BillingManagementSystem.Domain.Enums;
using System.ComponentModel.DataAnnotations;
using System.Text.Json.Serialization;

namespace BillingManagementSystem.Application.Dtos.PriceList
{
    public class PriceListDto
    {
        public int Id { get; set; }
        public int BranchId { get; set; }
        public string PriceListName { get; set; } = string.Empty;
        public string AdjustmentType { get; set; } = string.Empty;
        public decimal AdjustmentValue { get; set; }
        public string PriceListType { get; set; } = string.Empty;
        public string BaseValue { get; set; } = string.Empty;
        public string BaseValueType { get; set; } = string.Empty;
        public DateTime CreatedAt { get; set; }
    }

    public class CreatePriceListDto
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        [MaxLength(100)]
        public string PriceListName { get; set; } = string.Empty;

        [Required]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public PriceListAdjustmentType AdjustmentType { get; set; }

        [Required]
        public decimal AdjustmentValue { get; set; }

        [Required]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public PriceListType PriceListType { get; set; }

        [Required]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public PriceListBaseValue BaseValue { get; set; }

        [Required]
        [JsonConverter(typeof(JsonStringEnumConverter))]
        public PriceListBaseValueType BaseValueType { get; set; }
    }

    public class PriceListNameDto
    {
        public int Id { get; set; }
        public string PriceListName { get; set; } = string.Empty;
    }
}
