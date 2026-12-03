using BillingManagementSystem.Application.Dtos.OpeningStock;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services.OpeningStock
{
    public class OpeningStockService : IOpeningStockService
    {
        private readonly ApplicationDbContext _context;

        public OpeningStockService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<OpeningStockDto>> GetOpeningStockListAsync(int? storeId, int? branchId)
        {
            var result = new List<OpeningStockDto>();

            // Get all items with their variants
            var items = await _context.Items
                .Include(i => i.Variants)
                .Where(i => (storeId == null || i.StoreId == storeId) &&
                           (branchId == null || i.BranchId == branchId))
                .ToListAsync();

            // Get existing opening stock records
            var openingStocks = await _context.OpeningStocks
                .Where(o => (storeId == null || o.StoreId == storeId) &&
                           (branchId == null || o.BranchId == branchId))
                .ToListAsync();

            foreach (var item in items)
            {
                if (item.VariantType == VariantType.Feature && item.Variants?.Any() == true)
                {
                    // Feature variants have separate stock - create entry for each variant
                    foreach (var variant in item.Variants.Where(v => v.IsActive))
                    {
                        var existingStock = openingStocks.FirstOrDefault(o => 
                            o.ItemId == item.Id && o.VariantId == variant.Id);

                        result.Add(new OpeningStockDto
                        {
                            ItemId = item.Id,
                            ItemName = $"{item.ItemName} - {variant.Name}",
                            VariantId = variant.Id,
                            VariantName = variant.Name,
                            VariantType = VariantType.Feature,
                            Quantity = existingStock?.Quantity ?? variant.Stock,
                            Cost = existingStock?.Cost ?? (variant.PurchaseRate ?? item.PurchaseRate),
                            IsLocked = existingStock?.IsLocked ?? false
                        });
                    }
                }
                else
                {
                    // Qty variants or no variants - single stock at item level
                    var existingStock = openingStocks.FirstOrDefault(o => 
                        o.ItemId == item.Id && o.VariantId == null);

                    result.Add(new OpeningStockDto
                    {
                        ItemId = item.Id,
                        ItemName = item.ItemName,
                        VariantId = null,
                        VariantName = null,
                        VariantType = item.VariantType,
                        Quantity = existingStock?.Quantity ?? item.Stock,
                        Cost = existingStock?.Cost ?? item.PurchaseRate,
                        IsLocked = existingStock?.IsLocked ?? false
                    });
                }
            }

            return result.OrderBy(r => r.ItemName).ToList();
        }

        public async Task ImportOpeningStockAsync(byte[] fileBytes, string fileName, int? storeId, int? branchId)
        {
            using var stream = new MemoryStream(fileBytes);
            using var workbook = new XLWorkbook(stream);
            var worksheet = workbook.Worksheet(1);

            // Expected columns: ItemCode, VariantName (optional), Quantity, Cost
            var rows = worksheet.RowsUsed().Skip(1); // Skip header row

            // Get column indices (case-insensitive)
            var headerRow = worksheet.Row(1);
            int? itemCodeCol = null, variantNameCol = null, quantityCol = null, costCol = null;

            foreach (var cell in headerRow.CellsUsed())
            {
                var header = cell.GetString().Trim().ToLowerInvariant();
                switch (header)
                {
                    case "itemcode":
                    case "item code":
                    case "code":
                        itemCodeCol = cell.Address.ColumnNumber;
                        break;
                    case "variantname":
                    case "variant name":
                    case "variant":
                        variantNameCol = cell.Address.ColumnNumber;
                        break;
                    case "quantity":
                    case "qty":
                    case "stock":
                        quantityCol = cell.Address.ColumnNumber;
                        break;
                    case "cost":
                    case "rate":
                    case "purchaserate":
                    case "purchase rate":
                        costCol = cell.Address.ColumnNumber;
                        break;
                }
            }

            if (!itemCodeCol.HasValue || !quantityCol.HasValue || !costCol.HasValue)
            {
                throw new InvalidOperationException("Excel file must have columns: ItemCode (or Code), Quantity (or Qty/Stock), and Cost (or Rate/PurchaseRate). Optional: VariantName (or Variant)");
            }

            // Get all items with their variants for lookup
            var items = await _context.Items
                .Include(i => i.Variants)
                .Where(i => (storeId == null || i.StoreId == storeId) &&
                           (branchId == null || i.BranchId == branchId))
                .ToListAsync();

            var importItems = new List<OpeningStockItemDto>();
            var errors = new List<string>();
            int rowNumber = 1;

            foreach (var row in rows)
            {
                rowNumber++;
                var itemCode = row.Cell(itemCodeCol.Value).GetString()?.Trim();
                var variantName = variantNameCol.HasValue ? row.Cell(variantNameCol.Value).GetString()?.Trim() : null;
                var quantityStr = row.Cell(quantityCol.Value).GetString()?.Trim();
                var costStr = row.Cell(costCol.Value).GetString()?.Trim();

                // Skip empty rows
                if (string.IsNullOrWhiteSpace(itemCode))
                    continue;

                // Parse numeric values
                if (!decimal.TryParse(quantityStr, out var quantity))
                {
                    errors.Add($"Row {rowNumber}: Invalid quantity '{quantityStr}' for item '{itemCode}'");
                    continue;
                }

                if (!decimal.TryParse(costStr, out var cost))
                {
                    errors.Add($"Row {rowNumber}: Invalid cost '{costStr}' for item '{itemCode}'");
                    continue;
                }

                // Find the item
                var item = items.FirstOrDefault(i => 
                    i.ItemCode?.Equals(itemCode, StringComparison.OrdinalIgnoreCase) == true);

                if (item == null)
                {
                    errors.Add($"Row {rowNumber}: Item with code '{itemCode}' not found");
                    continue;
                }

                int? variantId = null;

                // Handle variant lookup
                if (!string.IsNullOrWhiteSpace(variantName))
                {
                    if (item.VariantType != VariantType.Feature)
                    {
                        errors.Add($"Row {rowNumber}: Item '{itemCode}' does not have Feature variants, but VariantName '{variantName}' was specified");
                        continue;
                    }

                    var variant = item.Variants?.FirstOrDefault(v => 
                        v.Name?.Equals(variantName, StringComparison.OrdinalIgnoreCase) == true && v.IsActive);

                    if (variant == null)
                    {
                        errors.Add($"Row {rowNumber}: Variant '{variantName}' not found for item '{itemCode}'");
                        continue;
                    }

                    variantId = variant.Id;
                }
                else if (item.VariantType == VariantType.Feature && item.Variants?.Any(v => v.IsActive) == true)
                {
                    errors.Add($"Row {rowNumber}: Item '{itemCode}' has Feature variants. VariantName is required");
                    continue;
                }

                importItems.Add(new OpeningStockItemDto
                {
                    ItemId = item.Id,
                    VariantId = variantId,
                    Quantity = quantity,
                    Cost = cost
                });
            }

            if (errors.Any())
            {
                throw new InvalidOperationException($"Import errors:\n{string.Join("\n", errors)}");
            }

            if (!importItems.Any())
            {
                throw new InvalidOperationException("No valid items found in the Excel file");
            }

            // Save the opening stock
            await SaveOpeningStockAsync(new SaveOpeningStockRequest
            {
                OpeningDate = DateTimeHelper.IndianNow.Date,
                Items = importItems
            }, storeId, branchId);
        }

        public async Task SaveOpeningStockAsync(SaveOpeningStockRequest request, int? storeId, int? branchId)
        {
            foreach (var item in request.Items)
            {
                // Check if opening stock already exists
                var existing = await _context.OpeningStocks
                    .FirstOrDefaultAsync(o => o.ItemId == item.ItemId && 
                                             o.VariantId == item.VariantId &&
                                             (storeId == null || o.StoreId == storeId) &&
                                             (branchId == null || o.BranchId == branchId));

                if (existing != null)
                {
                    // Update existing
                    existing.Quantity = item.Quantity;
                    existing.Cost = item.Cost;
                    existing.OpeningDate = request.OpeningDate;
                    existing.IsLocked = true;
                }
                else
                {
                    // Create new
                    _context.OpeningStocks.Add(new Domain.Models.OpeningStock
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        ItemId = item.ItemId,
                        VariantId = item.VariantId,
                        Quantity = item.Quantity,
                        Cost = item.Cost,
                        OpeningDate = request.OpeningDate,
                        IsLocked = true
                    });
                }

                // Update stock on item or variant
                if (item.VariantId.HasValue)
                {
                    var variant = await _context.ItemVariants.FindAsync(item.VariantId.Value);
                    if (variant != null)
                    {
                        variant.Stock = item.Quantity;
                    }
                }
                else
                {
                    var dbItem = await _context.Items.FindAsync(item.ItemId);
                    if (dbItem != null)
                    {
                        dbItem.Stock = item.Quantity;
                    }
                }
            }

            await _context.SaveChangesAsync();
        }

        public async Task<bool> GetOpeningStockStatusAsync(int? storeId, int? branchId)
        {
            // Check if any opening stock is locked for this store/branch
            return await _context.OpeningStocks
                .AnyAsync(o => o.IsLocked &&
                              (storeId == null || o.StoreId == storeId) &&
                              (branchId == null || o.BranchId == branchId));
        }

        public async Task AdjustOpeningStockAsync(SaveOpeningStockRequest request, int? storeId, int? branchId)
        {
            foreach (var item in request.Items)
            {
                var existing = await _context.OpeningStocks
                    .FirstOrDefaultAsync(o => o.ItemId == item.ItemId && 
                                             o.VariantId == item.VariantId &&
                                             (storeId == null || o.StoreId == storeId) &&
                                             (branchId == null || o.BranchId == branchId));

                if (existing != null)
                {
                    existing.Quantity = item.Quantity;
                    existing.Cost = item.Cost;
                    existing.OpeningDate = request.OpeningDate;
                }
                else
                {
                    _context.OpeningStocks.Add(new Domain.Models.OpeningStock
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        ItemId = item.ItemId,
                        VariantId = item.VariantId,
                        Quantity = item.Quantity,
                        Cost = item.Cost,
                        OpeningDate = request.OpeningDate,
                        IsLocked = true
                    });
                }

                // Update stock on item or variant
                if (item.VariantId.HasValue)
                {
                    var variant = await _context.ItemVariants.FindAsync(item.VariantId.Value);
                    if (variant != null)
                    {
                        variant.Stock = item.Quantity;
                    }
                }
                else
                {
                    var dbItem = await _context.Items.FindAsync(item.ItemId);
                    if (dbItem != null)
                    {
                        dbItem.Stock = item.Quantity;
                    }
                }
            }

            await _context.SaveChangesAsync();
        }

        public async Task<byte[]> ExportTemplateAsync(int? storeId, int? branchId)
        {
            // Get all items with their variants
            var items = await _context.Items
                .Include(i => i.Variants)
                .Where(i => (storeId == null || i.StoreId == storeId) &&
                           (branchId == null || i.BranchId == branchId))
                .ToListAsync();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Opening Stock");

            // Add headers
            worksheet.Cell(1, 1).Value = "ItemCode";
            worksheet.Cell(1, 2).Value = "ItemName";
            worksheet.Cell(1, 3).Value = "VariantName";
            worksheet.Cell(1, 4).Value = "Quantity";
            worksheet.Cell(1, 5).Value = "Cost";

            // Style headers
            var headerRow = worksheet.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;

            int rowNum = 2;
            foreach (var item in items.OrderBy(i => i.ItemName))
            {
                if (item.VariantType == VariantType.Feature && item.Variants?.Any(v => v.IsActive) == true)
                {
                    // Feature variants - one row per variant
                    foreach (var variant in item.Variants.Where(v => v.IsActive).OrderBy(v => v.Name))
                    {
                        worksheet.Cell(rowNum, 1).Value = item.ItemCode ?? "";
                        worksheet.Cell(rowNum, 2).Value = item.ItemName;
                        worksheet.Cell(rowNum, 3).Value = variant.Name;
                        worksheet.Cell(rowNum, 4).Value = variant.Stock;
                        worksheet.Cell(rowNum, 5).Value = variant.PurchaseRate ?? item.PurchaseRate;
                        rowNum++;
                    }
                }
                else
                {
                    // No variants or Qty variants - single row
                    worksheet.Cell(rowNum, 1).Value = item.ItemCode ?? "";
                    worksheet.Cell(rowNum, 2).Value = item.ItemName;
                    worksheet.Cell(rowNum, 3).Value = ""; // No variant
                    worksheet.Cell(rowNum, 4).Value = item.Stock;
                    worksheet.Cell(rowNum, 5).Value = item.PurchaseRate;
                    rowNum++;
                }
            }

            // Auto-fit columns
            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            return stream.ToArray();
        }
    }
}