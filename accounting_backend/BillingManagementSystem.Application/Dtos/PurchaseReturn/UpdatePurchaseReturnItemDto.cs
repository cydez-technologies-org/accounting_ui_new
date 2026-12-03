using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.PurchaseReturn
{
    public class UpdatePurchaseReturnItemDto
    {
        [Required]
        [Range(0.01, double.MaxValue, ErrorMessage = "Quantity must be greater than 0")]
        public decimal Quantity { get; set; }

        /// <summary>
        /// Serial numbers being returned (optional, validated against purchase serial numbers)
        /// </summary>
        public List<string>? SerialNumbers { get; set; }

        [MaxLength(500)]
        public string? Reason { get; set; }
    }
}
