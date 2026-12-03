using BillingManagementSystem.Application.Dtos.Invoice;
using BillingManagementSystem.Application.Dtos.Pos;
using BillingManagementSystem.Application.Dtos.ServiceRegisterEntry;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IPosService
    {
        Task<IEnumerable<PosItemDto>> GetItemsAsync();
        Task<PosItemDto?> GetItemByBarcodeAsync(string barcode);
        Task<IEnumerable<PosCustomerDto>> GetCustomersAsync();
        Task<PosSaleResultDto> ProcessSaleAsync(SaleDto sale);
        Task<PosSaleResultDto> UpdateSaleAsync(int saleId, SaleDto sale);
        Task<PosSaleResultDto> DeleteSaleAsync(int saleId);
        Task<SaleDetailsDto?> GetSaleByBillNoAsync(string billNo);

        // Bulk Delete
        Task<BulkDeleteInvoiceResultDto> BulkDeleteInvoicesAsync(BulkDeleteInvoiceDto dto);

        // Held Cart Operations
        Task<HoldCartResultDto> HoldCartAsync(HoldCartDto dto, string userId);
        Task<IEnumerable<HeldCartDto>> GetHeldCartsAsync(int? branchId = null, DateTime? fromDate = null, DateTime? toDate = null);
        Task<HeldCartDto?> GetHeldCartByIdAsync(int id);
        Task<HoldCartResultDto> UpdateHeldCartAsync(int id, HoldCartDto dto, string userId);
        Task<HoldCartResultDto> RestoreHeldCartAsync(int id);
        Task<HoldCartResultDto> DeleteHeldCartAsync(int id);

        // Serial Number Tracking
        Task<SerialNumberTrackingResponse> TrackSerialNumberAsync(string serialNumber, int? branchId = null);

        // Service Register Invoice Generation
        Task<SaleDetailsDto?> GenerateInvoiceFromEntryAsync(int entryId, GenerateInvoiceFromEntryDto dto);
        Task<(bool Found, bool InvoiceGenerated, SaleDetailsDto? Invoice)> GetInvoiceForServiceEntryAsync(int entryId);
    }
}
