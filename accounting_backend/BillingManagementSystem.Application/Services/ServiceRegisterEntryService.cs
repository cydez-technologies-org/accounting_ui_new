using BillingManagementSystem.Application.Dtos.ServiceRegisterEntry;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using System.Text.Json;

namespace BillingManagementSystem.Application.Services
{
    public class ServiceRegisterEntryService : IServiceRegisterEntryService
    {
        private readonly IServiceRegisterEntryRepository _repository;
        private readonly IServiceRegisterTemplateRepository _templateRepository;
        private readonly ICustomerRepository _customerRepository;
        private readonly ITenantService _tenantService;

        public ServiceRegisterEntryService(
            IServiceRegisterEntryRepository repository,
            IServiceRegisterTemplateRepository templateRepository,
            ICustomerRepository customerRepository,
            ITenantService tenantService)
        {
            _repository = repository;
            _templateRepository = templateRepository;
            _customerRepository = customerRepository;
            _tenantService = tenantService;
        }

        public async Task<IEnumerable<ServiceRegisterEntrySummaryDto>> GetAllAsync(
            int? templateId = null,
            string? search = null,
            string? status = null,
            DateTime? fromDate = null,
            DateTime? toDate = null,
            int? customerId = null)
        {
            ServiceRegisterEntryStatus? parsedStatus = null;
            if (!string.IsNullOrWhiteSpace(status))
            {
                if (!Enum.TryParse<ServiceRegisterEntryStatus>(status, ignoreCase: true, out var statusValue))
                    throw new ArgumentException($"Invalid status value '{status}'. Valid values: Pending, InProgress, Completed.");

                parsedStatus = statusValue;
            }

            var entries = await _repository.GetAllAsync(templateId, search, parsedStatus, fromDate, toDate, customerId);

            var customerIds = entries
                .Where(e => e.CustomerId.HasValue)
                .Select(e => e.CustomerId!.Value)
                .Distinct()
                .ToHashSet();

            var customers = await _customerRepository.GetAllAsync();
            var customerNamesById = customers
                .Where(c => customerIds.Contains(c.Id))
                .ToDictionary(c => c.Id, c => c.Name);

            return entries.Select(e => new ServiceRegisterEntrySummaryDto
            {
                EntryId = e.Id,
                ReferenceNumber = e.ReferenceNumber,
                TemplateId = e.TemplateId,
                TemplateName = e.TemplateName,
                CustomerName = ResolveCustomerName(e, customerNamesById),
                InvoiceNumber = e.InvoiceBillNo,
                Status = e.Status.ToString(),
                ItemsTotalAmount = e.ItemsTotalAmount,
                TotalAmount = e.TotalAmount,
                CreatedAt = e.CreatedAt
            });
        }

        public async Task<ServiceRegisterEntryDto?> GetByIdAsync(int id)
        {
            var entry = await _repository.GetByIdAsync(id);
            if (entry == null) return null;

            var template = await _templateRepository.GetByIdAsync(entry.TemplateId);
            var terms = template?.Terms
                .OrderBy(x => x.DisplayOrder)
                .Select(x => x.Term)
                .ToList() ?? new List<string>();
            var ackSections = template?.AcknowledgementSections
                .OrderBy(x => x.DisplayOrder)
                .Select(x => x.SectionName)
                .ToList() ?? new List<string>();

            return MapToDto(entry, terms, ackSections);
        }

        public async Task<ServiceRegisterEntryDto> CreateAsync(CreateServiceRegisterEntryDto dto)
        {
            // Build lookup: fieldId → (valueType, sectionName) from template
            var fieldMeta = await BuildFieldMetaAsync(dto.TemplateId);

            var entry = new ServiceRegisterEntry
            {
                StoreId = _tenantService.GetCurrentStoreId(),
                TemplateId = dto.TemplateId,
                TemplateName = dto.TemplateName,
                BranchId = dto.BranchId,
                CustomerId = dto.CustomerId == 0 ? null : dto.CustomerId,
                ItemsTotalAmount = dto.ItemsTotalAmount,
                TotalAmount = dto.TotalAmount,
                Entries = dto.Entries.Select(f => new ServiceRegisterEntryField
                {
                    FieldId = f.FieldId,
                    FieldName = f.FieldName,
                    Value = f.Value,
                    ValueType = fieldMeta.TryGetValue(f.FieldId, out var m) ? m.ValueType : null,
                    SectionName = fieldMeta.TryGetValue(f.FieldId, out var s) ? s.SectionName : null
                }).ToList(),
                Items = dto.Items.Select(i => new ServiceRegisterEntryItem
                {
                    ItemId = i.ItemId,
                    ItemName = i.ItemName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    Amount = i.Amount,
                    Tax = i.Tax,
                    SerialNumbersJson = SerializeSerialNumbers(i.SerialNumbers)
                }).ToList()
            };

            await _repository.AddAsync(entry);
            return MapToDto(entry);
        }

