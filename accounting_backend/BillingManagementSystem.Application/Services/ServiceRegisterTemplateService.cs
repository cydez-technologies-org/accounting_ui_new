using BillingManagementSystem.Application.Dtos.ServiceRegisterTemplate;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;

namespace BillingManagementSystem.Application.Services
{
    public class ServiceRegisterTemplateService : IServiceRegisterTemplateService
    {
        private readonly IServiceRegisterTemplateRepository _repository;
        private readonly ITenantService _tenantService;

        public ServiceRegisterTemplateService(
            IServiceRegisterTemplateRepository repository,
            ITenantService tenantService)
        {
            _repository = repository;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<ServiceRegisterTemplateSummaryDto>> GetAllAsync()
        {
            var templates = await _repository.GetAllAsync();
            return templates.Select(t => new ServiceRegisterTemplateSummaryDto
            {
                TemplateId = t.Id,
                TemplateName = t.TemplateName,
                Description = t.Description,
                ItemsHeader = t.ItemsHeader,
                IsActive = t.IsActive,
                HeaderCount = t.Headers?.Count ?? 0,
                CreatedAt = t.CreatedAt
            });
        }

        public async Task<ServiceRegisterTemplateDto?> GetByIdAsync(int id)
        {
            var template = await _repository.GetByIdAsync(id);
            if (template == null) return null;
            return MapToDto(template);
        }

        public async Task<ServiceRegisterTemplateDto> CreateAsync(CreateServiceRegisterTemplateDto dto)
        {
            var exists = await _repository.ExistsAsync(dto.TemplateName);
            if (exists)
                throw new InvalidOperationException($"A template named '{dto.TemplateName}' already exists.");

            var template = new ServiceRegisterTemplate
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                TemplateName = dto.TemplateName,
                Description = dto.Description,
                ItemsHeader = dto.ItemsHeader,
                Headers = dto.Headers.Select((h, hi) => new ServiceRegisterHeader
                {
                    HeaderName = h.HeaderName,
                    DisplayOrder = h.DisplayOrder > 0 ? h.DisplayOrder : hi + 1,
                    Fields = h.Fields.Select((f, fi) => new ServiceRegisterField
                    {
                        FieldName = f.FieldName,
                        ValueType = f.ValueType,
                        IsRequired = f.IsRequired,
                        DisplayOrder = f.DisplayOrder > 0 ? f.DisplayOrder : fi + 1,
                        Options = f.Options.Select((o, oi) => new ServiceRegisterFieldOption
                        {
                            OptionValue = o,
                            DisplayOrder = oi + 1
                        }).ToList()
                    }).ToList()
                }).ToList(),
                Terms = dto.TermsAndConditions.Select((t, ti) => new ServiceRegisterTemplateTerm
                {
                    Term = t,
                    DisplayOrder = ti + 1
                }).ToList(),
                AcknowledgementSections = dto.AcknowledgementSections.Select((s, si) => new ServiceRegisterTemplateAcknowledgementSection
                {
                    SectionName = s,
                    DisplayOrder = si + 1
                }).ToList()
            };

            await _repository.AddAsync(template);
            return MapToDto(template);
        }

        public async Task<bool> UpdateAsync(int id, UpdateServiceRegisterTemplateDto dto)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            var nameConflict = await _repository.ExistsAsync(dto.TemplateName, excludeId: id);
            if (nameConflict)
                throw new InvalidOperationException($"A template named '{dto.TemplateName}' already exists.");

            existing.TemplateName = dto.TemplateName;
            existing.Description = dto.Description;
            existing.ItemsHeader = dto.ItemsHeader;
            existing.IsActive = dto.IsActive;

            // Replace headers and fields entirely
            existing.Headers = dto.Headers.Select((h, hi) => new ServiceRegisterHeader
            {
                TemplateId = id,
                HeaderName = h.HeaderName,
                DisplayOrder = h.DisplayOrder > 0 ? h.DisplayOrder : hi + 1,
                Fields = h.Fields.Select((f, fi) => new ServiceRegisterField
                {
                    FieldName = f.FieldName,
                    ValueType = f.ValueType,
                    IsRequired = f.IsRequired,
                    DisplayOrder = f.DisplayOrder > 0 ? f.DisplayOrder : fi + 1,
                    Options = f.Options.Select((o, oi) => new ServiceRegisterFieldOption
                    {
                        OptionValue = o,
                        DisplayOrder = oi + 1
                    }).ToList()
                }).ToList()
            }).ToList();

            // Replace terms entirely
            existing.Terms = dto.TermsAndConditions.Select((t, ti) => new ServiceRegisterTemplateTerm
            {
                TemplateId = id,
                Term = t,
                DisplayOrder = ti + 1
            }).ToList();

            // Replace acknowledgement sections entirely
            existing.AcknowledgementSections = dto.AcknowledgementSections.Select((s, si) => new ServiceRegisterTemplateAcknowledgementSection
            {
                TemplateId = id,
                SectionName = s,
                DisplayOrder = si + 1
            }).ToList();

            await _repository.UpdateAsync(existing);
            return true;
        }

        public async Task<bool> DeleteAsync(int id)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            await _repository.DeleteAsync(id);
            return true;
        }

        // ─── Mapping Helper ───────────────────────────────────────────────────────

        private static ServiceRegisterTemplateDto MapToDto(ServiceRegisterTemplate t)
        {
            return new ServiceRegisterTemplateDto
            {
                TemplateId = t.Id,
                TemplateName = t.TemplateName,
                Description = t.Description,
                ItemsHeader = t.ItemsHeader,
                IsActive = t.IsActive,
                CreatedAt = t.CreatedAt,
                Headers = (t.Headers ?? new List<ServiceRegisterHeader>())
                    .OrderBy(h => h.DisplayOrder)
                    .Select(h => new ServiceRegisterHeaderDto
                    {
                        HeaderId = h.Id,
                        HeaderName = h.HeaderName,
                        DisplayOrder = h.DisplayOrder,
                        Fields = (h.Fields ?? new List<ServiceRegisterField>())
                            .OrderBy(f => f.DisplayOrder)
                            .Select(f => new ServiceRegisterFieldDto
                            {
                                FieldId = f.Id,
                                FieldName = f.FieldName,
                                ValueType = f.ValueType.ToString().ToLower(),
                                IsRequired = f.IsRequired,
                                DisplayOrder = f.DisplayOrder,
                                Options = (f.Options ?? new List<ServiceRegisterFieldOption>())
                                    .OrderBy(o => o.DisplayOrder)
                                    .Select(o => o.OptionValue)
                                    .ToList()
                            }).ToList()
                    }).ToList(),
                TermsAndConditions = (t.Terms ?? new List<ServiceRegisterTemplateTerm>())
                    .OrderBy(x => x.DisplayOrder)
                    .Select(x => x.Term)
                    .ToList(),
                AcknowledgementSections = (t.AcknowledgementSections ?? new List<ServiceRegisterTemplateAcknowledgementSection>())
                    .OrderBy(x => x.DisplayOrder)
                    .Select(x => x.SectionName)
                    .ToList()
            };
        }
    }
}
