using System.ComponentModel.DataAnnotations;

namespace BillingManagementSystem.Application.Dtos.StockTransfer
{
    // --- Create ---
    public class CreateStockTransferDto
    {
        public int FromBranchId { get; set; }
        public int ToBranchId { get; set; }
        public string? Remarks { get; set; }
        public required List<CreateStockTransferItemDto> Items { get; set; }
    }

    public class CreateStockTransferItemDto
    {
        public int FromItemId { get; set; }
        public int? VariantId { get; set; }
        public decimal Quantity { get; set; }
    }

    // --- Response ---
    public class StockTransferResponseDto
    {
        public int Id { get; set; }
        public string? TransferNo { get; set; }
        public int FromBranchId { get; set; }
        public string? FromBranchName { get; set; }
        public int ToBranchId { get; set; }
        public string? ToBranchName { get; set; }
        public DateTime TransferDate { get; set; }
        public string? Remarks { get; set; }
        public string? CreatedByUserId { get; set; }
        public DateTime CreatedAt { get; set; }
        public List<StockTransferItemResponseDto> Items { get; set; } = new();
    }

    public class StockTransferItemResponseDto
    {
        public int Id { get; set; }
        public int FromItemId { get; set; }
        public int? ToItemId { get; set; }
        public string ItemName { get; set; } = string.Empty;
        public string? ItemCode { get; set; }
        public int? VariantId { get; set; }
        public string? VariantName { get; set; }
        public decimal Quantity { get; set; }
        public decimal CostRate { get; set; }
    }

    // --- List items for transfer (source branch items with stock) ---
    public class TransferItemDto
    {
        public int ItemId { get; set; }
        public string ItemCode { get; set; } = string.Empty;
        public string ItemName { get; set; } = string.Empty;
        public string? Barcode { get; set; }
        public string? CategoryName { get; set; }
        public decimal Stock { get; set; }
        public decimal PurchaseRate { get; set; }
        public string? Unit { get; set; }
        public List<TransferVariantDto>? Variants { get; set; }
    }

    public class TransferVariantDto
    {
        public int VariantId { get; set; }
        public string? Name { get; set; }
        public decimal Stock { get; set; }
        public decimal PurchaseRate { get; set; }
    }
}
