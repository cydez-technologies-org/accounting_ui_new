using System;
using System.Linq;
using BillingManagementSystem.Application.Dtos.Executive;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services
{
    public class ExecutiveService : IExecutiveService
    {
        private readonly IExecutiveRepository repository;

        public ExecutiveService(IExecutiveRepository repository)
        {
            this.repository = repository;
        }

        public async Task<ExecutiveDto> CreateAsync(CreateExecutiveDto dto)
        {
            var executiveCode = await GenerateExecutiveCodeAsync();

            var executive = new Executive
            {
                Name = dto.Name,
                ExecutiveCode = executiveCode,
                DealerId = dto.DealerId,
                City = dto.City,
                Status = dto.Status,
                LastActiveOn = dto.LastActiveOn,
                MobileNumber = dto.MobileNumber,
                Email = dto.Email
            };

            await repository.AddAsync(executive);

            return MapToDto(executive);
        }

        public async Task<bool> DeleteAsync(int id, int? dealerGuardId)
        {
            var existing = await repository.GetByIdAsync(id);
            if (existing == null) return false;

            if (dealerGuardId.HasValue && existing.DealerId != dealerGuardId.Value)
            {
                return false;
            }

            await repository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<ExecutiveDto>> GetAllAsync()
        {
            var list = await repository.GetAllAsync();
            return list.Select(MapToDto);
        }

        public async Task<IEnumerable<ExecutiveDto>> GetByDealerIdAsync(int dealerId)
        {
            var list = await repository.GetByDealerIdAsync(dealerId);
            return list.Select(MapToDto);
        }

        public async Task<ExecutiveDto?> GetByIdAsync(int id)
        {
            var e = await repository.GetByIdAsync(id);
            return e == null ? null : MapToDto(e);
        }

        public async Task<bool> UpdateAsync(int id, UpdateExecutiveDto dto, int? dealerGuardId)
        {
            var existing = await repository.GetByIdAsync(id);
            if (existing == null) return false;

            if (dealerGuardId.HasValue && existing.DealerId != dealerGuardId.Value)
            {
                return false;
            }

            existing.Name = dto.Name;
            existing.DealerId = dto.DealerId;
            existing.City = dto.City;
            existing.Status = dto.Status;
            existing.LastActiveOn = dto.LastActiveOn;
            existing.MobileNumber = dto.MobileNumber;
            existing.Email = dto.Email;

            await repository.UpdateAsync(existing);
            return true;
        }

        private async Task<string> GenerateExecutiveCodeAsync()
        {
            var executives = (await repository.GetAllAsync()).ToList();
            var nextNumber = executives.Count + 1;

            string newCode;
            do
            {
                newCode = $"EXE-{nextNumber:D4}";
                if (!executives.Any(e => string.Equals(e.ExecutiveCode, newCode, StringComparison.OrdinalIgnoreCase)))
                {
                    break;
                }
                nextNumber++;
            } while (true);

            return newCode;
        }

        private static ExecutiveDto MapToDto(Executive executive)
        {
            return new ExecutiveDto
            {
                Id = executive.Id,
                Name = executive.Name,
                ExecutiveCode = executive.ExecutiveCode,
                DealerId = executive.DealerId,
                City = executive.City,
                Status = executive.Status,
                LastActiveOn = executive.LastActiveOn,
                MobileNumber = executive.MobileNumber,
                Email = executive.Email
            };
        }
    }
}
