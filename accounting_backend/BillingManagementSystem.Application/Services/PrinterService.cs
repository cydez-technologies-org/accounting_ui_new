using BillingManagementSystem.Application.Dtos.Printer;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class PrinterService(ApplicationDbContext context, ITenantService tenantService) : IPrinterService
    {
        public async Task<PrinterDto> SaveAsync(CreatePrinterDto dto)
        {
            ValidatePrintTypes(dto.IsDefault, dto.IsKot, dto.IsPrintAll);

            var storeId = tenantService.GetCurrentStoreId();

            // Validate uniqueness within branch
            await ValidateBranchUniquenessAsync(storeId, dto.BranchId, dto.IsDefault, dto.IsPrintAll, excludePrinterId: null);

            // Validate KOT category assignments
            if (dto.IsKot && dto.CategoryIds.Any())
            {
                await ValidateKotCategoryAssignmentsAsync(storeId, dto.BranchId, dto.CategoryIds, excludePrinterId: null);
            }

            var entity = new Printer
            {
                Name = dto.Name.Trim(),
                Address = dto.Address?.Trim(),
                ConnectionType = dto.ConnectionType.Trim(),
                PaperSize = dto.PaperSize.Trim(),
                AutoCut = dto.AutoCut,
                PrintDensity = dto.PrintDensity,
                BranchId = dto.BranchId,
                StoreId = storeId,
                IsActive = true,
                IsDefault = dto.IsDefault,
                IsKot = dto.IsKot,
                IsPrintAll = dto.IsPrintAll,
                IsCash = dto.IsCash
            };

            context.Printers.Add(entity);
            await context.SaveChangesAsync();

            // Add category assignments
            if (dto.CategoryIds.Any())
            {
                foreach (var categoryId in dto.CategoryIds)
                {
                    context.PrinterCategories.Add(new PrinterCategory
                    {
                        PrinterId = entity.Id,
                        CategoryId = categoryId
                    });
                }
                await context.SaveChangesAsync();
            }

            return await GetByIdAsync(entity.Id) ?? throw new InvalidOperationException("Failed to retrieve saved printer.");
        }

        public async Task<IEnumerable<PrinterDto>> GetByBranchAsync(int branchId)
        {
            var storeId = tenantService.GetCurrentStoreId();

            var printers = await context.Printers
                .Include(p => p.PrinterCategories)
                    .ThenInclude(pc => pc.Category)
                .Where(p => p.StoreId == storeId && p.BranchId == branchId)
                .OrderBy(p => p.Name)
                .ToListAsync();

            return printers.Select(MapToDto);
        }

        public async Task<PrinterDto?> GetByIdAsync(int id)
        {
            var storeId = tenantService.GetCurrentStoreId();

            var printer = await context.Printers
                .Include(p => p.PrinterCategories)
                    .ThenInclude(pc => pc.Category)
                .FirstOrDefaultAsync(p => p.Id == id && p.StoreId == storeId);

            if (printer == null) return null;

            return MapToDto(printer);
        }

        public async Task<bool> UpdateAsync(int id, UpdatePrinterDto dto)
        {
            ValidatePrintTypes(dto.IsDefault, dto.IsKot, dto.IsPrintAll);

            var storeId = tenantService.GetCurrentStoreId();

            var entity = await context.Printers
                .Include(p => p.PrinterCategories)
                .FirstOrDefaultAsync(p => p.Id == id && p.StoreId == storeId);

            if (entity == null) return false;

            // Validate uniqueness within branch (exclude current printer)
            await ValidateBranchUniquenessAsync(storeId, dto.BranchId, dto.IsDefault, dto.IsPrintAll, excludePrinterId: id);

            // Validate KOT category assignments (exclude current printer)
            if (dto.IsKot && dto.CategoryIds.Any())
            {
                await ValidateKotCategoryAssignmentsAsync(storeId, dto.BranchId, dto.CategoryIds, excludePrinterId: id);
            }

            entity.Name = dto.Name.Trim();
            entity.Address = dto.Address?.Trim();
            entity.ConnectionType = dto.ConnectionType.Trim();
            entity.PaperSize = dto.PaperSize.Trim();
            entity.AutoCut = dto.AutoCut;
            entity.PrintDensity = dto.PrintDensity;
            entity.BranchId = dto.BranchId;
            entity.IsDefault = dto.IsDefault;
            entity.IsKot = dto.IsKot;
            entity.IsPrintAll = dto.IsPrintAll;
            entity.IsCash = dto.IsCash;

            // Update category assignments - remove old, add new
            context.PrinterCategories.RemoveRange(entity.PrinterCategories);

            foreach (var categoryId in dto.CategoryIds)
            {
                context.PrinterCategories.Add(new PrinterCategory
                {
                    PrinterId = entity.Id,
                    CategoryId = categoryId
                });
            }

            await context.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var storeId = tenantService.GetCurrentStoreId();

            var entity = await context.Printers
                .Include(p => p.PrinterCategories)
                .FirstOrDefaultAsync(p => p.Id == id && p.StoreId == storeId);

            if (entity == null) return false;

            context.PrinterCategories.RemoveRange(entity.PrinterCategories);
            context.Printers.Remove(entity);
            await context.SaveChangesAsync();
            return true;
        }

        private static void ValidatePrintTypes(bool isDefault, bool isKot, bool isPrintAll)
        {
            var count = new[] { isDefault, isKot, isPrintAll }.Count(v => v);
            if (count > 1)
                throw new InvalidOperationException("Only one of isDefault, isKot, or isPrintAll can be selected at a time.");
        }

        /// <summary>
        /// Ensures only one Default printer and one PrintAll printer per branch.
        /// </summary>
        private async Task ValidateBranchUniquenessAsync(int? storeId, int? branchId, bool isDefault, bool isPrintAll, int? excludePrinterId)
        {
            if (isDefault)
            {
                var existingDefault = await context.Printers
                    .Where(p => p.StoreId == storeId && p.BranchId == branchId && p.IsDefault
                        && (excludePrinterId == null || p.Id != excludePrinterId))
                    .Select(p => p.Name)
                    .FirstOrDefaultAsync();

                if (existingDefault != null)
                    throw new InvalidOperationException($"Default is already assigned to '{existingDefault}'.");
            }

            if (isPrintAll)
            {
                var existingPrintAll = await context.Printers
                    .Where(p => p.StoreId == storeId && p.BranchId == branchId && p.IsPrintAll
                        && (excludePrinterId == null || p.Id != excludePrinterId))
                    .Select(p => p.Name)
                    .FirstOrDefaultAsync();

                if (existingPrintAll != null)
                    throw new InvalidOperationException($"Print All is already assigned to '{existingPrintAll}'.");
            }
        }

        /// <summary>
        /// Ensures KOT printer categories are not already assigned to another KOT printer in the same branch.
        /// </summary>
        private async Task ValidateKotCategoryAssignmentsAsync(int? storeId, int? branchId, List<int> categoryIds, int? excludePrinterId)
        {
            var existingKotCategories = await context.Printers
                .Where(p => p.StoreId == storeId && p.BranchId == branchId && p.IsKot
                    && (excludePrinterId == null || p.Id != excludePrinterId))
                .SelectMany(p => p.PrinterCategories)
                .Include(pc => pc.Category)
                .Where(pc => categoryIds.Contains(pc.CategoryId))
                .Select(pc => new { pc.CategoryId, CategoryName = pc.Category.CategoryName, PrinterName = pc.Printer.Name })
                .ToListAsync();

            if (existingKotCategories.Any())
            {
                var conflicts = existingKotCategories
                    .Select(c => $"'{c.CategoryName}' is already assigned to printer '{c.PrinterName}'")
                    .ToList();

                throw new InvalidOperationException(
                    $"Category assignment conflict: {string.Join(", ", conflicts)}.");
            }
        }

        private static PrinterDto MapToDto(Printer printer)
        {
            return new PrinterDto
            {
                Id = printer.Id,
                Name = printer.Name,
                Address = printer.Address,
                ConnectionType = printer.ConnectionType,
                PaperSize = printer.PaperSize,
                AutoCut = printer.AutoCut,
                PrintDensity = printer.PrintDensity,
                BranchId = printer.BranchId,
                IsActive = printer.IsActive,
                IsDefault = printer.IsDefault,
                IsKot = printer.IsKot,
                IsPrintAll = printer.IsPrintAll,
                IsCash = printer.IsCash,
                AssignedCategories = printer.PrinterCategories.Select(pc => new PrinterCategoryDto
                {
                    CategoryId = pc.CategoryId,
                    CategoryName = pc.Category?.CategoryName ?? string.Empty
                }).ToList()
            };
        }
    }
}