        public async Task<bool> UpdateAsync(int id, UpdateServiceRegisterEntryDto dto)
        {
            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            // Build lookup: fieldId → (valueType, sectionName) from template
            var fieldMeta = await BuildFieldMetaAsync(existing.TemplateId);

            existing.TemplateName = dto.TemplateName;
            existing.Status = dto.Status;
            existing.BranchId = dto.BranchId;
            existing.CustomerId = dto.CustomerId == 0 ? null : dto.CustomerId;
            existing.ItemsTotalAmount = dto.ItemsTotalAmount;
            existing.TotalAmount = dto.TotalAmount;
            existing.Entries = dto.Entries.Select(f => new ServiceRegisterEntryField
            {
                FieldId = f.FieldId,
                FieldName = f.FieldName,
                Value = f.Value,
                ValueType = fieldMeta.TryGetValue(f.FieldId, out var m) ? m.ValueType : null,
                SectionName = fieldMeta.TryGetValue(f.FieldId, out var s) ? s.SectionName : null
            }).ToList();
            existing.Items = dto.Items.Select(i => new ServiceRegisterEntryItem
            {
                ItemId = i.ItemId,
                ItemName = i.ItemName,
                Quantity = i.Quantity,
                Rate = i.Rate,
                Amount = i.Amount,
                Tax = i.Tax,
                SerialNumbersJson = SerializeSerialNumbers(i.SerialNumbers)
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

        public async Task<bool> UpdateStatusAsync(int id, PatchServiceRegisterEntryStatusDto dto)
        {
            // Validate and parse the status string
            if (!Enum.TryParse<ServiceRegisterEntryStatus>(dto.Status, ignoreCase: true, out var status))
                throw new ArgumentException($"Invalid status value '{dto.Status}'. Valid values: Pending, InProgress, Completed.");

            var existing = await _repository.GetByIdAsync(id);
            if (existing == null) return false;

            await _repository.UpdateStatusAsync(id, status);
            return true;
        }

        // ─── Mapping Helper ───────────────────────────────────────────────────────

        private static ServiceRegisterEntryDto MapToDto(ServiceRegisterEntry e, List<string>? terms = null, List<string>? acknowledgementSections = null)
        {
            return new ServiceRegisterEntryDto
            {
                EntryId = e.Id,
                ReferenceNumber = e.ReferenceNumber,
                TemplateId = e.TemplateId,
                TemplateName = e.TemplateName,
                Status = e.Status.ToString(),
                BranchId = e.BranchId,
                CustomerId = e.CustomerId,
                ItemsTotalAmount = e.ItemsTotalAmount,
                TotalAmount = e.TotalAmount,
                InvoiceGenerated = e.InvoiceGenerated,
                InvoiceBillNo = e.InvoiceBillNo,
                InvoiceNumber = e.InvoiceBillNo,
                CreatedAt = e.CreatedAt,
                AcknowledgementSections = acknowledgementSections ?? new List<string>(),
                TermsAndConditions = terms ?? new List<string>(),
                Entries = (e.Entries ?? new List<ServiceRegisterEntryField>())
                    .Select(f => new ServiceRegisterEntryFieldDto
                    {
                        FieldId = f.FieldId,
                        FieldName = f.FieldName,
                        Value = f.Value,
                        ValueType = f.ValueType,
                        SectionName = f.SectionName
                    }).ToList(),
                Items = (e.Items ?? new List<ServiceRegisterEntryItem>())
                    .Select(i => new ServiceRegisterEntryItemDto
                    {
                        ItemId = i.ItemId,
                        ItemName = i.ItemName,
                        Quantity = i.Quantity,
                        Rate = i.Rate,
                        Amount = i.Amount,
                        Tax = i.Tax,
                        SerialNumbers = DeserializeSerialNumbers(i.SerialNumbersJson)
                    }).ToList()
            };
        }

        private static List<string> NormalizeSerialNumbers(List<string>? serialNumbers)
        {
            if (serialNumbers == null)
                return new List<string>();

            return serialNumbers
                .Where(s => !string.IsNullOrWhiteSpace(s))
                .Select(s => s.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        private static string? SerializeSerialNumbers(List<string>? serialNumbers)
        {
            var normalized = NormalizeSerialNumbers(serialNumbers);
            return normalized.Count == 0 ? null : JsonSerializer.Serialize(normalized);
        }

        private static List<string> DeserializeSerialNumbers(string? serialNumbersJson)
        {
            if (string.IsNullOrWhiteSpace(serialNumbersJson))
                return new List<string>();

            try
            {
                var values = JsonSerializer.Deserialize<List<string>>(serialNumbersJson);
                return NormalizeSerialNumbers(values);
            }
            catch
            {
                return new List<string>();
            }
        }

        private static string? ResolveCustomerName(ServiceRegisterEntry entry, IReadOnlyDictionary<int, string> customerNamesById)
        {
            if (entry.CustomerId.HasValue
                && customerNamesById.TryGetValue(entry.CustomerId.Value, out var customerName)
                && !string.IsNullOrWhiteSpace(customerName))
            {
                return customerName;
            }

            var fallback = entry.Entries?
                .FirstOrDefault(f => string.Equals(f.FieldName?.Trim(), "Customer Name", StringComparison.OrdinalIgnoreCase))?
                .Value;

            return string.IsNullOrWhiteSpace(fallback) ? null : fallback;
        }

        // ─── Field Metadata Lookup ────────────────────────────────────────────────

        private record FieldMeta(string? ValueType, string? SectionName);

        private async Task<Dictionary<int, FieldMeta>> BuildFieldMetaAsync(int templateId)
        {
            var template = await _templateRepository.GetByIdAsync(templateId);
            if (template == null) return new Dictionary<int, FieldMeta>();

            return template.Headers
                .SelectMany(h => h.Fields.Select(f => new
                {
                    f.Id,
                    ValueType = f.ValueType.ToString().ToLower(),
                    SectionName = h.HeaderName
                }))
                .ToDictionary(x => x.Id, x => new FieldMeta(x.ValueType, x.SectionName));
        }
    }
}
