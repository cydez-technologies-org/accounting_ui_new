using BillingManagementSystem.Application.Dtos.ReceiptNote;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IReceiptNoteService
    {
        Task<ReceiptNoteDto> CreateAsync(CreateReceiptNoteDto dto);
        Task<IEnumerable<ReceiptNoteDto>> GetAllAsync();
        Task<ReceiptNoteDto?> GetByIdAsync(int id);
        Task<ReceiptNoteDto> UpdateAsync(int id, CreateReceiptNoteDto dto);
        Task<bool> DeleteAsync(int id);
        Task<string> GenerateRNNumberAsync();
        Task<IEnumerable<ReceiptNoteReportDto>> GetReportAsync(DateTime? startDate, DateTime? endDate, int? ledgerId);
        Task<IEnumerable<ReceiptNoteStockMovementDto>> GetStockMovementAsync(int itemId);
    }
}