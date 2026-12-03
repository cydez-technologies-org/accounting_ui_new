using BillingManagementSystem.Application.Dtos.Crm;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using ClosedXML.Excel;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    public class CrmService : ICrmService
    {
        private readonly ApplicationDbContext _db;
        private readonly ITenantService _tenantService;
        private static readonly SemaphoreSlim SeedLock = new(1, 1);

        public CrmService(ApplicationDbContext db, ITenantService tenantService)
        {
            _db = db;
            _tenantService = tenantService;
        }

        private static string NormalizeMasterName(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
                return string.Empty;

            return string.Join(" ", value.Split((char[]?)null, StringSplitOptions.RemoveEmptyEntries)).Trim().ToUpperInvariant();
        }

        public async Task<object> GetLeadsAsync(int? storeId, int? stageId, int? priorityId, int? statusId, string? ownerId, string? search, DateTime? actionDateFrom, DateTime? actionDateTo, string? taskFilter, bool isAdmin, string? currentUserId, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<CrmLeadDto>() };

            var query = _db.CrmLeads
                .Where(x => x.StoreId == storeId.Value && x.IsActive)
                .AsNoTracking()
                .Include(x => x.LeadStage)
                .Include(x => x.Priority)
                .Include(x => x.Owner)
                .Include(x => x.ReferredByUser)
                .AsQueryable();

            if (stageId.HasValue)
                query = query.Where(x => x.LeadStageId == stageId.Value);

            if (priorityId.HasValue)
                query = query.Where(x => x.PriorityId == priorityId.Value);

            if (!string.IsNullOrWhiteSpace(ownerId))
                query = query.Where(x => x.OwnerId == ownerId);

            if (statusId.HasValue)
            {
                if (statusId.Value == 1) // OPEN: treat null/unset leads as open by default
                    query = query.Where(x => x.LeadStatusId == null || x.LeadStatusId == 1);
                else
                    query = query.Where(x => x.LeadStatusId == statusId.Value);
            }

            if (actionDateFrom.HasValue)
                query = query.Where(x => x.ActionDate.HasValue && x.ActionDate.Value >= actionDateFrom.Value.Date);

            if (actionDateTo.HasValue)
                query = query.Where(x => x.ActionDate.HasValue && x.ActionDate.Value < actionDateTo.Value.Date.AddDays(1));

            if (!string.IsNullOrWhiteSpace(taskFilter))
            {
                var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
                IQueryable<int> taskLeadIds;
                if (taskFilter.Equals("today", StringComparison.OrdinalIgnoreCase))
                    taskLeadIds = _db.CrmTasks.Where(t => t.StoreId == storeId.Value && t.IsActive && t.Status == CrmTaskStatus.Pending && t.ActionDate.HasValue && t.ActionDate.Value.Date == today).Select(t => t.LeadId).Distinct();
                else if (taskFilter.Equals("missed", StringComparison.OrdinalIgnoreCase))
                    taskLeadIds = _db.CrmTasks.Where(t => t.StoreId == storeId.Value && t.IsActive && t.Status == CrmTaskStatus.Pending && t.ActionDate.HasValue && t.ActionDate.Value.Date < today).Select(t => t.LeadId).Distinct();
                else
                    taskLeadIds = Enumerable.Empty<int>().AsQueryable();
                query = query.Where(x => taskLeadIds.Contains(x.Id));
            }

            if (!isAdmin && !string.IsNullOrWhiteSpace(currentUserId))
                query = query.Where(x => x.OwnerId == currentUserId);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(x => x.Name.Contains(term) || (x.Email != null && x.Email.Contains(term)) || (x.Phone != null && x.Phone.Contains(term)) || (x.Company != null && x.Company.Contains(term)));
            }

            var totalCount = await query.CountAsync();

            var leadIds = await query.OrderByDescending(x => x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => x.Id)
                .ToListAsync();

            // Latest pending task per lead
            var latestTasks = await _db.CrmTasks
                .Where(t => leadIds.Contains(t.LeadId) && t.IsActive && t.Status == CrmTaskStatus.Pending)
                .GroupBy(t => t.LeadId)
                .Select(g => g.OrderByDescending(t => t.ActionDate).ThenByDescending(t => t.CreatedAt).First())
                .ToListAsync();
            var taskMap = latestTasks.ToDictionary(t => t.LeadId);

            // Pending tasks count per lead
            var pendingCountMap = await _db.CrmTasks
                .Where(t => leadIds.Contains(t.LeadId) && t.IsActive && t.Status == CrmTaskStatus.Pending)
                .GroupBy(t => t.LeadId)
                .Select(g => new { LeadId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.LeadId, x => x.Count);

            var leads = await _db.CrmLeads
                .AsNoTracking()
                .Where(x => leadIds.Contains(x.Id))
                .Include(x => x.LeadStage)
                .Include(x => x.Priority)
                .Include(x => x.Owner)
                .Include(x => x.ReferredByUser)
                .Include(x => x.LinkedItem)
                .Include(x => x.CrmProduct)
                .ToListAsync();

            var items = leads.OrderByDescending(x => x.CreatedAt).Select(x =>
            {
                taskMap.TryGetValue(x.Id, out var task);
                pendingCountMap.TryGetValue(x.Id, out var cnt);
                return MapLeadToDto(x, task, cnt);
            }).ToList();

            return new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = items
            };
        }

        public async Task<CrmLeadDto?> GetLeadByIdAsync(int id, int? storeId, bool isAdmin, string? currentUserId)
        {
            if (!storeId.HasValue)
                return null;

            if (!isAdmin && !await CanManageLeadAsync(id, storeId, isAdmin, currentUserId))
                return null;

            var lead = await _db.CrmLeads
                .AsNoTracking()
                .Include(x => x.LeadStage)
                .Include(x => x.Priority)
                .Include(x => x.Owner)
                .Include(x => x.ReferredByUser)
                .Include(x => x.LinkedItem)
                .Include(x => x.CrmProduct)
                .FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value && x.IsActive);

            if (lead == null)
                return null;

            var pendingCount = await _db.CrmTasks.CountAsync(t => t.LeadId == id && t.IsActive && t.Status == CrmTaskStatus.Pending);
            var latestTask = await _db.CrmTasks
                .Where(t => t.LeadId == id && t.IsActive && t.Status == CrmTaskStatus.Pending)
                .OrderByDescending(t => t.ActionDate).ThenByDescending(t => t.CreatedAt)
                .FirstOrDefaultAsync();

            return MapLeadToDto(lead, latestTask, pendingCount);
        }

        public async Task<CrmLeadDto> CreateLeadAsync(CreateCrmLeadDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = storeId;
            if (!effectiveStoreId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            if (dto.LeadStageId.HasValue)
            {
                var stageExists = await _db.CrmLeadStages.AnyAsync(x => x.Id == dto.LeadStageId.Value && x.StoreId == effectiveStoreId.Value && x.IsActive);
                if (!stageExists)
                    throw new InvalidOperationException("Lead stage not found for this store.");
            }

            if (dto.LinkedItemId.HasValue)
            {
                var itemExists = await _db.Items.AnyAsync(x => x.Id == dto.LinkedItemId.Value);
                if (!itemExists)
                    throw new InvalidOperationException("Linked item not found.");
            }

            if (dto.CrmProductId.HasValue && !dto.LinkedItemId.HasValue)
            {
                var productExists = await _db.CrmProducts.AnyAsync(x => x.Id == dto.CrmProductId.Value);
                if (!productExists)
                    throw new InvalidOperationException("CRM product not found.");
            }

            if (!string.IsNullOrWhiteSpace(dto.OwnerId))
            {
                var ownerExists = await _db.Users.AnyAsync(x => x.Id == dto.OwnerId);
                if (!ownerExists)
                    throw new InvalidOperationException("Owner user not found.");
            }

            if (!string.IsNullOrWhiteSpace(dto.ReferredByUserId))
            {
                var referrerExists = await _db.Users.AnyAsync(x => x.Id == dto.ReferredByUserId);
                if (!referrerExists)
                    throw new InvalidOperationException("Referred-by user not found.");
            }

            // Fall back to the store's first active stage; coalesce 0 (no stage exists) to null to avoid an FK violation.
            var defaultStageId = dto.LeadStageId
                ?? await _db.CrmLeadStages
                    .Where(x => x.StoreId == effectiveStoreId.Value && x.IsActive)
                    .OrderBy(x => x.Order)
                    .Select(x => (int?)x.Id)
                    .FirstOrDefaultAsync();

            var entity = new CrmLead
            {
                StoreId = effectiveStoreId.Value,
                Name = dto.Name,
                Email = dto.Email,
                Phone = dto.Phone,
                WhatsAppNumber = !string.IsNullOrWhiteSpace(dto.WhatsAppNumber) ? dto.WhatsAppNumber : dto.Phone,
                CustomerType = dto.CustomerType,
                Address = dto.Address,
                City = dto.City,
                LeadSource = dto.LeadSource,
                Action = dto.Action,
                ActionDate = dto.ActionDate,
                Company = dto.Company,
                ReferredByUserId = dto.ReferredByUserId,
                LeadStageId = defaultStageId,
                PriorityId = dto.PriorityId,
                LeadStatusId = dto.LeadStatusId,
                OwnerId = dto.OwnerId,
                Notes = dto.Notes,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                IsActive = true,
                LinkedItemId = dto.LinkedItemId,
                CrmProductId = dto.LinkedItemId.HasValue ? null : dto.CrmProductId
            };

            _db.CrmLeads.Add(entity);
            await _db.SaveChangesAsync();

            // Auto-create task if action and actionDate are provided
            if (!string.IsNullOrWhiteSpace(dto.Action) && dto.ActionDate.HasValue)
            {
                var taskType = dto.Action.Trim().ToLower() switch
                {
                    "meeting" => CrmTaskType.Meeting,
                    "onsitevisit" or "on site visit" or "site visit" => CrmTaskType.OnSiteVisit,
                    "call" or "follow up" or "followup" => CrmTaskType.Call,
                    "googlemeet" or "google meet" => CrmTaskType.GoogleMeet,
                    _ => CrmTaskType.Other
                };
                var actionTime = TimeSpan.TryParse(dto.ActionTime, out var ts) ? ts : TimeSpan.Zero; // default 12:00 AM
                _db.CrmTasks.Add(new CrmTask
                {
                    LeadId = entity.Id,
                    StoreId = entity.StoreId,
                    TaskType = taskType,
                    Title = dto.Action,
                    ActionDate = dto.ActionDate.Value.Date,
                    ActionTime = actionTime,
                    Status = CrmTaskStatus.Pending,
                    AssignedToUserId = entity.OwnerId,
                    CreatedBy = userId,
                    UpdatedBy = userId,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    IsActive = true
                });
                await _db.SaveChangesAsync();
            }

            var created = await _db.CrmLeads
                .AsNoTracking()
                .Include(x => x.LeadStage).Include(x => x.Priority).Include(x => x.Owner)
                .Include(x => x.LinkedItem).Include(x => x.CrmProduct)
                .FirstAsync(x => x.Id == entity.Id);
            return MapLeadToDto(created, null, 0);
        }

        public async Task<CrmLeadDto?> UpdateLeadAsync(int id, UpdateCrmLeadDto dto, int? storeId, string? userId, bool isAdmin, string? currentUserId)
        {
            if (!storeId.HasValue)
                return null;

            if (!await CanManageLeadAsync(id, storeId, isAdmin, currentUserId))
                return null;

            var entity = await _db.CrmLeads.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null)
                return null;

            if (!string.IsNullOrWhiteSpace(dto.Name)) entity.Name = dto.Name;
            if (dto.Email != null) entity.Email = dto.Email;
            if (dto.Phone != null) entity.Phone = dto.Phone;
            if (dto.WhatsAppNumber != null) entity.WhatsAppNumber = dto.WhatsAppNumber;
            if (dto.CustomerType != null) entity.CustomerType = dto.CustomerType;
            if (dto.Address != null) entity.Address = dto.Address;
            if (dto.City != null) entity.City = dto.City;
            if (dto.LeadSource != null) entity.LeadSource = dto.LeadSource;
            if (dto.ReferredByUserId != null) entity.ReferredByUserId = dto.ReferredByUserId;
            if (dto.Action != null) entity.Action = dto.Action;
            if (dto.ActionDate.HasValue) entity.ActionDate = dto.ActionDate;
            if (dto.Company != null) entity.Company = dto.Company;
            if (dto.LeadStageId.HasValue)
            {
                var stageExists = await _db.CrmLeadStages.AnyAsync(x => x.Id == dto.LeadStageId.Value && x.StoreId == storeId.Value && x.IsActive);
                if (!stageExists)
                    throw new InvalidOperationException("Lead stage not found for this store.");

                entity.LeadStageId = dto.LeadStageId;
            }
            if (dto.PriorityId.HasValue) entity.PriorityId = dto.PriorityId;
            if (dto.LeadStatusId.HasValue) entity.LeadStatusId = dto.LeadStatusId;
            if (dto.OwnerId != null) entity.OwnerId = dto.OwnerId;
            if (dto.Notes != null) entity.Notes = dto.Notes;
            if (dto.IsActive.HasValue) entity.IsActive = dto.IsActive.Value;
            if (dto.LinkedItemId.HasValue) { entity.LinkedItemId = dto.LinkedItemId; entity.CrmProductId = null; }
            else if (dto.CrmProductId.HasValue) { entity.CrmProductId = dto.CrmProductId; entity.LinkedItemId = null; }
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _db.SaveChangesAsync();

            // If OwnerId changed, reassign all pending tasks to the new owner
            if (dto.OwnerId != null)
            {
                var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
                await _db.CrmTasks
                    .Where(x => x.LeadId == id && x.IsActive && x.Status == CrmTaskStatus.Pending)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(x => x.AssignedToUserId, dto.OwnerId)
                        .SetProperty(x => x.UpdatedBy, userId)
                        .SetProperty(x => x.UpdatedAt, now));
            }

            var updated = await _db.CrmLeads
                .AsNoTracking()
                .Include(x => x.LeadStage).Include(x => x.Priority).Include(x => x.Owner).Include(x => x.ReferredByUser)
                .Include(x => x.LinkedItem).Include(x => x.CrmProduct)
                .FirstAsync(x => x.Id == entity.Id);
            var pendingCount = await _db.CrmTasks.CountAsync(t => t.LeadId == entity.Id && t.IsActive && t.Status == CrmTaskStatus.Pending);
            var latestTask = await _db.CrmTasks
                .Where(t => t.LeadId == entity.Id && t.IsActive && t.Status == CrmTaskStatus.Pending)
                .OrderByDescending(t => t.ActionDate).ThenByDescending(t => t.CreatedAt)
                .FirstOrDefaultAsync();
            return MapLeadToDto(updated, latestTask, pendingCount);
        }

        public async Task<bool> DeleteLeadAsync(int id, int? storeId, string? userId, bool isAdmin, string? currentUserId)
        {
            if (!storeId.HasValue)
                return false;

            if (!await CanManageLeadAsync(id, storeId, isAdmin, currentUserId))
                return false;

            var entity = await _db.CrmLeads.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null)
                return false;

            entity.IsActive = false;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Deactivate all related records so they don't appear in tasks/notifications/counts
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.CrmTasks
                .Where(x => x.LeadId == id && x.IsActive)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.IsActive, false)
                    .SetProperty(x => x.UpdatedBy, userId)
                    .SetProperty(x => x.UpdatedAt, now));

            await _db.CrmLeadInteractions
                .Where(x => x.LeadId == id && x.IsActive)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.IsActive, false)
                    .SetProperty(x => x.UpdatedBy, userId)
                    .SetProperty(x => x.UpdatedAt, now));

            await _db.CrmProposals
                .Where(x => x.LeadId == id && x.IsActive)
                .ExecuteUpdateAsync(s => s
                    .SetProperty(x => x.IsActive, false)
                    .SetProperty(x => x.UpdatedBy, userId)
                    .SetProperty(x => x.UpdatedAt, now));

            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<CrmLeadDto?> CloseLeadAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmLeads.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value && x.IsActive);
            if (entity == null) return null;
            entity.LeadStatusId = 2; // CLOSE
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();
            var updated = await _db.CrmLeads.AsNoTracking()
                .Include(x => x.LeadStage).Include(x => x.Priority).Include(x => x.Owner).Include(x => x.ReferredByUser)
                .Include(x => x.LinkedItem).Include(x => x.CrmProduct)
                .FirstAsync(x => x.Id == id);
            var pendingCount = await _db.CrmTasks.CountAsync(t => t.LeadId == id && t.IsActive && t.Status == CrmTaskStatus.Pending);
            var latestTask = await _db.CrmTasks.Where(t => t.LeadId == id && t.IsActive && t.Status == CrmTaskStatus.Pending)
                .OrderByDescending(t => t.ActionDate).ThenByDescending(t => t.CreatedAt).FirstOrDefaultAsync();
            return MapLeadToDto(updated, latestTask, pendingCount);
        }

        public async Task<CrmLeadDto?> OpenLeadAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmLeads.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value && x.IsActive);
            if (entity == null) return null;
            entity.LeadStatusId = 1; // OPEN
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();
            var updated = await _db.CrmLeads.AsNoTracking()
                .Include(x => x.LeadStage).Include(x => x.Priority).Include(x => x.Owner).Include(x => x.ReferredByUser)
                .Include(x => x.LinkedItem).Include(x => x.CrmProduct)
                .FirstAsync(x => x.Id == id);
            var pendingCount = await _db.CrmTasks.CountAsync(t => t.LeadId == id && t.IsActive && t.Status == CrmTaskStatus.Pending);
            var latestTask = await _db.CrmTasks.Where(t => t.LeadId == id && t.IsActive && t.Status == CrmTaskStatus.Pending)
                .OrderByDescending(t => t.ActionDate).ThenByDescending(t => t.CreatedAt).FirstOrDefaultAsync();
            return MapLeadToDto(updated, latestTask, pendingCount);
        }

        public async Task<(CrmLeadDto lead, int customerId)?> ConvertLeadToCustomerAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmLeads
                .Include(x => x.LeadStage).Include(x => x.Priority).Include(x => x.Owner).Include(x => x.ReferredByUser)
                .FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value && x.IsActive);
            if (entity == null) return null;
            if (entity.IsConverted)
                throw new InvalidOperationException("Lead has already been converted to a customer.");
            var customer = new Customer
            {
                Name = entity.Name,
                MobileNumber = entity.Phone,
                Email = entity.Email,
                Address = entity.Address,
                Location = entity.City,
                StoreId = storeId.Value
            };
            _db.Customers.Add(customer);
            await _db.SaveChangesAsync();
            entity.IsConverted = true;
            entity.ConvertedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            entity.ConvertedCustomerId = customer.Id;
            entity.IsActive = false;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();
            return (MapLeadToDto(entity, null, 0), customer.Id);
        }

        private CrmLeadDto MapLeadToDto(CrmLead x, CrmTask? task, int pendingCount)
        {
            DateTime? actionDateTime = null;
            if (task?.ActionDate.HasValue == true)
                actionDateTime = task.ActionTime.HasValue ? task.ActionDate.Value.Date + task.ActionTime.Value : task.ActionDate.Value.Date;
            return new CrmLeadDto
            {
                Id = x.Id, StoreId = x.StoreId, Name = x.Name, Email = x.Email, Phone = x.Phone,
                WhatsAppNumber = x.WhatsAppNumber, CustomerType = x.CustomerType, Address = x.Address,
                City = x.City, LeadSource = x.LeadSource, ReferredByUserId = x.ReferredByUserId,
                ReferredByName = x.ReferredByUser != null ? x.ReferredByUser.FullName ?? x.ReferredByUser.UserName : null,
                Action = task != null ? task.TaskType.ToString() : x.Action,
                ActionDate = actionDateTime ?? x.ActionDate,
                ActionTime = task?.ActionTime.HasValue == true ? task.ActionTime.Value.ToString(@"hh\:mm") : null,
                Company = x.Company,
                LeadStageId = x.LeadStageId, LeadStageName = x.LeadStage?.StageName,
                PriorityId = x.PriorityId, PriorityName = x.Priority?.PriorityName,
                LeadStatusId = x.LeadStatusId, LeadStatusName = x.LeadStatusId == 1 ? "OPEN" : x.LeadStatusId == 2 ? "CLOSE" : null,
                OwnerId = x.OwnerId, OwnerName = x.Owner != null ? x.Owner.FullName ?? x.Owner.UserName : null,
                Notes = x.Notes, CreatedBy = x.CreatedBy, CreatedAt = x.CreatedAt,
                UpdatedBy = x.UpdatedBy, UpdatedAt = x.UpdatedAt, IsActive = x.IsActive,
                PendingTasksCount = pendingCount,
                IsConverted = x.IsConverted, ConvertedAt = x.ConvertedAt, ConvertedCustomerId = x.ConvertedCustomerId,
                LinkedItemId = x.LinkedItemId,
                CrmProductId = x.CrmProductId,
                ProductName = x.LinkedItemId.HasValue ? x.LinkedItem?.ItemName
                    : x.CrmProductId.HasValue ? x.CrmProduct?.ProductName : null,
                ProductDescription = x.CrmProductId.HasValue ? x.CrmProduct?.Description : null,
                ProductAmount = x.LinkedItemId.HasValue ? x.LinkedItem?.SalesRate
                    : x.CrmProductId.HasValue ? x.CrmProduct?.Amount : null
            };
        }

        public async Task<CrmLeadImportResultDto> ImportLeadsAsync(Stream fileStream, int? storeId, string? userId)
        {
            var result = new CrmLeadImportResultDto();

            if (!storeId.HasValue)
            {
                result.Errors.Add("StoreId is required.");
                return result;
            }

            var defaultStageId = await _db.CrmLeadStages
                .Where(x => x.StoreId == storeId.Value && x.IsActive)
                .OrderBy(x => x.Order)
                .Select(x => x.Id)
                .FirstOrDefaultAsync();

            using var ms = new MemoryStream();
            await fileStream.CopyToAsync(ms);
            ms.Position = 0;

            using var workbook = new ClosedXML.Excel.XLWorkbook(ms);
            var worksheet = workbook.Worksheets.First();
            var allRows = worksheet.RowsUsed().ToList();
            if (allRows.Count < 2)
            {
                result.Errors.Add("No data rows found in the Excel file.");
                return result;
            }

            // Build header map: normalized header name -> column index
            var headerRow = allRows[0];
            var headers = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            foreach (var cell in headerRow.CellsUsed())
            {
                var key = cell.GetString().Trim()
                    .Replace(" ", "").Replace("_", "").Replace("-", "").ToLower();
                if (!string.IsNullOrEmpty(key))
                    headers[key] = cell.Address.ColumnNumber;
            }

            int Col(params string[] aliases)
            {
                foreach (var a in aliases)
                {
                    var normalized = a.Replace(" ", "").Replace("_", "").Replace("-", "").ToLower();
                    if (headers.TryGetValue(normalized, out var colIdx)) return colIdx;
                }
                return -1;
            }

            string CellVal(IXLRow row, params string[] aliases)
            {
                var col = Col(aliases);
                return col == -1 ? string.Empty : row.Cell(col).GetString().Trim();
            }

            var dataRows = allRows.Skip(1).ToList();

            // Resolve stage IDs by name
            var stages = await _db.CrmLeadStages
                .Where(x => x.StoreId == storeId.Value && x.IsActive)
                .Select(x => new { x.Id, x.StageName })
                .ToListAsync();

            foreach (var row in dataRows)
            {
                var name = CellVal(row, "Customer Name", "Name", "CustomerName");
                if (string.IsNullOrWhiteSpace(name))
                {
                    result.Skipped++;
                    continue;
                }

                var phone        = CellVal(row, "Mobile Number", "Phone", "MobileNumber", "Mobile");
                var whatsApp     = CellVal(row, "WhatsApp Number", "WhatsApp", "WhatsAppNumber");
                var company      = CellVal(row, "Company Name", "Company", "CompanyName");
                var customerType = CellVal(row, "Customer", "Customer Type", "CustomerType", "Type");
                var address      = CellVal(row, "Address");
                var city         = CellVal(row, "City");
                var leadSource   = CellVal(row, "Lead Source", "LeadSource", "Source");
                var leadStatus   = CellVal(row, "Lead Status", "LeadStatus", "Status");
                var action       = CellVal(row, "Action");
                var followUpRaw  = CellVal(row, "Action Date", "Next Follow-up Date", "Next Followup Date", "FollowUpDate", "NextFollowUpDate", "Follow Up Date");
                var remarks      = CellVal(row, "Remarks", "Notes");

                DateTime? followUpDate = null;
                if (!string.IsNullOrWhiteSpace(followUpRaw))
                {
                    // Try reading as a date cell first
                    var col = Col("Action Date", "Next Follow-up Date", "Next Followup Date", "FollowUpDate", "NextFollowUpDate", "Follow Up Date", "Action");
                    if (col != -1 && row.Cell(col).DataType == ClosedXML.Excel.XLDataType.DateTime)
                        followUpDate = row.Cell(col).GetDateTime();
                    else if (DateTime.TryParse(followUpRaw, out var parsedDate))
                        followUpDate = parsedDate;
                }

                var stageId = stages.FirstOrDefault(s =>
                    string.Equals(s.StageName, leadStatus, StringComparison.OrdinalIgnoreCase))?.Id ?? defaultStageId;

                var entity = new CrmLead
                {
                    StoreId = storeId.Value,
                    Name = name,
                    Phone = string.IsNullOrWhiteSpace(phone) ? null : phone,
                    WhatsAppNumber = string.IsNullOrWhiteSpace(whatsApp) ? null : whatsApp,
                    Company = string.IsNullOrWhiteSpace(company) ? null : company,
                    CustomerType = string.IsNullOrWhiteSpace(customerType) ? null : customerType,
                    Address = string.IsNullOrWhiteSpace(address) ? null : address,
                    City = string.IsNullOrWhiteSpace(city) ? null : city,
                    LeadSource = string.IsNullOrWhiteSpace(leadSource) ? null : leadSource,
                    Action = string.IsNullOrWhiteSpace(action) ? null : action,
                    ActionDate = followUpDate,
                    Notes = string.IsNullOrWhiteSpace(remarks) ? null : remarks,
                    LeadStageId = stageId == 0 ? null : stageId,
                    OwnerId = userId,
                    CreatedBy = userId,
                    UpdatedBy = userId,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    IsActive = true
                };

                _db.CrmLeads.Add(entity);
                result.Imported++;
            }

            if (result.Imported > 0)
            {
                await _db.SaveChangesAsync();

                // Auto-create tasks for leads that have an action + action date
                var leadsWithAction = _db.CrmLeads.Local
                    .Where(x => x.StoreId == storeId.Value && !string.IsNullOrWhiteSpace(x.Action) && x.ActionDate.HasValue)
                    .ToList();

                foreach (var lead in leadsWithAction)
                {
                    var taskType = lead.Action!.Trim().ToLower() switch
                    {
                        "meeting" => CrmTaskType.Meeting,
                        "onsitevisit" or "on site visit" or "site visit" => CrmTaskType.OnSiteVisit,
                        "googlemeet" or "google meet" => CrmTaskType.GoogleMeet,
                        _ => CrmTaskType.Call
                    };

                    _db.CrmTasks.Add(new CrmTask
                    {
                        LeadId = lead.Id,
                        StoreId = storeId.Value,
                        TaskType = taskType,
                        Title = lead.Action,
                        ActionDate = lead.ActionDate,
                        Status = CrmTaskStatus.Pending,
                        CreatedBy = userId,
                        UpdatedBy = userId,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        IsActive = true
                    });
                }

                if (leadsWithAction.Any())
                    await _db.SaveChangesAsync();
            }

            return result;
        }

        public async Task<List<CrmLeadStageDto>> GetLeadStagesAsync(int? storeId)
        {
            if (!storeId.HasValue)
                return new List<CrmLeadStageDto>();

            var records = await _db.CrmLeadStages
                .AsNoTracking()
                .Where(x => x.StoreId == storeId.Value && x.IsActive)
                .OrderBy(x => x.Order)
                .Select(x => new CrmLeadStageDto
                {
                    Id = x.Id,
                    StoreId = x.StoreId,
                    StageName = x.StageName,
                    Order = x.Order,
                    IsActive = x.IsActive,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt
                }).ToListAsync();

            return records
                .GroupBy(x => NormalizeMasterName(x.StageName))
                .Select(g => g.OrderBy(x => x.Order).ThenBy(x => x.Id).First())
                .OrderBy(x => x.Order)
                .ThenBy(x => x.Id)
                .ToList();
        }

        public async Task<CrmLeadStageDto> CreateLeadStageAsync(CreateCrmLeadStageDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            var normalizedStageName = dto.StageName.Trim().ToUpperInvariant();
            var existing = await _db.CrmLeadStages
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.StoreId == effectiveStoreId.Value && x.StageName.ToUpper() == normalizedStageName);

            if (existing != null)
            {
                return new CrmLeadStageDto
                {
                    Id = existing.Id,
                    StoreId = existing.StoreId,
                    StageName = existing.StageName,
                    Order = existing.Order,
                    IsActive = existing.IsActive,
                    CreatedBy = existing.CreatedBy,
                    CreatedAt = existing.CreatedAt,
                    UpdatedBy = existing.UpdatedBy,
                    UpdatedAt = existing.UpdatedAt
                };
            }

            var maxOrder = await _db.CrmLeadStages
                .Where(x => x.StoreId == effectiveStoreId.Value)
                .Select(x => (int?)x.Order)
                .MaxAsync() ?? 0;

            var entity = new CrmLeadStage
            {
                StoreId = effectiveStoreId.Value,
                StageName = dto.StageName,
                Order = maxOrder + 1,
                IsActive = true,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            _db.CrmLeadStages.Add(entity);
            await _db.SaveChangesAsync();

            return new CrmLeadStageDto
            {
                Id = entity.Id,
                StoreId = entity.StoreId,
                StageName = entity.StageName,
                Order = entity.Order,
                IsActive = entity.IsActive,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<CrmLeadStageDto?> UpdateLeadStageAsync(int id, UpdateCrmLeadStageDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue)
                return null;

            var entity = await _db.CrmLeadStages.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null)
                return null;

            if (!string.IsNullOrWhiteSpace(dto.StageName)) entity.StageName = dto.StageName;
            if (dto.IsActive.HasValue) entity.IsActive = dto.IsActive.Value;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();

            return new CrmLeadStageDto
            {
                Id = entity.Id,
                StoreId = entity.StoreId,
                StageName = entity.StageName,
                Order = entity.Order,
                IsActive = entity.IsActive,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<List<CrmLeadPriorityDto>> GetLeadPrioritiesAsync(int? storeId)
        {
            if (!storeId.HasValue)
                return new List<CrmLeadPriorityDto>();

            var records = await _db.CrmLeadPriorities
                .AsNoTracking()
                .Where(x => x.StoreId == storeId.Value && x.IsActive)
                .OrderBy(x => x.Order)
                .Select(x => new CrmLeadPriorityDto
                {
                    Id = x.Id,
                    StoreId = x.StoreId,
                    PriorityName = x.PriorityName,
                    IsActive = x.IsActive,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt
                }).ToListAsync();

            return records
                .GroupBy(x => NormalizeMasterName(x.PriorityName))
                .Select(g => g.OrderBy(x => x.Id).First())
                .OrderBy(x => x.PriorityName)
                .ThenBy(x => x.Id)
                .ToList();
        }

        public async Task<CrmLeadPriorityDto> CreateLeadPriorityAsync(CreateCrmLeadPriorityDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            var normalizedName = NormalizeMasterName(dto.PriorityName);
            var existing = await _db.CrmLeadPriorities
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.StoreId == effectiveStoreId.Value && x.PriorityName.ToUpper() == normalizedName);

            if (existing != null)
            {
                return new CrmLeadPriorityDto
                {
                    Id = existing.Id,
                    StoreId = existing.StoreId,
                    PriorityName = existing.PriorityName,
                    IsActive = existing.IsActive,
                    CreatedBy = existing.CreatedBy,
                    CreatedAt = existing.CreatedAt,
                    UpdatedBy = existing.UpdatedBy,
                    UpdatedAt = existing.UpdatedAt
                };
            }

            var entity = new CrmLeadPriority
            {
                StoreId = effectiveStoreId.Value,
                PriorityName = dto.PriorityName,
                IsActive = true,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            _db.CrmLeadPriorities.Add(entity);
            await _db.SaveChangesAsync();

            return new CrmLeadPriorityDto
            {
                Id = entity.Id,
                StoreId = entity.StoreId,
                PriorityName = entity.PriorityName,
                IsActive = entity.IsActive,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<CrmLeadPriorityDto?> UpdateLeadPriorityAsync(int id, UpdateCrmLeadPriorityDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmLeadPriorities.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return null;
            if (!string.IsNullOrWhiteSpace(dto.PriorityName)) entity.PriorityName = dto.PriorityName;
            if (dto.IsActive.HasValue) entity.IsActive = dto.IsActive.Value;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();
            return new CrmLeadPriorityDto { Id = entity.Id, StoreId = entity.StoreId, PriorityName = entity.PriorityName, IsActive = entity.IsActive, CreatedBy = entity.CreatedBy, CreatedAt = entity.CreatedAt, UpdatedBy = entity.UpdatedBy, UpdatedAt = entity.UpdatedAt };
        }

        public async Task<bool> DeleteLeadPriorityAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return false;
            var entity = await _db.CrmLeadPriorities.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return false;
            _db.CrmLeadPriorities.Remove(entity);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<bool> DeleteLeadStageAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return false;
            var entity = await _db.CrmLeadStages.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return false;
            _db.CrmLeadStages.Remove(entity);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<List<CrmLeadStatusDto>> GetLeadStatusesAsync(int? storeId)
        {
            return await Task.FromResult(new List<CrmLeadStatusDto>
            {
                new CrmLeadStatusDto { Id = 1, StatusName = "OPEN", Order = 1, IsActive = true },
                new CrmLeadStatusDto { Id = 2, StatusName = "CLOSE", Order = 2, IsActive = true }
            });
        }

        public async Task<CrmLeadStatusDto> CreateLeadStatusAsync(CreateCrmLeadStatusDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue) throw new InvalidOperationException("StoreId is required.");
            var normalizedName = NormalizeMasterName(dto.StatusName);
            var existing = await _db.CrmLeadStatuses.AsNoTracking().FirstOrDefaultAsync(x => x.StoreId == effectiveStoreId.Value && x.StatusName.ToUpper() == normalizedName);
            if (existing != null)
                return new CrmLeadStatusDto { Id = existing.Id, StoreId = existing.StoreId, StatusName = existing.StatusName, Order = existing.Order, IsActive = existing.IsActive, CreatedBy = existing.CreatedBy, CreatedAt = existing.CreatedAt, UpdatedBy = existing.UpdatedBy, UpdatedAt = existing.UpdatedAt };
            var maxOrder = await _db.CrmLeadStatuses
                .Where(x => x.StoreId == effectiveStoreId.Value)
                .Select(x => (int?)x.Order)
                .MaxAsync() ?? 0;
            var entity = new CrmLeadStatus { StoreId = effectiveStoreId.Value, StatusName = dto.StatusName, Order = maxOrder + 1, IsActive = true, CreatedBy = userId, UpdatedBy = userId, CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()), UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()) };
            _db.CrmLeadStatuses.Add(entity);
            await _db.SaveChangesAsync();
            return new CrmLeadStatusDto { Id = entity.Id, StoreId = entity.StoreId, StatusName = entity.StatusName, Order = entity.Order, IsActive = entity.IsActive, CreatedBy = entity.CreatedBy, CreatedAt = entity.CreatedAt, UpdatedBy = entity.UpdatedBy, UpdatedAt = entity.UpdatedAt };
        }

        public async Task<CrmLeadStatusDto?> UpdateLeadStatusAsync(int id, UpdateCrmLeadStatusDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmLeadStatuses.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return null;
            if (!string.IsNullOrWhiteSpace(dto.StatusName)) entity.StatusName = dto.StatusName;
            if (dto.IsActive.HasValue) entity.IsActive = dto.IsActive.Value;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();
            return new CrmLeadStatusDto { Id = entity.Id, StoreId = entity.StoreId, StatusName = entity.StatusName, Order = entity.Order, IsActive = entity.IsActive, CreatedBy = entity.CreatedBy, CreatedAt = entity.CreatedAt, UpdatedBy = entity.UpdatedBy, UpdatedAt = entity.UpdatedAt };
        }

        public async Task<bool> DeleteLeadStatusAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return false;
            var entity = await _db.CrmLeadStatuses.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return false;
            _db.CrmLeadStatuses.Remove(entity);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<object> GetLeadInteractionsAsync(int leadId, int? storeId, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<CrmLeadInteractionDto>() };

            var query = _db.CrmLeadInteractions
                .AsNoTracking()
                .Where(x => x.LeadId == leadId && x.StoreId == storeId.Value && x.IsActive)
                .OrderByDescending(x => x.CreatedAt);

            var totalCount = await query.CountAsync();

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new CrmLeadInteractionDto
                {
                    Id = x.Id,
                    LeadId = x.LeadId,
                    StoreId = x.StoreId,
                    InteractionType = x.InteractionType.ToString(),
                    Duration = x.Duration,
                    Notes = x.Notes,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt,
                    IsActive = x.IsActive
                }).ToListAsync();

            return new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = items
            };
        }

        public async Task<CrmLeadInteractionDto> CreateLeadInteractionAsync(CreateCrmLeadInteractionDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue || !dto.LeadId.HasValue)
                throw new InvalidOperationException("LeadId and StoreId are required.");

            if (!Enum.TryParse<CrmLeadInteractionType>(dto.InteractionType, true, out var interactionType))
                throw new InvalidOperationException("InteractionType must be Call, Note, WhatsApp, SMS, or Email.");

            var entity = new CrmLeadInteraction
            {
                LeadId = dto.LeadId.Value,
                StoreId = effectiveStoreId.Value,
                InteractionType = interactionType,
                Duration = dto.Duration,
                Notes = dto.Notes,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                IsActive = true
            };

            _db.CrmLeadInteractions.Add(entity);
            await _db.SaveChangesAsync();

            return new CrmLeadInteractionDto
            {
                Id = entity.Id,
                LeadId = entity.LeadId,
                StoreId = entity.StoreId,
                InteractionType = entity.InteractionType.ToString(),
                Duration = entity.Duration,
                Notes = entity.Notes,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt,
                IsActive = entity.IsActive
            };
        }

        public async Task<CrmLeadInteractionDto?> UpdateLeadInteractionAsync(int id, UpdateCrmLeadInteractionDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;

            var entity = await _db.CrmLeadInteractions
                .FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value && x.IsActive);
            if (entity == null) return null;

            if (!string.IsNullOrWhiteSpace(dto.InteractionType))
            {
                if (!Enum.TryParse<CrmLeadInteractionType>(dto.InteractionType, true, out var interactionType))
                    throw new InvalidOperationException("InteractionType must be Call, Note, WhatsApp, SMS, or Email.");
                entity.InteractionType = interactionType;
            }
            if (dto.Duration.HasValue) entity.Duration = dto.Duration;
            if (dto.Notes != null) entity.Notes = dto.Notes;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _db.SaveChangesAsync();

            return new CrmLeadInteractionDto
            {
                Id = entity.Id,
                LeadId = entity.LeadId,
                StoreId = entity.StoreId,
                InteractionType = entity.InteractionType.ToString(),
                Duration = entity.Duration,
                Notes = entity.Notes,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt,
                IsActive = entity.IsActive
            };
        }

        public async Task<object> GetTasksAsync(int leadId, int? storeId, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<CrmTaskDto>() };

            var query = _db.CrmTasks
                .AsNoTracking()
                .Where(x => x.LeadId == leadId && x.StoreId == storeId.Value && x.IsActive)
                .OrderByDescending(x => x.CreatedAt);

            var totalCount = await query.CountAsync();

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new CrmTaskDto
                {
                    Id = x.Id,
                    LeadId = x.LeadId,
                    StoreId = x.StoreId,
                    TaskType = x.TaskType.ToString(),
                    Title = x.Title,
                    Description = x.Description,
                    Notes = x.Notes,
                    ActionDate = x.ActionDate,
                    ActionTime = x.ActionTime.HasValue ? x.ActionTime.Value.ToString(@"hh\:mm") : null,
                    Status = x.Status.ToString(),
                    AssignedToUserId = x.AssignedToUserId,
                    AssignedToUserName = x.AssignedToUser != null ? x.AssignedToUser.FullName ?? x.AssignedToUser.UserName : null,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt,
                    IsActive = x.IsActive
                }).ToListAsync();

            return new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = items
            };
        }

        public async Task<CrmTaskDto> CreateTaskAsync(CreateCrmTaskDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue || !dto.LeadId.HasValue)
                throw new InvalidOperationException("LeadId and StoreId are required.");

            if (!Enum.TryParse<CrmTaskType>(dto.TaskType, true, out var taskType))
                throw new InvalidOperationException("TaskType must be Meeting, OnSiteVisit, Call, or GoogleMeet.");

            if (!Enum.TryParse<CrmTaskStatus>(dto.Status, true, out var status))
                throw new InvalidOperationException("Status must be Pending, InProgress, Completed, or Cancelled.");

            var entity = new CrmTask
            {
                LeadId = dto.LeadId.Value,
                StoreId = effectiveStoreId.Value,
                TaskType = taskType,
                Title = dto.Title,
                Description = dto.Description,
                Notes = dto.Notes,
                ActionDate = dto.ActionDate,
                ActionTime = string.IsNullOrWhiteSpace(dto.ActionTime) ? null : TimeSpan.TryParse(dto.ActionTime, out var ts) ? ts : null,
                Status = status,
                AssignedToUserId = dto.AssignedToUserId,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                IsActive = true
            };

            _db.CrmTasks.Add(entity);
            await _db.SaveChangesAsync();

            return new CrmTaskDto
            {
                Id = entity.Id,
                LeadId = entity.LeadId,
                StoreId = entity.StoreId,
                TaskType = entity.TaskType.ToString(),
                Title = entity.Title,
                Description = entity.Description,
                Notes = entity.Notes,
                ActionDate = entity.ActionDate,
                ActionTime = entity.ActionTime.HasValue ? entity.ActionTime.Value.ToString(@"hh\:mm") : null,
                Status = entity.Status.ToString(),
                AssignedToUserId = entity.AssignedToUserId,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt,
                IsActive = entity.IsActive
            };
        }

        public async Task<CrmTaskDto?> UpdateTaskAsync(int id, UpdateCrmTaskDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue)
                return null;

            var entity = await _db.CrmTasks.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null)
                return null;

            if (!string.IsNullOrWhiteSpace(dto.TaskType) && Enum.TryParse<CrmTaskType>(dto.TaskType, true, out var taskType))
                entity.TaskType = taskType;
            if (dto.Title != null) entity.Title = dto.Title;
            if (dto.Description != null) entity.Description = dto.Description;
            if (dto.Notes != null) entity.Notes = dto.Notes;
            if (dto.ActionDate.HasValue) entity.ActionDate = dto.ActionDate;
            if (dto.ActionTime != null) entity.ActionTime = string.IsNullOrWhiteSpace(dto.ActionTime) ? null : TimeSpan.TryParse(dto.ActionTime, out var ts) ? ts : null;
            if (!string.IsNullOrWhiteSpace(dto.Status) && Enum.TryParse<CrmTaskStatus>(dto.Status, true, out var status))
                entity.Status = status;
            if (dto.AssignedToUserId != null) entity.AssignedToUserId = dto.AssignedToUserId;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();

            return new CrmTaskDto
            {
                Id = entity.Id,
                LeadId = entity.LeadId,
                StoreId = entity.StoreId,
                TaskType = entity.TaskType.ToString(),
                Title = entity.Title,
                Description = entity.Description,
                Notes = entity.Notes,
                ActionDate = entity.ActionDate,
                ActionTime = entity.ActionTime.HasValue ? entity.ActionTime.Value.ToString(@"hh\:mm") : null,
                Status = entity.Status.ToString(),
                AssignedToUserId = entity.AssignedToUserId,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt,
                IsActive = entity.IsActive
            };
        }

        public async Task<bool> DeleteTaskAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue)
                return false;

            var entity = await _db.CrmTasks.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null)
                return false;

            entity.IsActive = false;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<CompleteCrmTaskResultDto?> CompleteTaskAsync(int id, CompleteCrmTaskDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue)
                return null;

            var entity = await _db.CrmTasks.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null)
                return null;

            var nextAction = (dto.NextAction ?? string.Empty).Trim();
            var isRescheduled = nextAction.Equals("Rescheduled", StringComparison.OrdinalIgnoreCase)
                || nextAction.Equals("Resheduled", StringComparison.OrdinalIgnoreCase);
            var isClosed = nextAction.Equals("Closed", StringComparison.OrdinalIgnoreCase);
            var isRejected = nextAction.Equals("Rejected", StringComparison.OrdinalIgnoreCase);

            if (!isRescheduled && !isRejected && !isClosed)
                throw new InvalidOperationException("NextAction must be Rescheduled, Rejected, or Closed.");

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            entity.Status = CrmTaskStatus.Completed;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = now;

            CrmTask? nextTask = null;

            if (isRescheduled)
            {
                if (!dto.NextActionDate.HasValue)
                    throw new InvalidOperationException("NextActionDate is required when rescheduling.");

                var normalizedType = (dto.NextActionTaskType ?? string.Empty).Replace(" ", string.Empty);
                if (!Enum.TryParse<CrmTaskType>(normalizedType, true, out var nextType))
                    throw new InvalidOperationException("NextActionTaskType must be Meeting, OnSiteVisit, Call, GoogleMeet, or Other.");

                nextTask = new CrmTask
                {
                    LeadId = entity.LeadId,
                    StoreId = entity.StoreId,
                    TaskType = nextType,
                    Title = BuildRescheduledTitle(entity.Title),
                    Description = entity.Description,
                    Notes = string.IsNullOrWhiteSpace(dto.NextActionRemark) ? null : dto.NextActionRemark.Trim(),
                    ActionDate = dto.NextActionDate,
                    ActionTime = string.IsNullOrWhiteSpace(dto.NextActionTime) ? null : TimeSpan.TryParse(dto.NextActionTime, out var ts) ? ts : null,
                    Status = CrmTaskStatus.Pending,
                    AssignedToUserId = entity.AssignedToUserId,
                    CreatedBy = userId,
                    UpdatedBy = userId,
                    CreatedAt = now,
                    UpdatedAt = now,
                    IsActive = true
                };
                _db.CrmTasks.Add(nextTask);
            }

            // Auto-log the completed task as a lead interaction
            Enum.TryParse<CrmLeadInteractionType>(entity.TaskType.ToString(), true, out var interactionType);
            var interaction = new CrmLeadInteraction
            {
                LeadId = entity.LeadId,
                StoreId = entity.StoreId,
                InteractionType = interactionType,
                Duration = null,
                Notes = "Automatic log from task",
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = now,
                UpdatedAt = now,
                IsActive = true
            };
            _db.CrmLeadInteractions.Add(interaction);

            await _db.SaveChangesAsync();

            return new CompleteCrmTaskResultDto
            {
                CompletedTask = MapTask(entity),
                NextTask = nextTask == null ? null : MapTask(nextTask),
                LoggedInteraction = MapInteraction(interaction)
            };
        }

        private static string BuildRescheduledTitle(string? currentTitle)
        {
            const string prefix = "Rescheduled_";
            var title = currentTitle ?? string.Empty;
            var baseTitle = title;
            var nextIndex = 1;

            if (title.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
            {
                var dash = title.IndexOf('-');
                if (dash > prefix.Length &&
                    int.TryParse(title.Substring(prefix.Length, dash - prefix.Length), out var n))
                {
                    nextIndex = n + 1;
                    baseTitle = title.Substring(dash + 1);
                }
            }

            return string.IsNullOrWhiteSpace(baseTitle)
                ? $"{prefix}{nextIndex}"
                : $"{prefix}{nextIndex}-{baseTitle}";
        }

        private static CrmLeadInteractionDto MapInteraction(CrmLeadInteraction x) => new()
        {
            Id = x.Id,
            LeadId = x.LeadId,
            StoreId = x.StoreId,
            InteractionType = x.InteractionType.ToString(),
            Duration = x.Duration,
            Notes = x.Notes,
            CreatedBy = x.CreatedBy,
            CreatedAt = x.CreatedAt,
            UpdatedBy = x.UpdatedBy,
            UpdatedAt = x.UpdatedAt,
            IsActive = x.IsActive
        };

        private static CrmTaskDto MapTask(CrmTask x) => new()
        {
            Id = x.Id,
            LeadId = x.LeadId,
            StoreId = x.StoreId,
            TaskType = x.TaskType.ToString(),
            Title = x.Title,
            Description = x.Description,
            Notes = x.Notes,
            ActionDate = x.ActionDate,
            ActionTime = x.ActionTime.HasValue ? x.ActionTime.Value.ToString(@"hh\:mm") : null,
            Status = x.Status.ToString(),
            AssignedToUserId = x.AssignedToUserId,
            CreatedBy = x.CreatedBy,
            CreatedAt = x.CreatedAt,
            UpdatedBy = x.UpdatedBy,
            UpdatedAt = x.UpdatedAt,
            IsActive = x.IsActive
        };

        public async Task<object> GetProposalsAsync(int leadId, int? storeId, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<CrmProposalDto>() };

            var query = _db.CrmProposals
                .AsNoTracking()
                .Where(x => x.LeadId == leadId && x.StoreId == storeId.Value && x.IsActive)
                .OrderByDescending(x => x.CreatedAt);

            var totalCount = await query.CountAsync();

            var items = await query
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Include(x => x.ProposalStage)
                .Include(x => x.Items)
                .Include(x => x.Lead)
                .Select(x => new CrmProposalDto
                {
                    Id = x.Id,
                    LeadId = x.LeadId,
                    LeadName = x.Lead != null ? x.Lead.Name : null,
                    StoreId = x.StoreId,
                    ProposalNumber = x.ProposalNumber,
                    ProposalName = x.ProposalName,
                    ProposalStageId = x.ProposalStageId,
                    ProposalStageName = x.ProposalStage != null ? x.ProposalStage.StageName : null,
                    ExpectedAmount = x.ExpectedAmount,

                    ExpectedClosingDate = x.ExpectedClosingDate,
                    Description = x.Description,
                    RevisionNumber = x.RevisionNumber,
                    ParentProposalId = x.ParentProposalId,
                    IsRevision = x.ParentProposalId.HasValue,
                    IsRevised = _db.CrmProposals.Any(p => p.IsActive && p.RevisionNumber > x.RevisionNumber && (p.ParentProposalId == x.Id || (x.ParentProposalId != null && p.ParentProposalId == x.ParentProposalId))),
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt,
                    IsActive = x.IsActive,
                    TermsAndConditions = x.TermsAndConditions,
                    Items = x.Items.Select(i => new CrmProposalItemDto
                    {
                        Id = i.Id,
                        ItemId = i.ItemId,
                        ItemName = i.ItemName,
                        VariantId = i.VariantId,
                        Quantity = i.Quantity,
                        Rate = i.Rate,
                        Tax = i.Tax,
                        Amount = i.Amount,
                        Remarks = i.Remarks,
                        Mrp = i.Mrp,
                        SalesRate = i.Item != null ? i.Item.SalesRate : 0,
                        ItemRemarks = i.Item != null ? i.Item.Remarks : null
                    }).ToList()
                }).ToListAsync();

            return new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = items
            };
        }

        private async Task<string> GenerateProposalNumberAsync(int storeId, int proposalId)
        {
            var setting = await _db.CrmProposalSettings.AsNoTracking().FirstOrDefaultAsync(x => x.StoreId == storeId);
            var prefix = setting?.Prefix?.Trim();
            var suffix = setting?.Suffix?.Trim();
            var count = await _db.CrmProposals.CountAsync(x => x.StoreId == storeId && x.IsActive);

            if (!string.IsNullOrEmpty(prefix) && !string.IsNullOrEmpty(suffix))
            {
                // suffix is a starting number (e.g. 1002) → PR-1002, PR-1003, PR-1004...
                if (int.TryParse(suffix, out int suffixStart))
                    return $"{prefix}-{suffixStart + count - 1}";
                // suffix is text → PR-1-ABC, PR-2-ABC...
                return $"{prefix}-{count}-{suffix}";
            }
            if (!string.IsNullOrEmpty(prefix))
                return $"{prefix}-{count}";
            if (!string.IsNullOrEmpty(suffix))
            {
                if (int.TryParse(suffix, out int suffixStart))
                    return $"{suffixStart + count - 1}";
                return $"{count}-{suffix}";
            }
            return $"PROP-{count}";
        }

        private static CrmProposalDto MapProposalToDto(CrmProposal entity, string? stageName, string? leadName = null, bool isRevised = false)
        {
            return new CrmProposalDto
            {
                Id = entity.Id,
                LeadId = entity.LeadId,
                LeadName = leadName,
                StoreId = entity.StoreId,
                ProposalNumber = entity.ProposalNumber,
                ProposalName = entity.ProposalName,
                ProposalStageId = entity.ProposalStageId,
                ProposalStageName = stageName,
                ExpectedAmount = entity.ExpectedAmount,
                ExpectedClosingDate = entity.ExpectedClosingDate,
                Description = entity.Description,
                RevisionNumber = entity.RevisionNumber,
                ParentProposalId = entity.ParentProposalId,
                IsRevision = entity.ParentProposalId.HasValue,
                IsRevised = isRevised,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt,
                IsActive = entity.IsActive,
                TermsAndConditions = entity.TermsAndConditions,
                Items = entity.Items.Select(i => new CrmProposalItemDto
                {
                    Id = i.Id,
                    ItemId = i.ItemId,
                    ItemName = i.ItemName,
                    VariantId = i.VariantId,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    Remarks = i.Remarks,
                    Mrp = i.Mrp,
                    SalesRate = i.Item?.SalesRate ?? 0,
                    ItemRemarks = i.Item?.Remarks
                }).ToList()
            };
        }

        public async Task<CrmProposalDto> CreateProposalAsync(CreateCrmProposalDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue || !dto.LeadId.HasValue)
                throw new InvalidOperationException("LeadId and StoreId are required.");

            var entity = new CrmProposal
            {
                LeadId = dto.LeadId.Value,
                StoreId = effectiveStoreId.Value,
                ProposalName = dto.ProposalName,
                ProposalTitle = dto.ProposalTitle,
                ProposalStageId = dto.ProposalStageId,
                SubTotal = dto.SubTotal,
                TaxAmount = dto.TaxAmount,
                GrandTotal = dto.GrandTotal,
                ExpectedAmount = dto.ExpectedAmount,
                ExpectedClosingDate = dto.ExpectedClosingDate,
                Description = dto.Description,
                RevisionNumber = 0,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                TermsAndConditions = dto.TermsAndConditions,
                IsActive = true
            };

            _db.CrmProposals.Add(entity);
            await _db.SaveChangesAsync();

            // Generate number using the proposal's actual ID (now known after save)
            entity.ProposalNumber = await GenerateProposalNumberAsync(effectiveStoreId.Value, entity.Id);
            await _db.SaveChangesAsync();

            if (dto.Items?.Count > 0)
            {
                var proposalItems = dto.Items.Select(i => new CrmProposalItem
                {
                    ProposalId = entity.Id,
                    StoreId = effectiveStoreId.Value,
                    ItemId = i.ItemId,
                    VariantId = i.VariantId,
                    ItemName = i.ItemName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    Mrp = i.Mrp,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    Remarks = i.Remarks
                }).ToList();
                _db.CrmProposalItems.AddRange(proposalItems);
                await _db.SaveChangesAsync();
                entity.Items = await _db.CrmProposalItems.Include(i => i.Item).Where(x => x.ProposalId == entity.Id).ToListAsync();
            }

            var stageName = entity.ProposalStageId.HasValue
                ? await _db.CrmProposalStages.Where(s => s.Id == entity.ProposalStageId.Value).Select(s => s.StageName).FirstOrDefaultAsync()
                : null;

            return MapProposalToDto(entity, stageName);
        }

        public async Task<CrmProposalDto?> UpdateProposalAsync(int id, UpdateCrmProposalDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;

            var entity = await _db.CrmProposals
                .Include(x => x.Items).ThenInclude(i => i.Item)
                .FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return null;

            if (dto.ProposalName != null) entity.ProposalName = dto.ProposalName;
            if (dto.ProposalStageId.HasValue) entity.ProposalStageId = dto.ProposalStageId;
            if (dto.ExpectedAmount.HasValue) entity.ExpectedAmount = dto.ExpectedAmount;
            if (dto.ExpectedClosingDate.HasValue) entity.ExpectedClosingDate = dto.ExpectedClosingDate;
            if (dto.Description != null) entity.Description = dto.Description;
            if (dto.TermsAndConditions != null) entity.TermsAndConditions = dto.TermsAndConditions;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            if (dto.Items != null)
            {
                _db.CrmProposalItems.RemoveRange(entity.Items);
                var newItems = dto.Items.Select(i => new CrmProposalItem
                {
                    ProposalId = entity.Id,
                    StoreId = entity.StoreId,
                    ItemId = i.ItemId,
                    VariantId = i.VariantId,
                    ItemName = i.ItemName,
                    Quantity = i.Quantity,
                    Rate = i.Rate,
                    Mrp = i.Mrp,
                    Tax = i.Tax,
                    Amount = i.Amount,
                    Remarks = i.Remarks
                }).ToList();
                _db.CrmProposalItems.AddRange(newItems);
                entity.Items = newItems;
            }

            await _db.SaveChangesAsync();

            var stageName = entity.ProposalStageId.HasValue
                ? await _db.CrmProposalStages.Where(s => s.Id == entity.ProposalStageId.Value).Select(s => s.StageName).FirstOrDefaultAsync()
                : null;
            var isRevised = await _db.CrmProposals.AnyAsync(p => p.IsActive && p.RevisionNumber > entity.RevisionNumber &&
                (p.ParentProposalId == entity.Id || (entity.ParentProposalId != null && p.ParentProposalId == entity.ParentProposalId)));
            return MapProposalToDto(entity, stageName, isRevised: isRevised);
        }

        public async Task<bool> DeleteProposalAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return false;
            var entity = await _db.CrmProposals.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return false;
            entity.IsActive = false;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<CrmProposalDto> ReviseProposalAsync(int id, ReviseProposalDto? dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            var original = await _db.CrmProposals
                .Include(x => x.Items).ThenInclude(i => i.Item)
                .FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (original == null)
                throw new InvalidOperationException("Proposal not found.");

            var rootId = original.ParentProposalId ?? original.Id;
            var maxRevision = await _db.CrmProposals
                .Where(x => (x.Id == rootId || x.ParentProposalId == rootId) && x.StoreId == storeId.Value)
                .MaxAsync(x => (int?)x.RevisionNumber) ?? 0;

            var revision = new CrmProposal
            {
                LeadId = original.LeadId,
                StoreId = original.StoreId,
                ProposalName = dto?.ProposalName ?? original.ProposalName,
                ProposalTitle = original.ProposalTitle,
                ProposalStageId = dto?.ProposalStageId ?? original.ProposalStageId,
                SubTotal = original.SubTotal,
                TaxAmount = original.TaxAmount,
                GrandTotal = original.GrandTotal,
                ExpectedAmount = dto?.ExpectedAmount ?? original.ExpectedAmount,
                ExpectedClosingDate = dto?.ExpectedClosingDate ?? original.ExpectedClosingDate,
                Description = dto?.Description ?? original.Description,
                TermsAndConditions = dto?.TermsAndConditions ?? original.TermsAndConditions,
                RevisionNumber = maxRevision + 1,
                ParentProposalId = rootId,
                IsActive = true,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            _db.CrmProposals.Add(revision);
            await _db.SaveChangesAsync();

            revision.ProposalNumber = await GenerateProposalNumberAsync(storeId.Value, revision.Id);
            await _db.SaveChangesAsync();

            if (original.Items.Count > 0)
            {
                var sourceItems = dto?.Items?.Count > 0
                    ? dto.Items.Select(i => new CrmProposalItem
                    {
                        ProposalId = revision.Id,
                        StoreId = revision.StoreId,
                        ItemId = i.ItemId,
                        VariantId = i.VariantId,
                        ItemName = i.ItemName,
                        Quantity = i.Quantity,
                        Rate = i.Rate,
                        Mrp = i.Mrp,
                        Tax = i.Tax,
                        Amount = i.Amount,
                        Remarks = i.Remarks
                    }).ToList()
                    : original.Items.Select(i => new CrmProposalItem
                    {
                        ProposalId = revision.Id,
                        StoreId = revision.StoreId,
                        ItemId = i.ItemId,
                        VariantId = i.VariantId,
                        ItemName = i.ItemName,
                        Quantity = i.Quantity,
                        Rate = i.Rate,
                        Mrp = i.Mrp,
                        Tax = i.Tax,
                        Amount = i.Amount,
                        Remarks = i.Remarks
                    }).ToList();
                _db.CrmProposalItems.AddRange(sourceItems);
                await _db.SaveChangesAsync();
                revision.Items = sourceItems;
            }

            var stageName = revision.ProposalStageId.HasValue
                ? await _db.CrmProposalStages.Where(s => s.Id == revision.ProposalStageId.Value).Select(s => s.StageName).FirstOrDefaultAsync()
                : null;

            return MapProposalToDto(revision, stageName);
        }

        public async Task<List<CrmProposalStageDto>> GetProposalStagesAsync(int? storeId)
        {
            if (!storeId.HasValue)
                return new List<CrmProposalStageDto>();

            var records = await _db.CrmProposalStages
                .AsNoTracking()
                .Where(x => x.StoreId == storeId.Value && x.IsActive)
                .OrderBy(x => x.Order)
                .Select(x => new CrmProposalStageDto
                {
                    Id = x.Id,
                    StoreId = x.StoreId,
                    StageName = x.StageName,
                    Order = x.Order,
                    IsActive = x.IsActive,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt
                }).ToListAsync();

            return records
                .GroupBy(x => NormalizeMasterName(x.StageName))
                .Select(g => g.OrderBy(x => x.Order).ThenBy(x => x.Id).First())
                .OrderBy(x => x.Order)
                .ThenBy(x => x.Id)
                .ToList();
        }

        public async Task<CrmProposalStageDto> CreateProposalStageAsync(CreateCrmProposalStageDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            var normalizedStageName = dto.StageName.Trim().ToUpperInvariant();
            var existing = await _db.CrmProposalStages
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.StoreId == effectiveStoreId.Value && x.StageName.ToUpper() == normalizedStageName);

            if (existing != null)
            {
                return new CrmProposalStageDto
                {
                    Id = existing.Id,
                    StoreId = existing.StoreId,
                    StageName = existing.StageName,
                    Order = existing.Order,
                    IsActive = existing.IsActive,
                    CreatedBy = existing.CreatedBy,
                    CreatedAt = existing.CreatedAt,
                    UpdatedBy = existing.UpdatedBy,
                    UpdatedAt = existing.UpdatedAt
                };
            }

            var maxOrder = await _db.CrmProposalStages
                .Where(x => x.StoreId == effectiveStoreId.Value)
                .Select(x => (int?)x.Order)
                .MaxAsync() ?? 0;

            var entity = new CrmProposalStage
            {
                StoreId = effectiveStoreId.Value,
                StageName = dto.StageName,
                Order = maxOrder + 1,
                IsActive = true,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            _db.CrmProposalStages.Add(entity);
            await _db.SaveChangesAsync();

            return new CrmProposalStageDto
            {
                Id = entity.Id,
                StoreId = entity.StoreId,
                StageName = entity.StageName,
                Order = entity.Order,
                IsActive = entity.IsActive,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<CrmProposalStageDto?> UpdateProposalStageAsync(int id, UpdateCrmProposalStageDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmProposalStages.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return null;
            if (!string.IsNullOrWhiteSpace(dto.StageName)) entity.StageName = dto.StageName;
            if (dto.IsActive.HasValue) entity.IsActive = dto.IsActive.Value;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();
            return new CrmProposalStageDto { Id = entity.Id, StoreId = entity.StoreId, StageName = entity.StageName, Order = entity.Order, IsActive = entity.IsActive, CreatedBy = entity.CreatedBy, CreatedAt = entity.CreatedAt, UpdatedBy = entity.UpdatedBy, UpdatedAt = entity.UpdatedAt };
        }

        public async Task<bool> DeleteProposalStageAsync(int id, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return false;
            var entity = await _db.CrmProposalStages.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return false;
            _db.CrmProposalStages.Remove(entity);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<CrmLeadAssignmentDto> AssignLeadAsync(AssignCrmLeadDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            var lead = await _db.CrmLeads.FirstOrDefaultAsync(x => x.Id == dto.LeadId && x.StoreId == effectiveStoreId.Value && x.IsActive);
            if (lead == null)
                throw new InvalidOperationException("Lead not found.");

            var existingAssignments = await _db.CrmLeadAssignments
                .Where(x => x.LeadId == dto.LeadId && x.StoreId == effectiveStoreId.Value && x.IsActive)
                .ToListAsync();

            foreach (var assignment in existingAssignments)
            {
                assignment.IsActive = false;
                assignment.UpdatedBy = userId;
                assignment.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }

            var entity = new CrmLeadAssignment
            {
                LeadId = dto.LeadId,
                AssignedToUserId = dto.AssignedToUserId,
                StoreId = effectiveStoreId.Value,
                AssignedBy = userId,
                AssignedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                IsActive = true,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            _db.CrmLeadAssignments.Add(entity);
            await _db.SaveChangesAsync();

            return new CrmLeadAssignmentDto
            {
                Id = entity.Id,
                LeadId = entity.LeadId,
                AssignedToUserId = entity.AssignedToUserId,
                StoreId = entity.StoreId,
                AssignedBy = entity.AssignedBy,
                AssignedAt = entity.AssignedAt,
                IsActive = entity.IsActive,
                CreatedBy = entity.CreatedBy,
                CreatedAt = entity.CreatedAt,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<List<CrmLeadAssignmentDto>> GetLeadAssignmentsAsync(int leadId, int? storeId)
        {
            if (!storeId.HasValue)
                return new List<CrmLeadAssignmentDto>();

            return await _db.CrmLeadAssignments
                .AsNoTracking()
                .Where(x => x.LeadId == leadId && x.StoreId == storeId.Value)
                .OrderByDescending(x => x.AssignedAt)
                .Select(x => new CrmLeadAssignmentDto
                {
                    Id = x.Id,
                    LeadId = x.LeadId,
                    AssignedToUserId = x.AssignedToUserId,
                    StoreId = x.StoreId,
                    AssignedBy = x.AssignedBy,
                    AssignedAt = x.AssignedAt,
                    IsActive = x.IsActive,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt
                }).ToListAsync();
        }

        public async Task<bool> CanManageLeadAsync(int leadId, int? storeId, bool isAdmin, string? currentUserId)
        {
            if (!storeId.HasValue || string.IsNullOrWhiteSpace(currentUserId))
                return isAdmin;

            if (isAdmin)
                return true;

            var lead = await _db.CrmLeads.AsNoTracking().FirstOrDefaultAsync(x => x.Id == leadId && x.StoreId == storeId.Value);
            if (lead == null)
                return false;

            return lead.OwnerId == currentUserId;
        }

        private async Task EnsureCrmDefaultsAsync(int storeId)
        {
            await Task.CompletedTask;
        }

        public async Task<CrmDashboardSummaryDto> GetDashboardSummaryAsync(int? storeId)
        {
            if (!storeId.HasValue)
                return new CrmDashboardSummaryDto();

            var leads = await _db.CrmLeads.CountAsync(x => x.StoreId == storeId.Value && x.IsActive);
            var calls = await _db.CrmLeadInteractions.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.InteractionType == CrmLeadInteractionType.Call);
            var whatsapp = await _db.CrmLeadInteractions.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.InteractionType == CrmLeadInteractionType.WhatsApp);
            var sms = await _db.CrmLeadInteractions.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.InteractionType == CrmLeadInteractionType.SMS);
            var emails = await _db.CrmLeadInteractions.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.InteractionType == CrmLeadInteractionType.Email);
            var proposals = await _db.CrmProposals.CountAsync(x => x.StoreId == storeId.Value && x.IsActive);
            var meetings = await _db.CrmTasks.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.TaskType == CrmTaskType.Meeting && x.Status == CrmTaskStatus.Completed);

            var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var todayTasks = await _db.CrmTasks.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.Lead!.IsActive && x.Status == CrmTaskStatus.Pending && x.ActionDate.HasValue && x.ActionDate.Value.Date == today);
            var missedTasks = await _db.CrmTasks.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.Lead!.IsActive && x.Status == CrmTaskStatus.Pending && x.ActionDate.HasValue && x.ActionDate.Value.Date < today);

            return new CrmDashboardSummaryDto
            {
                TotalLeads = leads,
                CallsMade = calls,
                WhatsAppSent = whatsapp,
                SmsSent = sms,
                EmailsSent = emails,
                ProposalsSent = proposals,
                MeetingsCompleted = meetings,
                TodayTasksCount = todayTasks,
                MissedTasksCount = missedTasks
            };
        }

        public async Task<CrmNotificationDto> GetNotificationsAsync(int? storeId, bool isAdmin, string? userId)
        {
            if (!storeId.HasValue)
                return new CrmNotificationDto();

            var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            var query = _db.CrmTasks
                .Include(x => x.Lead)
                .Include(x => x.AssignedToUser)
                .Where(x => x.StoreId == storeId.Value && x.IsActive && x.Lead!.IsActive && x.Status == CrmTaskStatus.Pending && x.ActionDate.HasValue);

            if (!string.IsNullOrEmpty(userId))
                query = query.Where(x => x.AssignedToUserId == userId || (x.AssignedToUserId == null && (isAdmin || x.Lead!.OwnerId == userId)));

            var tasks = await query
                .OrderBy(x => x.ActionDate)
                .ToListAsync();

            CrmTaskNotificationItemDto MapItem(CrmTask t, bool isMissed) => new CrmTaskNotificationItemDto
            {
                Id = t.Id,
                LeadId = t.LeadId,
                LeadName = t.Lead?.Name ?? string.Empty,
                TaskType = t.TaskType.ToString(),
                Title = t.Title,
                Description = t.Description,
                ActionDate = t.ActionDate,
                ActionTime = t.ActionTime.HasValue ? t.ActionTime.Value.ToString(@"hh\:mm") : null,
                Status = t.Status.ToString(),
                AssignedToUserId = t.AssignedToUserId,
                AssignedToUserName = t.AssignedToUser != null ? t.AssignedToUser.FullName ?? t.AssignedToUser.UserName : null,
                IsMissed = isMissed
            };

            var todayTasks = tasks.Where(x => x.ActionDate!.Value.Date == today).Select(x => MapItem(x, false)).ToList();
            var missedTasks = tasks.Where(x => x.ActionDate!.Value.Date < today).Select(x => MapItem(x, true)).ToList();

            return new CrmNotificationDto
            {
                TodayTasksCount = todayTasks.Count,
                MissedTasksCount = missedTasks.Count,
                TotalCount = todayTasks.Count + missedTasks.Count,
                TodayTasks = todayTasks,
                MissedTasks = missedTasks
            };
        }

        public async Task<int> GetNotificationsCountAsync(int? storeId, bool isAdmin, string? userId)
        {
            if (!storeId.HasValue) return 0;
            var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var query = _db.CrmTasks
                .Where(x => x.StoreId == storeId.Value && x.IsActive && x.Lead!.IsActive && x.Status == CrmTaskStatus.Pending && x.ActionDate.HasValue && x.ActionDate.Value.Date <= today);
            if (!string.IsNullOrEmpty(userId))
                query = query.Where(x => x.AssignedToUserId == userId || (x.AssignedToUserId == null && (isAdmin || x.Lead!.OwnerId == userId)));
            return await query.CountAsync();
        }

        public async Task<object> GetUserTaskDetailAsync(string userId, int? storeId, string filter, int page, int pageSize, bool isAdmin = false)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<object>() };

            var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;

            // meetingsCompleted: completed meeting tasks (not filtered by assignee the same way)
            if (filter.Equals("meetingsCompleted", StringComparison.OrdinalIgnoreCase))
            {
                var meetingQuery = _db.CrmTasks
                    .AsNoTracking()
                    .Where(x => x.StoreId == storeId.Value && x.IsActive && x.Lead!.IsActive &&
                                (x.AssignedToUserId == userId || (x.AssignedToUserId == null && (isAdmin || x.Lead!.OwnerId == userId))) &&
                                x.TaskType == CrmTaskType.Meeting &&
                                x.Status == CrmTaskStatus.Completed);

                var meetingCount = await meetingQuery.CountAsync();
                var meetingItems = await meetingQuery
                    .OrderByDescending(x => x.ActionDate)
                    .Skip((page - 1) * pageSize)
                    .Take(pageSize)
                    .Select(x => new CrmTaskNotificationItemDto
                    {
                        Id = x.Id,
                        LeadId = x.LeadId,
                        LeadName = x.Lead != null ? x.Lead.Name : string.Empty,
                        TaskType = x.TaskType.ToString(),
                        Title = x.Title,
                        Description = x.Description,
                        Notes = x.Notes,
                        ActionDate = x.ActionDate,
                        ActionTime = x.ActionTime.HasValue ? x.ActionTime.Value.ToString(@"hh\:mm") : null,
                        Status = x.Status.ToString(),
                        AssignedToUserId = x.AssignedToUserId,
                        IsMissed = false
                    }).ToListAsync();

                return new
                {
                    TotalCount = meetingCount,
                    Page = page,
                    PageSize = pageSize,
                    TotalPages = (int)Math.Ceiling((double)meetingCount / pageSize),
                    Items = meetingItems
                };
            }

            var query = _db.CrmTasks
                .AsNoTracking()
                .Where(x => x.StoreId == storeId.Value && x.IsActive && x.Lead!.IsActive &&
                            (x.AssignedToUserId == userId || (x.AssignedToUserId == null && (isAdmin || x.Lead!.OwnerId == userId))) &&
                            x.Status == CrmTaskStatus.Pending &&
                            x.ActionDate.HasValue);

            if (filter.Equals("today", StringComparison.OrdinalIgnoreCase))
                query = query.Where(x => x.ActionDate!.Value.Date == today);
            else if (filter.Equals("missed", StringComparison.OrdinalIgnoreCase))
                query = query.Where(x => x.ActionDate!.Value.Date < today);

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderBy(x => x.ActionDate)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new CrmTaskNotificationItemDto
                {
                    Id = x.Id,
                    LeadId = x.LeadId,
                    LeadName = x.Lead != null ? x.Lead.Name : string.Empty,
                    TaskType = x.TaskType.ToString(),
                    Title = x.Title,
                    Description = x.Description,
                    Notes = x.Notes,
                    ActionDate = x.ActionDate,
                    ActionTime = x.ActionTime.HasValue ? x.ActionTime.Value.ToString(@"hh\:mm") : null,
                    Status = x.Status.ToString(),
                    AssignedToUserId = x.AssignedToUserId,
                    IsMissed = x.ActionDate!.Value.Date < today
                }).ToListAsync();

            return new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = items
            };
        }

        public async Task<object> GetUserInteractionDetailAsync(string userId, int? storeId, string? type, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<object>() };

            // Delegate proposal type to the proposals query
            if (string.Equals(type, "Proposal", StringComparison.OrdinalIgnoreCase))
                return await GetUserProposalDetailAsync(userId, storeId, page, pageSize);

            var query = _db.CrmLeadInteractions
                .AsNoTracking()
                .Where(x => x.StoreId == storeId.Value && x.IsActive && x.CreatedBy == userId);

            if (!string.IsNullOrWhiteSpace(type))
            {
                // If type is provided but not a valid interaction type, return empty
                if (!Enum.TryParse<CrmLeadInteractionType>(type, true, out var interactionType))
                    return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<CrmLeadInteractionDto>() };
                query = query.Where(x => x.InteractionType == interactionType);
            }

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(x => x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new CrmLeadInteractionDto
                {
                    Id = x.Id,
                    LeadId = x.LeadId,
                    LeadName = x.Lead != null ? x.Lead.Name : null,
                    StoreId = x.StoreId,
                    InteractionType = x.InteractionType.ToString(),
                    Duration = x.Duration,
                    Notes = x.Notes,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt,
                    IsActive = x.IsActive
                }).ToListAsync();

            return new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = items
            };
        }

        public async Task<object> GetUserProposalDetailAsync(string userId, int? storeId, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<object>() };

            var query = _db.CrmProposals
                .AsNoTracking()
                .Where(x => x.StoreId == storeId.Value && x.IsActive && x.CreatedBy == userId);

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(x => x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new CrmProposalDto
                {
                    Id = x.Id,
                    LeadId = x.LeadId,
                    LeadName = x.Lead != null ? x.Lead.Name : null,
                    StoreId = x.StoreId,
                    ProposalNumber = x.ProposalNumber,
                    ProposalName = x.ProposalName,
                    ProposalStageId = x.ProposalStageId,
                    ProposalStageName = x.ProposalStage != null ? x.ProposalStage.StageName : null,
                    ExpectedAmount = x.ExpectedAmount,

                    ExpectedClosingDate = x.ExpectedClosingDate,
                    Description = x.Description,
                    RevisionNumber = x.RevisionNumber,
                    ParentProposalId = x.ParentProposalId,
                    IsRevision = x.ParentProposalId.HasValue,
                    IsRevised = _db.CrmProposals.Any(p => p.IsActive && p.RevisionNumber > x.RevisionNumber && (p.ParentProposalId == x.Id || (x.ParentProposalId != null && p.ParentProposalId == x.ParentProposalId))),
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt,
                    UpdatedBy = x.UpdatedBy,
                    UpdatedAt = x.UpdatedAt,
                    IsActive = x.IsActive,
                    TermsAndConditions = x.TermsAndConditions,
                    Items = x.Items.Select(i => new CrmProposalItemDto
                    {
                        Id = i.Id,
                        ItemId = i.ItemId,
                        ItemName = i.ItemName,
                        VariantId = i.VariantId,
                        Quantity = i.Quantity,
                        Rate = i.Rate,
                        Tax = i.Tax,
                        Amount = i.Amount,
                        Remarks = i.Remarks,
                        Mrp = i.Mrp,
                        SalesRate = i.Item != null ? i.Item.SalesRate : 0,
                        ItemRemarks = i.Item != null ? i.Item.Remarks : null
                    }).ToList()
                }).ToListAsync();

            return new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = items
            };
        }

        public async Task<object> GetUserLeadDetailAsync(string userId, int? storeId, bool isAdmin, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<object>() };

            var query = _db.CrmLeads
                .AsNoTracking()
                .Include(x => x.LeadStage)
                .Include(x => x.LinkedItem)
                .Include(x => x.CrmProduct)
                .Where(x => x.StoreId == storeId.Value && x.IsActive);

            // Match leadsHeld: only leads assigned to userId, only OPEN status (null or 1)
            query = query.Where(x => x.OwnerId == userId && (x.LeadStatusId == null || x.LeadStatusId == 1));

            var totalCount = await query.CountAsync();
            var pagedLeads = await query
                .OrderByDescending(x => x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var leadIds = pagedLeads.Select(x => x.Id).ToList();
            var latestTasks = await _db.CrmTasks
                .Where(t => leadIds.Contains(t.LeadId) && t.IsActive && t.Status == CrmTaskStatus.Pending)
                .GroupBy(t => t.LeadId)
                .Select(g => g.OrderByDescending(t => t.ActionDate).ThenByDescending(t => t.CreatedAt).First())
                .ToListAsync();
            var taskMap = latestTasks.ToDictionary(t => t.LeadId);

            var items = pagedLeads.Select(x =>
            {
                taskMap.TryGetValue(x.Id, out var task);
                DateTime? actionDate = null;
                if (task?.ActionDate.HasValue == true)
                    actionDate = task.ActionTime.HasValue ? task.ActionDate.Value.Date + task.ActionTime.Value : task.ActionDate.Value.Date;
                return new
                {
                    x.Id,
                    x.Name,
                    x.Phone,
                    x.Email,
                    x.City,
                    x.Company,
                    LeadStageName = x.LeadStage?.StageName,
                    LeadStatusName = x.LeadStatusId == 1 ? "OPEN" : x.LeadStatusId == 2 ? "CLOSE" : null,
                    x.OwnerId,
                    ActionDate = actionDate ?? x.ActionDate,
                    ActionTime = task?.ActionTime.HasValue == true ? task.ActionTime.Value.ToString(@"hh\:mm") : null,
                    x.IsActive,
                    x.CreatedAt,
                    x.LinkedItemId,
                    x.CrmProductId,
                    ProductName = x.LinkedItemId.HasValue ? x.LinkedItem?.ItemName
                        : x.CrmProductId.HasValue ? x.CrmProduct?.ProductName : null,
                    ProductDescription = x.CrmProductId.HasValue ? x.CrmProduct?.Description : null,
                    ProductAmount = x.LinkedItemId.HasValue ? x.LinkedItem?.SalesRate
                        : x.CrmProductId.HasValue ? x.CrmProduct?.Amount : null
                };
            }).ToList();

            return new
            {
                TotalCount = totalCount,
                Page = page,
                PageSize = pageSize,
                TotalPages = (int)Math.Ceiling((double)totalCount / pageSize),
                Items = items
            };
        }

        public async Task<CrmDashboardUserDto> GetUserDashboardAsync(string userId, int? storeId, bool isAdmin = false)
        {
            if (!storeId.HasValue)
                return new CrmDashboardUserDto { UserId = userId };

            // Only count OPEN leads (LeadStatusId == null or 1) assigned to this user
            var leadsHeld = await _db.CrmLeads.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.OwnerId == userId && (x.LeadStatusId == null || x.LeadStatusId == 1));

            var calls = await _db.CrmLeadInteractions.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.CreatedBy == userId && x.InteractionType == CrmLeadInteractionType.Call);
            var whatsapp = await _db.CrmLeadInteractions.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.CreatedBy == userId && x.InteractionType == CrmLeadInteractionType.WhatsApp);
            var proposals = await _db.CrmProposals.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.CreatedBy == userId);
            var meetings = await _db.CrmTasks.CountAsync(x => x.StoreId == storeId.Value && x.IsActive &&
                x.Lead!.IsActive &&
                (x.AssignedToUserId == userId || (x.AssignedToUserId == null && (isAdmin || x.Lead!.OwnerId == userId))) &&
                x.TaskType == CrmTaskType.Meeting && x.Status == CrmTaskStatus.Completed);

            var today = DateTimeHelper.Now(_tenantService.GetCountryCode()).Date;
            var todayTasks = await _db.CrmTasks.CountAsync(x =>
                x.StoreId == storeId.Value && x.IsActive && x.Lead!.IsActive &&
                (x.AssignedToUserId == userId || (x.AssignedToUserId == null && (isAdmin || x.Lead!.OwnerId == userId))) &&
                x.Status == CrmTaskStatus.Pending &&
                x.ActionDate.HasValue && x.ActionDate.Value.Date == today);
            var missedTasks = await _db.CrmTasks.CountAsync(x =>
                x.StoreId == storeId.Value && x.IsActive && x.Lead!.IsActive &&
                (x.AssignedToUserId == userId || (x.AssignedToUserId == null && (isAdmin || x.Lead!.OwnerId == userId))) &&
                x.Status == CrmTaskStatus.Pending &&
                x.ActionDate.HasValue && x.ActionDate.Value.Date < today);

            return new CrmDashboardUserDto
            {
                UserId = userId,
                LeadsHeld = leadsHeld,
                CallsMade = calls,
                WhatsAppSent = whatsapp,
                ProposalsSent = proposals,
                MeetingsCompleted = meetings,
                TodayTasksCount = todayTasks,
                MissedTasksCount = missedTasks
            };
        }

        public async Task<object> GetCrmProductsAsync(int? storeId, string? search, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<object>() };

            var query = _db.CrmProducts
                .AsNoTracking()
                .Include(x => x.Category)
                .Where(x => x.StoreId == storeId.Value && x.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
                query = query.Where(x => x.ProductName.Contains(search));

            var totalCount = await query.CountAsync();
            var items = await query
                .OrderByDescending(x => x.CreatedAt)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .Select(x => new CrmProductDto
                {
                    Id = x.Id,
                    StoreId = x.StoreId,
                    ProductName = x.ProductName,
                    Description = x.Description,
                    Amount = x.Amount,
                    CategoryId = x.CategoryId,
                    CategoryName = x.Category != null ? x.Category.CategoryName : null,
                    IsActive = x.IsActive,
                    CreatedBy = x.CreatedBy,
                    CreatedAt = x.CreatedAt
                }).ToListAsync();

            return new { TotalCount = totalCount, Page = page, PageSize = pageSize, TotalPages = (int)Math.Ceiling((double)totalCount / pageSize), Items = items };
        }

        private async Task<int> GetOrCreateCrmDefaultCategoryAsync(int storeId)
        {
            var existing = await _db.Categories
                .Where(c => c.StoreId == storeId && c.CategoryName == "CRM Products")
                .Select(c => c.Id)
                .FirstOrDefaultAsync();
            if (existing != 0) return existing;

            var newCat = new Category
            {
                StoreId = storeId,
                CategoryCode = "CRMPRD",
                CategoryName = "CRM Products"
            };
            _db.Categories.Add(newCat);
            await _db.SaveChangesAsync();
            return newCat.Id;
        }

        public async Task<CrmProductDto> CreateCrmProductAsync(CreateCrmProductDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            var categoryId = dto.CategoryId ?? await GetOrCreateCrmDefaultCategoryAsync(effectiveStoreId.Value);

            var entity = new CrmProduct
            {
                StoreId = effectiveStoreId.Value,
                ProductName = dto.ProductName,
                Description = dto.Description,
                Amount = dto.Amount,
                CategoryId = categoryId,
                IsActive = true,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _db.CrmProducts.Add(entity);
            await _db.SaveChangesAsync();

            var categoryName = await _db.Categories.Where(c => c.Id == categoryId).Select(c => c.CategoryName).FirstOrDefaultAsync();

            return new CrmProductDto { Id = entity.Id, StoreId = entity.StoreId, ProductName = entity.ProductName, Description = entity.Description, Amount = entity.Amount, CategoryId = entity.CategoryId, CategoryName = categoryName, IsActive = entity.IsActive, CreatedBy = entity.CreatedBy, CreatedAt = entity.CreatedAt };
        }

        public async Task<CrmProductDto?> UpdateCrmProductAsync(int id, UpdateCrmProductDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmProducts.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return null;

            if (dto.ProductName != null) entity.ProductName = dto.ProductName;
            if (dto.Description != null) entity.Description = dto.Description;
            if (dto.Amount.HasValue) entity.Amount = dto.Amount;
            if (dto.CategoryId.HasValue) entity.CategoryId = dto.CategoryId;
            if (dto.IsActive.HasValue) entity.IsActive = dto.IsActive.Value;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();

            var categoryName = entity.CategoryId.HasValue
                ? await _db.Categories.Where(c => c.Id == entity.CategoryId.Value).Select(c => c.CategoryName).FirstOrDefaultAsync()
                : null;

            return new CrmProductDto { Id = entity.Id, StoreId = entity.StoreId, ProductName = entity.ProductName, Description = entity.Description, Amount = entity.Amount, CategoryId = entity.CategoryId, CategoryName = categoryName, IsActive = entity.IsActive, CreatedBy = entity.CreatedBy, CreatedAt = entity.CreatedAt };
        }

        public async Task<object> GetProductDropdownAsync(int? storeId, string? search, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<object>() };

            var itemsQuery = _db.Items
                .AsNoTracking()
                .Where(x => x.StoreId == storeId.Value && x.IsActive);
            var productsQuery = _db.CrmProducts
                .AsNoTracking()
                .Where(x => x.StoreId == storeId.Value && x.IsActive);

            if (!string.IsNullOrWhiteSpace(search))
            {
                itemsQuery = itemsQuery.Where(x => x.ItemName.Contains(search));
                productsQuery = productsQuery.Where(x => x.ProductName.Contains(search));
            }

            var itemResults = await itemsQuery
                .Select(x => new CrmProductDropdownItemDto { Id = x.Id, Type = "item", Name = x.ItemName, Description = null, Amount = x.SalesRate })
                .ToListAsync();

            var productResults = await productsQuery
                .Select(x => new CrmProductDropdownItemDto { Id = x.Id, Type = "product", Name = x.ProductName, Description = x.Description, Amount = x.Amount })
                .ToListAsync();

            var combined = itemResults.Concat(productResults)
                .OrderBy(x => x.Name)
                .ToList();

            var totalCount = combined.Count;
            var paged = combined.Skip((page - 1) * pageSize).Take(pageSize).ToList();

            return new { TotalCount = totalCount, Page = page, PageSize = pageSize, TotalPages = (int)Math.Ceiling((double)totalCount / pageSize), Items = paged };
        }

        public async Task<List<CrmProductCategoryDto>> GetCrmProductCategoriesAsync(int? storeId)
        {
            if (!storeId.HasValue) return new List<CrmProductCategoryDto>();

            // Use the shared Category table (same as POS), excluding the auto-created "CRM Products" category
            // (it is represented by the special id=-1 entry)
            var categories = await _db.Categories
                .AsNoTracking()
                .Where(x => (x.StoreId == storeId.Value || x.StoreId == null) && x.CategoryName != "CRM Products")
                .OrderBy(x => x.CategoryName)
                .ToListAsync();

            var categoriesWithCount = categories.Select(x => new CrmProductCategoryDto
            {
                Id = x.Id,
                StoreId = storeId.Value,
                CategoryName = x.CategoryName,
                Order = 0,
                ProductCount = _db.Items.Count(p => p.StoreId == storeId.Value && p.IsActive && p.CategoryId == x.Id),
                IsActive = true
            }).ToList();

            var crmCount = await _db.CrmProducts.CountAsync(x => x.StoreId == storeId.Value && x.IsActive);
            var posCount = await _db.Items.CountAsync(x => x.StoreId == storeId.Value && x.IsActive);
            var crmDefaultCatId = await _db.Categories
                .Where(c => c.StoreId == storeId.Value && c.CategoryName == "CRM Products")
                .Select(c => (int?)c.Id).FirstOrDefaultAsync();
            var crmDefaultCount = crmDefaultCatId.HasValue
                ? await _db.CrmProducts.CountAsync(x => x.StoreId == storeId.Value && x.IsActive && x.CategoryId == crmDefaultCatId.Value)
                : 0;

            var allCategory = new CrmProductCategoryDto { Id = 0, StoreId = storeId.Value, CategoryName = "All", Order = 0, ProductCount = crmCount + posCount, IsActive = true };
            var crmProductsCategory = new CrmProductCategoryDto { Id = -1, StoreId = storeId.Value, CategoryName = "CRM Products", Order = 1, ProductCount = crmDefaultCount, IsActive = true };

            var result = new List<CrmProductCategoryDto> { allCategory, crmProductsCategory };
            result.AddRange(categoriesWithCount);
            return result;
        }

        public async Task<int> BackfillCrmProductCategoriesAsync(int? storeId)
        {
            if (!storeId.HasValue) return 0;
            var crmCatId = await GetOrCreateCrmDefaultCategoryAsync(storeId.Value);
            var orphans = await _db.CrmProducts
                .Where(x => x.StoreId == storeId.Value && x.IsActive && x.CategoryId == null)
                .ToListAsync();
            foreach (var p in orphans)
            {
                p.CategoryId = crmCatId;
                p.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }
            if (orphans.Count > 0) await _db.SaveChangesAsync();
            return orphans.Count;
        }

        public async Task<object> GetProductsByCategoryAsync(int categoryId, int? storeId, int? branchId, string? search, int page, int pageSize)
        {
            if (!storeId.HasValue)
                return new { TotalCount = 0, Page = page, PageSize = pageSize, TotalPages = 0, Items = new List<object>() };

            int sid = storeId.Value;

            var query = _db.CrmProducts
                .AsNoTracking()
                .Include(x => x.Category)
                .Where(x => x.StoreId == sid && x.IsActive);

            // Base POS item filter — always by store; add branch filter if provided
            IQueryable<Item> basePosQuery = _db.Items.AsNoTracking().Where(x => x.StoreId == sid && x.IsActive);
            if (branchId.HasValue) basePosQuery = basePosQuery.Where(x => x.BranchId == branchId.Value);

            if (categoryId == 0)
            {
                // All: merge CRM products + POS items
                var crmQuery = _db.CrmProducts.AsNoTracking().Include(x => x.Category)
                    .Where(x => x.StoreId == sid && x.IsActive);
                if (!string.IsNullOrWhiteSpace(search)) crmQuery = crmQuery.Where(x => x.ProductName.Contains(search));

                var posQuery = basePosQuery;
                if (!string.IsNullOrWhiteSpace(search)) posQuery = posQuery.Where(x => x.ItemName.Contains(search));

                var crmItems = await crmQuery.Select(x => new CrmProductDto
                {
                    Id = x.Id, StoreId = x.StoreId, ProductName = x.ProductName,
                    Description = x.Description, Amount = x.Amount,
                    CategoryId = x.CategoryId, CategoryName = x.Category != null ? x.Category.CategoryName : null,
                    IsActive = x.IsActive, CreatedBy = x.CreatedBy, CreatedAt = x.CreatedAt, Source = "crm"
                }).ToListAsync();

                var posRaw = await posQuery.Select(x => new
                {
                    x.Id, x.ItemName, x.SalesRate, x.MRP, x.Tax, x.CategoryId, x.IsActive
                }).ToListAsync();

                var catIds = posRaw.Select(x => x.CategoryId).Distinct().ToList();
                var catNames = await _db.Categories.AsNoTracking()
                    .Where(c => catIds.Contains(c.Id))
                    .ToDictionaryAsync(c => c.Id, c => c.CategoryName);

                var posItems = posRaw.Select(x => new CrmProductDto
                {
                    Id = x.Id, StoreId = sid, ProductName = x.ItemName,
                    Description = null, Amount = x.SalesRate, Mrp = x.MRP, Tax = x.Tax,
                    CategoryId = x.CategoryId, CategoryName = catNames.GetValueOrDefault(x.CategoryId),
                    IsActive = x.IsActive, CreatedBy = null, CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()), Source = "pos"
                }).ToList();

                var merged = crmItems.Concat(posItems).OrderBy(x => x.ProductName).ToList();
                var totalCount = merged.Count;
                var pagedItems = merged.Skip((page - 1) * pageSize).Take(pageSize).ToList();
                return new { TotalCount = totalCount, Page = page, PageSize = pageSize, TotalPages = (int)Math.Ceiling((double)totalCount / pageSize), Items = pagedItems };
            }

            if (categoryId > 0)
                query = query.Where(x => x.CategoryId == categoryId);
            else if (categoryId == -1)
            {
                // Show products in the auto-assigned "CRM Products" category
                var crmCatId = await _db.Categories
                    .Where(c => c.StoreId == sid && c.CategoryName == "CRM Products")
                    .Select(c => (int?)c.Id).FirstOrDefaultAsync();
                if (crmCatId.HasValue)
                    query = query.Where(x => x.CategoryId == crmCatId.Value);
                else
                    query = query.Where(x => false);

                if (!string.IsNullOrWhiteSpace(search))
                    query = query.Where(x => x.ProductName.Contains(search));

                var crmOnlyCount = await query.CountAsync();
                var crmOnlyItems = await query.OrderBy(x => x.ProductName).Skip((page - 1) * pageSize).Take(pageSize)
                    .Select(x => new CrmProductDto
                    {
                        Id = x.Id, StoreId = x.StoreId, ProductName = x.ProductName,
                        Description = x.Description, Amount = x.Amount,
                        CategoryId = x.CategoryId, CategoryName = x.Category != null ? x.Category.CategoryName : null,
                        IsActive = x.IsActive, CreatedBy = x.CreatedBy, CreatedAt = x.CreatedAt, Source = "crm"
                    }).ToListAsync();
                return new { TotalCount = crmOnlyCount, Page = page, PageSize = pageSize, TotalPages = (int)Math.Ceiling((double)crmOnlyCount / pageSize), Items = crmOnlyItems };
            }

            // categoryId > 0: merge CRM products + POS items for that specific category
            var crmCategoryQuery = query.Where(x => x.CategoryId == categoryId);
            var posCategoryQuery = basePosQuery.Where(x => x.CategoryId == categoryId);

            if (!string.IsNullOrWhiteSpace(search))
            {
                crmCategoryQuery = crmCategoryQuery.Where(x => x.ProductName.Contains(search));
                posCategoryQuery = posCategoryQuery.Where(x => x.ItemName.Contains(search));
            }

            var crmList = await crmCategoryQuery.Select(x => new CrmProductDto
            {
                Id = x.Id, StoreId = x.StoreId, ProductName = x.ProductName,
                Description = x.Description, Amount = x.Amount,
                CategoryId = x.CategoryId, CategoryName = x.Category != null ? x.Category.CategoryName : null,
                IsActive = x.IsActive, CreatedBy = x.CreatedBy, CreatedAt = x.CreatedAt, Source = "crm"
            }).ToListAsync();

            var posRawList = await posCategoryQuery.Select(x => new
            {
                x.Id, x.ItemName, x.SalesRate, x.MRP, x.Tax, x.CategoryId, x.IsActive
            }).ToListAsync();

            var catName = await _db.Categories.AsNoTracking()
                .Where(c => c.Id == categoryId)
                .Select(c => c.CategoryName).FirstOrDefaultAsync();

            var posList = posRawList.Select(x => new CrmProductDto
            {
                Id = x.Id, StoreId = sid, ProductName = x.ItemName,
                Description = null, Amount = x.SalesRate, Mrp = x.MRP, Tax = x.Tax,
                CategoryId = x.CategoryId, CategoryName = catName,
                IsActive = x.IsActive, CreatedBy = null, CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()), Source = "pos"
            }).ToList();

            var mergedList = crmList.Concat(posList).OrderBy(x => x.ProductName).ToList();
            var totalMerged = mergedList.Count;
            var pagedMerged = mergedList.Skip((page - 1) * pageSize).Take(pageSize).ToList();
            return new { TotalCount = totalMerged, Page = page, PageSize = pageSize, TotalPages = (int)Math.Ceiling((double)totalMerged / pageSize), Items = pagedMerged };
        }

        public async Task<CrmProductCategoryDto> CreateCrmProductCategoryAsync(CreateCrmProductCategoryDto dto, int? storeId, string? userId)
        {
            var effectiveStoreId = dto.StoreId ?? storeId;
            if (!effectiveStoreId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            var entity = new CrmProductCategory
            {
                StoreId = effectiveStoreId.Value,
                CategoryName = dto.CategoryName.Trim(),
                Order = dto.Order,
                IsActive = true,
                CreatedBy = userId,
                UpdatedBy = userId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _db.CrmProductCategories.Add(entity);
            await _db.SaveChangesAsync();

            return new CrmProductCategoryDto { Id = entity.Id, StoreId = entity.StoreId, CategoryName = entity.CategoryName, Order = entity.Order, ProductCount = 0, IsActive = entity.IsActive, CreatedBy = entity.CreatedBy, CreatedAt = entity.CreatedAt };
        }

        public async Task<CrmProductCategoryDto?> UpdateCrmProductCategoryAsync(int id, UpdateCrmProductCategoryDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmProductCategories.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return null;

            if (dto.CategoryName != null) entity.CategoryName = dto.CategoryName.Trim();
            if (dto.Order.HasValue) entity.Order = dto.Order.Value;
            if (dto.IsActive.HasValue) entity.IsActive = dto.IsActive.Value;
            entity.UpdatedBy = userId;
            entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _db.SaveChangesAsync();

            var productCount = await _db.CrmProducts.CountAsync(p => p.CategoryId == entity.Id && p.IsActive);
            return new CrmProductCategoryDto { Id = entity.Id, StoreId = entity.StoreId, CategoryName = entity.CategoryName, Order = entity.Order, ProductCount = productCount, IsActive = entity.IsActive, CreatedBy = entity.CreatedBy, CreatedAt = entity.CreatedAt };
        }

        public async Task<bool> DeleteCrmProductCategoryAsync(int id, int? storeId)
        {
            if (!storeId.HasValue) return false;
            var entity = await _db.CrmProductCategories.FirstOrDefaultAsync(x => x.Id == id && x.StoreId == storeId.Value);
            if (entity == null) return false;

            // Unlink products from this category before deleting
            await _db.CrmProducts.Where(p => p.CategoryId == id).ExecuteUpdateAsync(s => s.SetProperty(p => p.CategoryId, (int?)null));

            _db.CrmProductCategories.Remove(entity);
            await _db.SaveChangesAsync();
            return true;
        }

        public async Task<CrmAllSettingsDto> GetAllSettingsAsync(int? storeId)        {
            var proposalSetting = await GetProposalSettingAsync(storeId);

            List<string> leadStages = new();
            List<string> leadPriorities = new();
            List<string> leadStatuses = new();
            List<string> proposalStages = new();
            List<string> crmProducts = new();

            if (storeId.HasValue)
            {
                leadStages = await _db.CrmLeadStages
                    .AsNoTracking()
                    .Where(x => x.StoreId == storeId.Value && x.IsActive)
                    .OrderBy(x => x.Order).ThenBy(x => x.StageName)
                    .Select(x => x.StageName)
                    .ToListAsync();

                leadPriorities = await _db.CrmLeadPriorities
                    .AsNoTracking()
                    .Where(x => x.StoreId == storeId.Value && x.IsActive)
                    .OrderBy(x => x.Order).ThenBy(x => x.PriorityName)
                    .Select(x => x.PriorityName)
                    .ToListAsync();

                leadStatuses = await _db.CrmLeadStatuses
                    .AsNoTracking()
                    .Where(x => x.StoreId == storeId.Value && x.IsActive)
                    .OrderBy(x => x.Order).ThenBy(x => x.StatusName)
                    .Select(x => x.StatusName)
                    .ToListAsync();

                proposalStages = await _db.CrmProposalStages
                    .AsNoTracking()
                    .Where(x => x.StoreId == storeId.Value && x.IsActive)
                    .OrderBy(x => x.Order).ThenBy(x => x.StageName)
                    .Select(x => x.StageName)
                    .ToListAsync();

                crmProducts = await _db.CrmProducts
                    .AsNoTracking()
                    .Where(x => x.StoreId == storeId.Value && x.IsActive)
                    .OrderBy(x => x.ProductName)
                    .Select(x => x.ProductName)
                    .ToListAsync();
            }

            var interactionTypes = new List<string> { "Call", "WhatsApp", "SMS", "Email" };

            var taskTypes = new List<string> { "Meeting", "On Site Visit", "Call", "Google Meet", "Other" };

            return new CrmAllSettingsDto
            {
                LeadStages = leadStages,
                Priorities = leadPriorities,
                Statuses = leadStatuses,
                ProposalStages = proposalStages,
                CrmProducts = crmProducts,
                ProposalSetting = proposalSetting
            };
        }

        public async Task<CrmProposalSettingDto?> GetProposalSettingAsync(int? storeId)
        {
            if (!storeId.HasValue) return null;
            var entity = await _db.CrmProposalSettings
                .AsNoTracking()
                .FirstOrDefaultAsync(x => x.StoreId == storeId.Value);

            if (entity == null)
                return new CrmProposalSettingDto { StoreId = storeId.Value };

            return new CrmProposalSettingDto
            {
                Id = entity.Id,
                StoreId = entity.StoreId,
                Prefix = entity.Prefix,
                Suffix = entity.Suffix,
                CompanyName = entity.CompanyName,
                CompanyAddress = entity.CompanyAddress,
                CompanyPhone = entity.CompanyPhone,
                CompanyEmail = entity.CompanyEmail,
                CompanyLogoUrl = entity.CompanyLogoUrl,
                AccountNumber = entity.AccountNumber,
                AccountHolderName = entity.AccountHolderName,
                BankName = entity.BankName,
                BranchName = entity.BranchName,
                IfscCode = entity.IfscCode,
                UpiId = entity.UpiId,
                UpiName = entity.UpiName,
                PaymentTerms = entity.PaymentTerms,
                TermsAndConditions = entity.TermsAndConditions,
                GeneralSummary = entity.GeneralSummary,
                CompanySealUrl = entity.CompanySealUrl,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt
            };
        }

        public async Task<CrmProposalSettingDto> UpsertProposalSettingAsync(UpsertCrmProposalSettingDto dto, int? storeId, string? userId)
        {
            if (!storeId.HasValue)
                throw new InvalidOperationException("StoreId is required.");

            var entity = await _db.CrmProposalSettings.FirstOrDefaultAsync(x => x.StoreId == storeId.Value);
            if (entity == null)
            {
                entity = new CrmProposalSetting
                {
                    StoreId = storeId.Value,
                    Prefix = dto.Prefix?.Trim(),
                    Suffix = dto.Suffix?.Trim(),
                    CompanyName = dto.CompanyName?.Trim(),
                    CompanyAddress = dto.CompanyAddress?.Trim(),
                    CompanyPhone = dto.CompanyPhone?.Trim(),
                    CompanyEmail = dto.CompanyEmail?.Trim(),
                    CompanyLogoUrl = dto.CompanyLogoUrl?.Trim(),
                    AccountNumber = dto.AccountNumber?.Trim(),
                    AccountHolderName = dto.AccountHolderName?.Trim(),
                    BankName = dto.BankName?.Trim(),
                    BranchName = dto.BranchName?.Trim(),
                    IfscCode = dto.IfscCode?.Trim(),
                    UpiId = dto.UpiId?.Trim(),
                    UpiName = dto.UpiName?.Trim(),
                    PaymentTerms = dto.PaymentTerms,
                    TermsAndConditions = dto.TermsAndConditions,
                    GeneralSummary = dto.GeneralSummary,
                    CompanySealUrl = dto.CompanySealUrl?.Trim(),
                    UpdatedBy = userId,
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };
                _db.CrmProposalSettings.Add(entity);
            }
            else
            {
                entity.Prefix = dto.Prefix?.Trim();
                entity.Suffix = dto.Suffix?.Trim();
                entity.CompanyName = dto.CompanyName?.Trim();
                entity.CompanyAddress = dto.CompanyAddress?.Trim();
                entity.CompanyPhone = dto.CompanyPhone?.Trim();
                entity.CompanyEmail = dto.CompanyEmail?.Trim();
                if (dto.CompanyLogoUrl != null) entity.CompanyLogoUrl = dto.CompanyLogoUrl.Trim();
                entity.AccountNumber = dto.AccountNumber?.Trim();
                entity.AccountHolderName = dto.AccountHolderName?.Trim();
                entity.BankName = dto.BankName?.Trim();
                entity.BranchName = dto.BranchName?.Trim();
                entity.IfscCode = dto.IfscCode?.Trim();
                entity.UpiId = dto.UpiId?.Trim();
                entity.UpiName = dto.UpiName?.Trim();
                entity.PaymentTerms = dto.PaymentTerms;
                entity.TermsAndConditions = dto.TermsAndConditions;
                entity.GeneralSummary = dto.GeneralSummary;
                if (dto.CompanySealUrl != null) entity.CompanySealUrl = dto.CompanySealUrl.Trim();
                entity.UpdatedBy = userId;
                entity.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }

            await _db.SaveChangesAsync();

            return new CrmProposalSettingDto
            {
                Id = entity.Id,
                StoreId = entity.StoreId,
                Prefix = entity.Prefix,
                Suffix = entity.Suffix,
                CompanyName = entity.CompanyName,
                CompanyAddress = entity.CompanyAddress,
                CompanyPhone = entity.CompanyPhone,
                CompanyEmail = entity.CompanyEmail,
                CompanyLogoUrl = entity.CompanyLogoUrl,
                AccountNumber = entity.AccountNumber,
                AccountHolderName = entity.AccountHolderName,
                BankName = entity.BankName,
                BranchName = entity.BranchName,
                IfscCode = entity.IfscCode,
                UpiId = entity.UpiId,
                UpiName = entity.UpiName,
                PaymentTerms = entity.PaymentTerms,
                TermsAndConditions = entity.TermsAndConditions,
                GeneralSummary = entity.GeneralSummary,
                CompanySealUrl = entity.CompanySealUrl,
                UpdatedBy = entity.UpdatedBy,
                UpdatedAt = entity.UpdatedAt
            };
        }
    }
}
