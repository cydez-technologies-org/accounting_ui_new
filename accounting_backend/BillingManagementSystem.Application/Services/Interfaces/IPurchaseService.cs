using BillingManagementSystem.Application.Dtos.Common;
using BillingManagementSystem.Application.Dtos.Purchase;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IPurchaseService
    {
        Task<IEnumerable<PurchaseHeaderDto>> GetAllAsync();
        Task<PaginatedResult<PurchaseHeaderDto>> GetAllAsync(int page, int pageSize, string? search = null, string? purchaseType = null);
        Task<PaginatedResult<PurchaseHeaderDto>> FilterAsync(int page, int pageSize, int? vendorId = null, int? branchId = null, string? invoiceNumber = null, DateTime? invoiceDate = null);
        Task<PurchaseHeaderDto?> GetByIdAsync(int id);
        Task<PurchaseHeaderDto?> GetByInvoiceNumberAsync(string invoiceNumber);
        Task<IEnumerable<PurchaseHeaderDto>> GetByVendorIdAsync(int vendorId);
        Task<IEnumerable<PurchaseHeaderDto>> GetByDateRangeAsync(DateTime startDate, DateTime endDate);
        Task<PurchaseHeaderDto> CreateAsync(CreatePurchaseDto dto);
        Task<PurchaseHeaderDto> CreateTextilesAsync(CreateTextilesPurchaseDto dto);
        Task<bool> UpdateAsync(int id, UpdatePurchaseDto dto);
        Task<bool> DeleteAsync(int id);
        Task<bool> DeletePurchaseItemAsync(int purchaseItemId);
        Task<bool> UpdatePurchaseItemAsync(int purchaseItemId, decimal quantity, decimal rate);
        Task<bool> SendPurchaseOrderEmailAsync(int purchaseId);
        Task<PurchaseDayBookResponseDto> GetPurchaseDayBookAsync(PurchaseDayBookRequestDto request);
        Task<PurchaseItemDetailsResponseDto> GetPurchaseItemDetailsAsync(PurchaseItemDetailsRequestDto request);
        Task<PurchaseCategoryDetailsResponseDto> GetPurchaseCategoryDetailsAsync(PurchaseCategoryDetailsRequestDto request);
        Task<PurchaseManufacturerDetailsResponseDto> GetPurchaseManufacturerDetailsAsync(PurchaseManufacturerDetailsRequestDto request);
    }
}
