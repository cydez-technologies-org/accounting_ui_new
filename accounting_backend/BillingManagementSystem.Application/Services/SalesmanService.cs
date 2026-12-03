using BillingManagementSystem.Application.Dtos.Saleman;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services
{
    public class SalesmanService : ISalesmanService
    {
        private readonly ISalesmanRepository repository;
        private readonly ITenantService _tenantService;

        public SalesmanService(ISalesmanRepository repository, ITenantService tenantService)
        {
            this.repository = repository;
            _tenantService = tenantService;
        }

        public async Task<SalesmanDto> CreateAsync(CreateSalesmanDto dto)
        {
            // Auto-generate SalesmanId
            string salesmanId = await GenerateSalesmanIdAsync();

            var entity = new Salesman
            {
                Name = dto.Name,
                SalesmanId = salesmanId,
                MobileNumber = dto.MobileNumber,
                Email = dto.Email,
                TotalSales = dto.TotalSales,
                Commission = dto.Commission,
                StoreId = _tenantService.GetCurrentStoreId(),
                BranchId = dto.BranchId // Required: Each salesman must belong to a specific branch
            };

            await repository.AddAsync(entity);

            return new SalesmanDto
            {
                Id = entity.Id,
                Name = entity.Name,
                SalesmanId = entity.SalesmanId,
                MobileNumber = entity.MobileNumber,
                Email = entity.Email,
                TotalSales = entity.TotalSales,
                Commission = entity.Commission
            };
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await repository.GetByIdAsync(id);
            if (existing == null) return false;

            await repository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<SalesmanDto>> GetAllAsync()
        {
            var list = await repository.GetAllAsync();
            return list.Select(s => new SalesmanDto
            {
                Id = s.Id,
                Name = s.Name,
                SalesmanId = s.SalesmanId,
                MobileNumber = s.MobileNumber,
                Email = s.Email,
                TotalSales = s.TotalSales,
                Commission = s.Commission
            });
        }

        public async Task<SalesmanDto?> GetByIdAsync(int id)
        {
            var s = await repository.GetByIdAsync(id);
            if (s == null) return null;

            return new SalesmanDto
            {
                Id = s.Id,
                Name = s.Name,
                SalesmanId = s.SalesmanId,
                MobileNumber = s.MobileNumber,
                Email = s.Email,
                TotalSales = s.TotalSales,
                Commission = s.Commission
            };
        }

        public async Task<bool> UpdateAsync(int id, UpdateSalesmanDto dto)
        {
            var existing = await repository.GetByIdAsync(id);
            if (existing == null) return false;

            existing.Name = dto.Name;
            existing.SalesmanId = dto.SalesmanId;
            existing.MobileNumber = dto.MobileNumber;
            existing.Email = dto.Email;
            existing.TotalSales = dto.TotalSales;
            existing.Commission = dto.Commission;

            await repository.UpdateAsync(existing);
            return true;
        }

        private async Task<string> GenerateSalesmanIdAsync()
        {
            var allSalesmen = await repository.GetAllAsync();
            var salesmanCount = allSalesmen.Count();
            var nextNumber = salesmanCount + 1;
            
            string newSalesmanId;
            do
            {
                newSalesmanId = $"SAL{nextNumber:D3}";
                var existing = await repository.GetBySalesmanIdAsync(newSalesmanId);
                if (existing == null) break;
                nextNumber++;
            } while (true);

            return newSalesmanId;
        }
    }
}
