using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Item;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IItemService
    {
        Task<IEnumerable<ItemDto>> GetAllAsync();
        Task<PaginatedResult<ItemDto>> GetAllPagedAsync(int page, int pageSize, string? search = null, int? branchId = null, int? categoryId = null, int? itemClass = null);
        Task<ItemDto?> GetByIdAsync(int id);
        Task<IEnumerable<ItemDto>> GetByCategoryIdAsync(int categoryId);
        Task<IEnumerable<ItemDto>> GetByBranchIdAsync(int branchId);
        Task<ItemDto> CreateAsync(CreateItemDto dto);
        Task<bool> UpdateAsync(int id, UpdateItemDto dto);
        Task<bool> DeleteAsync(int id);
        Task DecreaseStockAsync(int itemId, decimal quantity, int? variantId = null, decimal multiplier = 1);
        Task IncreaseStockAsync(int itemId, decimal quantity, int? variantId = null, decimal multiplier = 1);
        Task<ItemStockMovementHistoryDto?> GetStockMovementHistoryAsync(int itemId, DateTime? fromDate = null, DateTime? toDate = null);

        // ============================================
        // VARIANT METHODS
        // ============================================

        /// <summary>
        /// Get all variants for an item
        /// </summary>
        Task<IEnumerable<ItemVariantDto>> GetVariantsAsync(int itemId);

        /// <summary>
        /// Add a variant to an item
        /// </summary>
        Task<ItemVariantDto> AddVariantAsync(CreateItemVariantDto dto);

        /// <summary>
        /// Update a variant
        /// </summary>
        Task<bool> UpdateVariantAsync(int variantId, UpdateItemVariantDto dto);

        /// <summary>
        /// Delete a variant
        /// </summary>
        Task<bool> DeleteVariantAsync(int variantId);

        /// <summary>
        /// Get item with variants by ID
        /// </summary>
        Task<ItemDto?> GetByIdWithVariantsAsync(int id);

        /// <summary>
        /// Decrease stock for variant sale (handles Qty vs Feature variants)
        /// </summary>
        Task DecreaseVariantStockAsync(int itemId, int? variantId, decimal quantity, decimal multiplier);

        /// <summary>
        /// Bulk import items from Excel file
        /// </summary>
        Task<BulkImportResultDto> BulkImportAsync(byte[] fileBytes, List<int> branchIds);

        /// <summary>
        /// Export items for selected branches using the bulk-import Excel format.
        /// </summary>
        Task<byte[]> ExportItemsAsync(List<int> branchIds, CancellationToken cancellationToken = default);

        /// <summary>
        /// Bulk import items from pre-mapped JSON (Flutter parses Excel client-side)
        /// </summary>
        Task<BulkImportResultDto> BulkImportMappedAsync(BulkImportMappedDto dto);

        /// <summary>
        /// Get import history for the current store
        /// </summary>
        Task<List<ImportHistoryDto>> GetImportHistoryAsync();
        Task<DeleteImportResultDto?> DeleteImportAsync(int importHistoryId);

        /// <summary>
        /// Bulk update sale rates for a list of items and their variants
        /// </summary>
        Task<List<BulkSaleRateResultDto>> BulkUpdateSaleRatesAsync(BulkUpdateSaleRateDto dto);
        Task<List<BulkLaundryRateResultDto>> BulkUpdateLaundryRatesAsync(BulkUpdateLaundryRateDto dto);

        /// <summary>
        /// Bulk adjust stock quantities (Set / Increase / Decrease) for items and variants
        /// </summary>
        Task<List<StockAdjustmentResultDto>> BulkAdjustStockAsync(BulkAdjustStockDto dto);

        /// <summary>
        /// Auto-assign missing barcodes for items in a branch.
        /// </summary>
        Task<AutoBarcodeSetupResultDto> AutoSetupBranchBarcodesAsync(int branchId);

        // ============================================
        // ADDITIONAL BARCODE METHODS
        // ============================================

        Task<List<AdditionalBarcodeDto>> GetAdditionalBarcodesAsync(int itemId);
        Task<AdditionalBarcodeDto> AddAdditionalBarcodeAsync(int itemId, CreateAdditionalBarcodeDto dto);
        Task<bool> UpdateAdditionalBarcodeAsync(int id, UpdateAdditionalBarcodeDto dto);
        Task<bool> DeleteAdditionalBarcodeAsync(int id);
    }
}
