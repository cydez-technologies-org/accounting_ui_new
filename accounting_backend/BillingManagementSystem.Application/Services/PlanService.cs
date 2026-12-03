using BillingManagementSystem.Application.Dtos.Plan;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using System.Text.Json;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class PlanService
    {
        private readonly IPlanRepository _planRepository;

        public PlanService(IPlanRepository planRepository)
        {
            _planRepository = planRepository;
        }

        public async Task<IEnumerable<PlanDto>> GetAllPlansAsync()
        {
            var plans = await _planRepository.GetAllAsync();
            return plans.Select(MapToDto);
        }

        public async Task<IEnumerable<PlanDto>> GetPlansByDistributorIdAsync(int distributorId)
        {
            var plans = await _planRepository.GetByDistributorIdAsync(distributorId);
            return plans.Select(MapToDto);
        }

        public async Task<PlanDto?> GetPlanByIdAsync(int id)
        {
            var plan = await _planRepository.GetByIdAsync(id);
            return plan != null ? MapToDto(plan) : null;
        }

        public async Task<PlanDto?> GetPlanByIdAndDistributorIdAsync(int id, int distributorId)
        {
            var plan = await _planRepository.GetByIdAndDistributorIdAsync(id, distributorId);
            return plan != null ? MapToDto(plan) : null;
        }

        public async Task<PlanDto> CreatePlanAsync(CreatePlanDto createDto, string? userId = null, int? distributorId = null)
        {
            var plan = new Plan
            {
                PlanName = createDto.PlanName,
                Description = createDto.Description,
                SaleRate = createDto.SaleRate,
                DiscountRate = createDto.DiscountRate,
                DurationInDays = createDto.DurationInDays,
                ProductType = createDto.ProductType ?? "Product",
                PlanType = createDto.PlanType ?? "Online",
                Images = createDto.Images != null && createDto.Images.Any() 
                    ? JsonSerializer.Serialize(createDto.Images) 
                    : null,
                DistributorId = distributorId,  // Use passed distributorId instead of DTO
                CreatedDate = DateTimeHelper.IndianNow,
                UpdatedDate = DateTimeHelper.IndianNow,
                CreatedBy = userId,
                UpdatedBy = userId,
                IsActive = true
            };

            var createdPlan = await _planRepository.AddAsync(plan);
            return MapToDto(createdPlan);
        }

        public async Task<PlanDto?> UpdatePlanAsync(int id, UpdatePlanDto updateDto, string? userId = null, int? distributorId = null)
        {
            Plan? plan;
            if (distributorId.HasValue)
            {
                // Distributor can only update their own plans
                plan = await _planRepository.GetByIdAndDistributorIdAsync(id, distributorId.Value);
            }
            else
            {
                // SuperAdmin can update any plan
                plan = await _planRepository.GetByIdAsync(id);
            }
            
            if (plan == null) return null;

            plan.PlanName = updateDto.PlanName;
            plan.Description = updateDto.Description;
            plan.SaleRate = updateDto.SaleRate;
            plan.DiscountRate = updateDto.DiscountRate;
            plan.DurationInDays = updateDto.DurationInDays;
            plan.ProductType = updateDto.ProductType ?? "Product";
            plan.PlanType = updateDto.PlanType ?? "Online";
            plan.Images = updateDto.Images != null && updateDto.Images.Any() 
                ? JsonSerializer.Serialize(updateDto.Images) 
                : null;
            plan.UpdatedBy = userId;
            plan.UpdatedDate = DateTimeHelper.IndianNow;

            await _planRepository.UpdateAsync(plan);
            return MapToDto(plan);
        }

        public async Task<bool> DeletePlanAsync(int id, int? distributorId = null)
        {
            Plan? plan;
            if (distributorId.HasValue)
            {
                // Distributor can only delete their own plans
                plan = await _planRepository.GetByIdAndDistributorIdAsync(id, distributorId.Value);
            }
            else
            {
                // SuperAdmin can delete any plan
                plan = await _planRepository.GetByIdAsync(id);
            }
            
            if (plan == null) return false;

            await _planRepository.DeleteAsync(id);
            return true;
        }

        public async Task<IEnumerable<PlanDto>> SearchPlansAsync(string searchQuery)
        {
            var plans = await _planRepository.SearchAsync(searchQuery);
            return plans.Select(MapToDto);
        }

        public async Task<IEnumerable<PlanDto>> SearchPlansByDistributorIdAsync(string searchQuery, int distributorId)
        {
            var plans = await _planRepository.SearchByDistributorIdAsync(searchQuery, distributorId);
            return plans.Select(MapToDto);
        }

        public async Task<IEnumerable<PlanDto>> GetPlansByProductTypeAsync(string productType)
        {
            var plans = await _planRepository.GetByProductTypeAsync(productType);
            return plans.Select(MapToDto);
        }

        public async Task<IEnumerable<PlanDto>> GetPlansByProductTypeAndDistributorIdAsync(string productType, int distributorId)
        {
            var plans = await _planRepository.GetByProductTypeAndDistributorIdAsync(productType, distributorId);
            return plans.Select(MapToDto);
        }

        private PlanDto MapToDto(Plan plan)
        {
            var imageUrls = new List<string>();
            if (!string.IsNullOrEmpty(plan.Images))
            {
                try
                {
                    imageUrls = JsonSerializer.Deserialize<List<string>>(plan.Images) ?? new List<string>();
                }
                catch
                {
                    // If it's a single URL (not JSON array), wrap it
                    imageUrls = new List<string> { plan.Images };
                }
            }

            return new PlanDto
            {
                Id = plan.Id,
                PlanName = plan.PlanName,
                Description = plan.Description,
                SaleRate = plan.SaleRate,
                DiscountRate = plan.DiscountRate,
                DurationInDays = plan.DurationInDays,
                ProductType = plan.ProductType ?? "Product",
                PlanType = plan.PlanType ?? "Online",
                Images = imageUrls,
                CreatedDate = plan.CreatedDate,
                UpdatedDate = plan.UpdatedDate,
                IsActive = plan.IsActive,
                CreatedBy = plan.CreatedBy,
                UpdatedBy = plan.UpdatedBy,
                DistributorId = plan.DistributorId
            };
        }
    }
}
