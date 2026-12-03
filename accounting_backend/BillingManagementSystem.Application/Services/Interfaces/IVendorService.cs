using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using BillingManagementSystem.Application.Dtos.Vendor;

namespace BillingManagementSystem.Application.Services.Interfaces
{
    public interface IVendorService
    {
        Task<IEnumerable<VendorDto>> GetAllAsync();
        Task<VendorDto?> GetByIdAsync(int id);
        Task<VendorDto> CreateAsync(CreateVendorDto dto);
        Task<bool> UpdateAsync(int id, UpdateVendorDto dto);
        Task<bool> DeleteAsync(int id);
    }
}
