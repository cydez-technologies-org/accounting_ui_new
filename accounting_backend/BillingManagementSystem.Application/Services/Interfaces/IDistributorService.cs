using BillingManagementSystem.Application.Dtos.Distributor;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IDistributorService
    {
        Task<IEnumerable<DistributorDto>> GetAllDistributorsAsync();
        Task<DistributorDto?> GetDistributorByIdAsync(int id);
        Task<(bool Succeeded, string Message, int? DistributorId)> CreateDistributorAsync(CreateDistributorDto dto);
        Task<(bool Succeeded, string Message)> UpdateDistributorAsync(int id, UpdateDistributorDto dto);
        Task<(bool Succeeded, string Message)> DeleteDistributorAsync(int id);
        Task<(bool Succeeded, string Message)> ResetDistributorPasswordAsync(string email, string newPassword);
    }
}
