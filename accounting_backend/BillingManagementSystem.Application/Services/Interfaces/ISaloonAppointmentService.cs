using BillingManagementSystem.Application.Dtos.SaloonAppointment;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface ISaloonAppointmentService
    {
        Task<SaloonAppointmentResultDto> CreateAsync(CreateSaloonAppointmentDto dto);
        Task<SaloonAppointmentResultDto> UpdateAsync(int id, UpdateSaloonAppointmentDto dto);
        Task<SaloonAppointmentResultDto> CompleteAsync(int id, CompleteSaloonAppointmentDto dto);
        Task<SaloonAppointmentDto?> GetByIdAsync(int id);
        Task<IEnumerable<SaloonAppointmentDto>> GetAllAsync();
        Task<IEnumerable<SaloonAppointmentDto>> GetByDateAsync(DateTime date);
        Task<IEnumerable<SaloonAppointmentDto>> GetByMonthAsync(int year, int month);
        Task<SaloonAppointmentResultDto> DeleteAsync(int id);
    }
}
