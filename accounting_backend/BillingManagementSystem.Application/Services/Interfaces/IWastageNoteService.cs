using BillingManagementSystem.Application.Dtos.DeliveryItemNote;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IDeliveryItemNoteService
    {
        Task<DeliveryItemNoteDto> CreateAsync(CreateDeliveryItemNoteDto dto);
        Task<IEnumerable<DeliveryItemNoteDto>> GetAllAsync();
        Task<DeliveryItemNoteDto?> GetByIdAsync(int id);
        Task<DeliveryItemNoteDto> UpdateAsync(int id, CreateDeliveryItemNoteDto dto);
        Task<bool> DeleteAsync(int id);
        Task<string> GenerateDINNumberAsync();
        Task<IEnumerable<DeliveryItemNoteReportDto>> GetReportAsync(DateTime? startDate, DateTime? endDate, int? ledgerId);
        Task<IEnumerable<DeliveryItemNoteStockMovementDto>> GetStockMovementAsync(int itemId);
    }
}
