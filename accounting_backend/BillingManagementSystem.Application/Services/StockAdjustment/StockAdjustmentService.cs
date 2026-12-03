using BillingManagementSystem.Application.Dtos.StockAdjustment;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services.StockAdjustment
{
    public class StockAdjustmentService : IStockAdjustmentService
    {
        private readonly ApplicationDbContext _context;

        public StockAdjustmentService(ApplicationDbContext context)
        {
            _context = context;
        }

        public async Task<List<StockAdjustmentListDto>> GetStockListAsync(int? storeId, int? branchId)
        {
            var result = new List<StockAdjustmentListDto>();

            // Get all items with their variants
            var items = await _context.Items
                .Include(i => i.Variants)
                .Where(i => (storeId == null || i.StoreId == storeId) &&
                           (branchId == null || i.BranchId == branchId))
                .ToListAsync();

            foreach (var item in items)
            {
                if (item.VariantType == VariantType.Feature && item.Variants?.Any() == true)
                {
                    // Feature variants have separate stock
                    foreach (var variant in item.Variants.Where(v => v.IsActive))
                    {
                        result.Add(new StockAdjustmentListDto
                        {
                            ItemId = item.Id,
                            ItemName = $"{item.ItemName} - {variant.Name}",
                            VariantId = variant.Id,
                            VariantName = variant.Name,
                            VariantType = VariantType.Feature,
                            SystemStock = variant.Stock
                        });
                    }
                }
                else
                {
                    // Qty variants or no variants - single stock at item level
                    result.Add(new StockAdjustmentListDto
                    {
                        ItemId = item.Id,
                        ItemName = item.ItemName,
                        VariantId = null,
                        VariantName = null,
                        VariantType = item.VariantType,
                        SystemStock = item.Stock
                    });
                }
            }

            return result.OrderBy(r => r.ItemName).ToList();
        }

        public async Task SaveAdjustmentAsync(SaveStockAdjustmentRequest request, int? storeId, int? branchId, int userId)
        {
            foreach (var item in request.Items)
            {
                decimal previousStock;
                
                if (item.VariantId.HasValue)
                {
                    // Get variant stock
                    var variant = await _context.ItemVariants.FindAsync(item.VariantId.Value);
                    if (variant == null) continue;
                    
                    previousStock = variant.Stock;
                    variant.Stock = item.PhysicalStock;
                }
                else
                {
                    // Get item stock
                    var dbItem = await _context.Items.FindAsync(item.ItemId);
                    if (dbItem == null) continue;
                    
                    previousStock = dbItem.Stock;
                    dbItem.Stock = item.PhysicalStock;
                }

                // Record adjustment history
                _context.StockAdjustments.Add(new Domain.Models.StockAdjustment
                {
                    StoreId = storeId,
                    BranchId = branchId,
                    ItemId = item.ItemId,
                    VariantId = item.VariantId,
                    PreviousStock = previousStock,
                    NewStock = item.PhysicalStock,
                    Difference = item.PhysicalStock - previousStock,
                    Reason = item.Reason,
                    AdjustmentDate = request.AdjustmentDate,
                    AdjustedByUserId = userId
                });
            }

            await _context.SaveChangesAsync();
        }

        public async Task<List<StockAdjustmentHistoryDto>> GetHistoryAsync(int? storeId, int? branchId, DateTime? fromDate, DateTime? toDate)
        {
            var query = _context.StockAdjustments
                .Include(s => s.Item)
                .Include(s => s.Variant)
                .Where(s => (storeId == null || s.StoreId == storeId) &&
                           (branchId == null || s.BranchId == branchId));

            if (fromDate.HasValue)
                query = query.Where(s => s.AdjustmentDate >= fromDate.Value);
            if (toDate.HasValue)
                query = query.Where(s => s.AdjustmentDate <= toDate.Value);

            return await query
                .OrderByDescending(s => s.AdjustmentDate)
                .Select(s => new StockAdjustmentHistoryDto
                {
                    Id = s.Id,
                    AdjustmentDate = s.AdjustmentDate,
                    ItemName = s.Item != null ? s.Item.ItemName : "Unknown",
                    VariantName = s.Variant != null ? s.Variant.Name : null,
                    PreviousStock = s.PreviousStock,
                    NewStock = s.NewStock,
                    Reason = s.Reason,
                    AdjustedBy = "" // TODO: Join with users table
                })
                .ToListAsync();
        }
    }
}
