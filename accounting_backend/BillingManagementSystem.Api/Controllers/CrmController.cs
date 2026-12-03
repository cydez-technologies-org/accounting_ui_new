using BillingManagementSystem.Application.Dtos.Crm;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    public class CrmController : ControllerBase
    {
        private static readonly string[] CrmPermissionCodes =
        [
            "CRM_VIEW",
            "CRM_CREATE_LEAD",
            "CRM_EDIT_LEAD",
            "CRM_DELETE_LEAD",
            "CRM_ASSIGN_LEAD",
            "CRM_CREATE_INTERACTION",
            "CRM_CREATE_TASK",
            "CRM_CREATE_PROPOSAL",
            "CRM_VIEW_DASHBOARD",
            "CRM_MANAGE_MASTERS"
        ];

        private readonly ICrmService _crmService;
        private readonly ITenantService _tenantService;
        private readonly ApplicationDbContext _db;
        private readonly IActivityLogService _activityLogService;
        private readonly IWebHostEnvironment _env;

        public CrmController(ICrmService crmService, ITenantService tenantService, ApplicationDbContext db, IActivityLogService activityLogService, IWebHostEnvironment env)
        {
            _crmService = crmService;
            _tenantService = tenantService;
            _db = db;
            _activityLogService = activityLogService;
            _env = env;
        }

        private int? GetStoreId() => _tenantService.GetCurrentStoreId();
        private string? GetUserId() => User.FindFirstValue(ClaimTypes.NameIdentifier) ?? _tenantService.GetCurrentUserId();

        private string? GetUserRole()
        {
            return User.FindFirstValue(ClaimTypes.Role)
                ?? User.FindFirstValue("role")
                ?? User.FindFirstValue("http://schemas.microsoft.com/ws/2008/06/identity/claims/role");
        }

        private bool IsAdminUser(string? roleName = null)
        {
            var normalizedRole = (roleName ?? GetUserRole())?.Trim();
            return normalizedRole is "Admin" or "SuperAdmin" or "Owner" or "Administrator";
        }

        private async Task EnsureCrmPermissionsAsync()
        {
            var existingCodes = await _db.Permissions
                .AsNoTracking()
                .Where(x => CrmPermissionCodes.Contains(x.PermissionCode))
                .Select(x => x.PermissionCode)
                .ToListAsync();

            var missing = CrmPermissionCodes
                .Where(code => !existingCodes.Contains(code, StringComparer.OrdinalIgnoreCase))
                .Select(code => new Permission
                {
                    PermissionCode = code,
                    PermissionName = code.Replace("_", " "),
                    Description = $"Allows CRM access for {code}",
                    IsActive = true
                })
                .ToList();

            if (missing.Count > 0)
            {
                _db.Permissions.AddRange(missing);
                await _db.SaveChangesAsync();
            }
        }

        private async Task<CrmAccessContext> GetAccessContextAsync(int? storeId = null)
        {
            var effectiveStoreId = storeId ?? GetStoreId();
            var userId = GetUserId();
            var roleName = GetUserRole();
            var isAdmin = IsAdminUser(roleName);

            await EnsureCrmPermissionsAsync();

            var permissions = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            if (isAdmin)
            {
                foreach (var code in CrmPermissionCodes)
                {
                    permissions.Add(code);
                }
            }
            else if (!string.IsNullOrWhiteSpace(userId) && effectiveStoreId.HasValue)
            {
                var permissionCodes = await _db.UserPermissions
                    .AsNoTracking()
                    .Where(x => x.UserId == userId && x.StoreId == effectiveStoreId.Value && x.IsGranted)
                    .Select(x => x.Permission!.PermissionCode)
                    .Where(code => !string.IsNullOrWhiteSpace(code))
                    .ToListAsync();

                foreach (var code in permissionCodes)
                {
                    permissions.Add(code);
                }
            }

            if (!isAdmin && !permissions.Contains("CRM_VIEW") && roleName is "Manager" or "Staff")
            {
                foreach (var code in new[] { "CRM_VIEW", "CRM_CREATE_LEAD", "CRM_EDIT_LEAD", "CRM_DELETE_LEAD", "CRM_CREATE_INTERACTION", "CRM_CREATE_TASK", "CRM_VIEW_DASHBOARD" })
                {
                    permissions.Add(code);
                }
            }

            return new CrmAccessContext
            {
                UserId = userId,
                Role = roleName,
                IsAdmin = isAdmin,
                StoreId = effectiveStoreId,
                Permissions = permissions
            };
        }

        private bool HasPermission(CrmAccessContext access, string permissionCode)
        {
            if (access.IsAdmin)
                return true;

            return access.Permissions.Contains(permissionCode);
        }

        private bool IsStoreMismatch(int? requestedStoreId, int? currentStoreId)
        {
            return requestedStoreId.HasValue && currentStoreId.HasValue && requestedStoreId.Value != currentStoreId.Value;
        }

        private sealed class CrmAccessContext
        {
            public string? UserId { get; set; }
            public string? Role { get; set; }
            public bool IsAdmin { get; set; }
            public int? StoreId { get; set; }
            public HashSet<string> Permissions { get; set; } = new(StringComparer.OrdinalIgnoreCase);
        }

        [HttpGet("api/CrmLead")]
        public async Task<IActionResult> GetLeads(
            [FromQuery] int? stageId,
            [FromQuery] int? priorityId,
            [FromQuery] int? statusId,
            [FromQuery] string? ownerId,
            [FromQuery] string? search,
            [FromQuery] DateTime? actionDateFrom,
            [FromQuery] DateTime? actionDateTo,
            [FromQuery] string? taskFilter,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            // Non-admin can only see their own leads — ignore any passed ownerId
            if (!access.IsAdmin)
                ownerId = access.UserId;

            var result = await _crmService.GetLeadsAsync(access.StoreId, stageId, priorityId, statusId, ownerId, search, actionDateFrom, actionDateTo, taskFilter, access.IsAdmin, access.UserId, page, pageSize);
            return Ok(result);
        }

        [HttpGet("api/CrmLead/{id:int}")]
        public async Task<ActionResult<CrmLeadDto>> GetLeadById(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            var result = await _crmService.GetLeadByIdAsync(id, access.StoreId, access.IsAdmin, access.UserId);
            if (result == null)
                return NotFound(new { message = "Lead not found." });

            return Ok(result);
        }

        [HttpPost("api/CrmLead")]
        public async Task<ActionResult<CrmLeadDto>> CreateLead([FromBody] CreateCrmLeadDto dto)
        {
            try
            {
                var currentStoreId = GetStoreId();

                var access = await GetAccessContextAsync(currentStoreId);
                if (!HasPermission(access, "CRM_CREATE_LEAD"))
                    return Forbid();

                if (!access.IsAdmin && !string.IsNullOrWhiteSpace(dto.OwnerId) && !string.Equals(dto.OwnerId, access.UserId, StringComparison.Ordinal))
                    return Forbid();

                dto.OwnerId ??= access.UserId;
                var result = await _crmService.CreateLeadAsync(dto, currentStoreId, access.UserId);
                await _activityLogService.LogAsync("CreateCrmLead", $"Created lead: {result.Name}", "CrmLead", result.Id.ToString());
                return CreatedAtAction(nameof(GetLeadById), new { id = result.Id }, result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmLead/{id:int}")]
        public async Task<ActionResult<CrmLeadDto>> UpdateLead(int id, [FromBody] UpdateCrmLeadDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_EDIT_LEAD"))
                return Forbid();

            var result = await _crmService.UpdateLeadAsync(id, dto, access.StoreId, access.UserId, access.IsAdmin, access.UserId);
            if (result == null)
                return NotFound(new { message = "Lead not found." });

            await _activityLogService.LogAsync("UpdateCrmLead", $"Updated lead: {result.Name}", "CrmLead", id.ToString());
            return Ok(result);
        }

        [HttpPost("api/CrmLead/import")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> ImportLeads(IFormFile file)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_CREATE_LEAD"))
                return Forbid();

            if (file == null || file.Length == 0)
                return BadRequest(new { message = "Please upload a valid Excel file." });

            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (ext != ".xlsx" && ext != ".xls")
                return BadRequest(new { message = "Only .xlsx or .xls files are supported." });

            using var stream = file.OpenReadStream();
            var result = await _crmService.ImportLeadsAsync(stream, access.StoreId, access.UserId);
            await _activityLogService.LogAsync("ImportCrmLeads", $"Imported {result.Imported} leads from Excel", "CrmLead", null);
            return Ok(result);
        }

        [HttpDelete("api/CrmLead/{id:int}")]
        public async Task<ActionResult> DeleteLead(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_DELETE_LEAD"))
                return Forbid();

            var deleted = await _crmService.DeleteLeadAsync(id, access.StoreId, access.UserId, access.IsAdmin, access.UserId);
            if (!deleted)
                return NotFound(new { message = "Lead not found." });

            await _activityLogService.LogAsync("DeleteCrmLead", $"Deleted lead #{id}", "CrmLead", id.ToString());
            return NoContent();
        }

        [HttpPost("api/CrmLead/{id:int}/close")]
        public async Task<ActionResult<CrmLeadDto>> CloseLead(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_EDIT_LEAD"))
                return Forbid();
            var result = await _crmService.CloseLeadAsync(id, access.StoreId, access.UserId);
            if (result == null) return NotFound();
            await _activityLogService.LogAsync("CloseCrmLead", $"Closed lead #{id}", "CrmLead", id.ToString());
            return Ok(result);
        }

        [HttpPost("api/CrmLead/{id:int}/open")]
        public async Task<ActionResult<CrmLeadDto>> OpenLead(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_EDIT_LEAD"))
                return Forbid();
            var result = await _crmService.OpenLeadAsync(id, access.StoreId, access.UserId);
            if (result == null) return NotFound();
            await _activityLogService.LogAsync("OpenCrmLead", $"Reopened lead #{id}", "CrmLead", id.ToString());
            return Ok(result);
        }

        [HttpPost("api/CrmLead/{id:int}/convert")]
        public async Task<ActionResult> ConvertLeadToCustomer(int id)
        {
            try
            {
                var access = await GetAccessContextAsync();
                var canManage = await _crmService.CanManageLeadAsync(id, access.StoreId, access.IsAdmin, access.UserId);
                if (!canManage)
                    return Forbid();
                var result = await _crmService.ConvertLeadToCustomerAsync(id, access.StoreId, access.UserId);
                if (result == null) return NotFound(new { message = "Lead not found." });
                await _activityLogService.LogAsync("ConvertCrmLead", $"Converted lead #{id} to customer #{result.Value.customerId}", "CrmLead", id.ToString());
                return Ok(new { lead = result.Value.lead, customerId = result.Value.customerId });
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("api/CrmLeadStage")]
        public async Task<ActionResult<List<CrmLeadStageDto>>> GetLeadStages()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            return Ok(await _crmService.GetLeadStagesAsync(access.StoreId));
        }

        [HttpPost("api/CrmLeadStage")]
        public async Task<ActionResult<CrmLeadStageDto>> CreateLeadStage([FromBody] CreateCrmLeadStageDto dto)
        {
            try
            {
                var currentStoreId = GetStoreId();
                if (IsStoreMismatch(dto.StoreId, currentStoreId))
                    return BadRequest(new { message = "StoreId is not valid for the current tenant." });

                var access = await GetAccessContextAsync(currentStoreId);
                if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                    return Forbid();

                var result = await _crmService.CreateLeadStageAsync(dto, currentStoreId, access.UserId);
                return CreatedAtAction(nameof(GetLeadStages), result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmLeadStage/{id:int}")]
        public async Task<ActionResult<CrmLeadStageDto>> UpdateLeadStage(int id, [FromBody] UpdateCrmLeadStageDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();

            var result = await _crmService.UpdateLeadStageAsync(id, dto, access.StoreId, access.UserId);
            if (result == null)
                return NotFound(new { message = "Lead stage not found." });

            return Ok(result);
        }

        [HttpDelete("api/CrmLeadStage/{id:int}")]
        public async Task<ActionResult> DeleteLeadStage(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();
            var deleted = await _crmService.DeleteLeadStageAsync(id, access.StoreId, access.UserId);
            if (!deleted) return NotFound(new { message = "Lead stage not found." });
            return NoContent();
        }

        [HttpGet("api/CrmLeadPriority")]
        public async Task<ActionResult<List<CrmLeadPriorityDto>>> GetLeadPriorities()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            return Ok(await _crmService.GetLeadPrioritiesAsync(access.StoreId));
        }

        [HttpPost("api/CrmLeadPriority")]
        public async Task<ActionResult<CrmLeadPriorityDto>> CreateLeadPriority([FromBody] CreateCrmLeadPriorityDto dto)
        {
            try
            {
                var currentStoreId = GetStoreId();
                if (IsStoreMismatch(dto.StoreId, currentStoreId))
                    return BadRequest(new { message = "StoreId is not valid for the current tenant." });

                var access = await GetAccessContextAsync(currentStoreId);
                if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                    return Forbid();

                var result = await _crmService.CreateLeadPriorityAsync(dto, currentStoreId, access.UserId);
                return CreatedAtAction(nameof(GetLeadPriorities), result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmLeadPriority/{id:int}")]
        public async Task<ActionResult<CrmLeadPriorityDto>> UpdateLeadPriority(int id, [FromBody] UpdateCrmLeadPriorityDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();
            var result = await _crmService.UpdateLeadPriorityAsync(id, dto, access.StoreId, access.UserId);
            if (result == null) return NotFound(new { message = "Priority not found." });
            return Ok(result);
        }

        [HttpDelete("api/CrmLeadPriority/{id:int}")]
        public async Task<ActionResult> DeleteLeadPriority(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();
            var deleted = await _crmService.DeleteLeadPriorityAsync(id, access.StoreId, access.UserId);
            if (!deleted) return NotFound(new { message = "Priority not found." });
            return NoContent();
        }

        [HttpGet("api/CrmLeadStatus")]
        public async Task<ActionResult<List<CrmLeadStatusDto>>> GetLeadStatuses()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();
            return Ok(await _crmService.GetLeadStatusesAsync(access.StoreId));
        }

        [HttpPost("api/CrmLeadStatus")]
        public async Task<ActionResult<CrmLeadStatusDto>> CreateLeadStatus([FromBody] CreateCrmLeadStatusDto dto)
        {
            try
            {
                var currentStoreId = GetStoreId();
                if (IsStoreMismatch(dto.StoreId, currentStoreId))
                    return BadRequest(new { message = "StoreId is not valid for the current tenant." });
                var access = await GetAccessContextAsync(currentStoreId);
                if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                    return Forbid();
                var result = await _crmService.CreateLeadStatusAsync(dto, currentStoreId, access.UserId);
                return CreatedAtAction(nameof(GetLeadStatuses), result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmLeadStatus/{id:int}")]
        public async Task<ActionResult<CrmLeadStatusDto>> UpdateLeadStatus(int id, [FromBody] UpdateCrmLeadStatusDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();
            var result = await _crmService.UpdateLeadStatusAsync(id, dto, access.StoreId, access.UserId);
            if (result == null) return NotFound(new { message = "Status not found." });
            return Ok(result);
        }

        [HttpDelete("api/CrmLeadStatus/{id:int}")]
        public async Task<ActionResult> DeleteLeadStatus(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();
            var deleted = await _crmService.DeleteLeadStatusAsync(id, access.StoreId, access.UserId);
            if (!deleted) return NotFound(new { message = "Status not found." });
            return NoContent();
        }

        [HttpGet("api/CrmLeadInteraction/{leadId:int}")]
        public async Task<IActionResult> GetLeadInteractions(
            int leadId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            if (!access.IsAdmin && !await _crmService.CanManageLeadAsync(leadId, access.StoreId, access.IsAdmin, access.UserId))
                return Forbid();

            return Ok(await _crmService.GetLeadInteractionsAsync(leadId, access.StoreId, page, pageSize));
        }

        [HttpPost("api/CrmLeadInteraction")]
        public async Task<ActionResult<CrmLeadInteractionDto>> CreateLeadInteraction([FromBody] CreateCrmLeadInteractionDto dto)
        {
            try
            {
                var currentStoreId = GetStoreId();
                if (IsStoreMismatch(dto.StoreId, currentStoreId))
                    return BadRequest(new { message = "StoreId is not valid for the current tenant." });

                var access = await GetAccessContextAsync(currentStoreId);
                if (!HasPermission(access, "CRM_CREATE_INTERACTION"))
                    return Forbid();

                if (!access.IsAdmin && !await _crmService.CanManageLeadAsync(dto.LeadId ?? 0, currentStoreId, access.IsAdmin, access.UserId))
                    return Forbid();

                var result = await _crmService.CreateLeadInteractionAsync(dto, currentStoreId, access.UserId);
                await _activityLogService.LogAsync("CreateCrmInteraction", $"Logged {result.InteractionType} interaction on lead #{result.LeadId}", "CrmLead", result.LeadId.ToString());
                return CreatedAtAction(nameof(GetLeadInteractions), new { leadId = result.LeadId }, result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmLeadInteraction/{id:int}")]
        public async Task<ActionResult<CrmLeadInteractionDto>> UpdateLeadInteraction(int id, [FromBody] UpdateCrmLeadInteractionDto dto)
        {
            try
            {
                var access = await GetAccessContextAsync();
                if (!HasPermission(access, "CRM_CREATE_INTERACTION"))
                    return Forbid();

                var result = await _crmService.UpdateLeadInteractionAsync(id, dto, access.StoreId, access.UserId);
                if (result == null) return NotFound();
                await _activityLogService.LogAsync("UpdateCrmInteraction", $"Updated {result.InteractionType} interaction #{id} on lead #{result.LeadId}", "CrmLead", result.LeadId.ToString());
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("api/CrmTask/{leadId:int}")]
        public async Task<IActionResult> GetTasks(
            int leadId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            if (!access.IsAdmin && !await _crmService.CanManageLeadAsync(leadId, access.StoreId, access.IsAdmin, access.UserId))
                return Forbid();

            return Ok(await _crmService.GetTasksAsync(leadId, access.StoreId, page, pageSize));
        }

        [HttpPost("api/CrmTask")]
        public async Task<ActionResult<CrmTaskDto>> CreateTask([FromBody] CreateCrmTaskDto dto)
        {
            try
            {
                var currentStoreId = GetStoreId();
                if (IsStoreMismatch(dto.StoreId, currentStoreId))
                    return BadRequest(new { message = "StoreId is not valid for the current tenant." });

                var access = await GetAccessContextAsync(currentStoreId);
                if (!HasPermission(access, "CRM_CREATE_TASK"))
                    return Forbid();

                if (!access.IsAdmin && !await _crmService.CanManageLeadAsync(dto.LeadId ?? 0, currentStoreId, access.IsAdmin, access.UserId))
                    return Forbid();

                var result = await _crmService.CreateTaskAsync(dto, currentStoreId, access.UserId);
                await _activityLogService.LogAsync("CreateCrmTask", $"Created {result.TaskType} task '{result.Title}' [{result.Status}] on lead #{result.LeadId}", "CrmLead", result.LeadId.ToString());
                return CreatedAtAction(nameof(GetTasks), new { leadId = result.LeadId }, result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmTask/{id:int}")]
        public async Task<ActionResult<CrmTaskDto>> UpdateTask(int id, [FromBody] UpdateCrmTaskDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_CREATE_TASK"))
                return Forbid();

            var result = await _crmService.UpdateTaskAsync(id, dto, access.StoreId, access.UserId);
            if (result == null)
                return NotFound(new { message = "Task not found." });

            await _activityLogService.LogAsync("UpdateCrmTask", $"Updated {result.TaskType} task '{result.Title}' [{result.Status}] on lead #{result.LeadId}", "CrmLead", result.LeadId.ToString());
            return Ok(result);
        }

        [HttpPut("api/CrmTask/{id:int}/complete")]
        public async Task<ActionResult<CompleteCrmTaskResultDto>> CompleteTask(int id, [FromBody] CompleteCrmTaskDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_CREATE_TASK"))
                return Forbid();

            try
            {
                var result = await _crmService.CompleteTaskAsync(id, dto, access.StoreId, access.UserId);
                if (result == null)
                    return NotFound(new { message = "Task not found." });

                var logDetail = result.NextTask == null
                    ? $"Completed task #{id} on lead #{result.CompletedTask.LeadId} (Rejected)"
                    : $"Completed task #{id} and scheduled {result.NextTask.TaskType} task #{result.NextTask.Id} on lead #{result.CompletedTask.LeadId}";
                await _activityLogService.LogAsync("CompleteCrmTask", logDetail, "CrmLead", result.CompletedTask.LeadId.ToString());
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpDelete("api/CrmTask/{id:int}")]
        public async Task<ActionResult> DeleteTask(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_CREATE_TASK"))
                return Forbid();

            var taskLeadId = await _db.CrmTasks.Where(t => t.Id == id).Select(t => t.LeadId).FirstOrDefaultAsync();
            var deleted = await _crmService.DeleteTaskAsync(id, access.StoreId, access.UserId);
            if (!deleted)
                return NotFound(new { message = "Task not found." });

            await _activityLogService.LogAsync("DeleteCrmTask", $"Deleted task #{id} from lead #{taskLeadId}", "CrmLead", taskLeadId.ToString());
            return NoContent();
        }

        [HttpGet("api/CrmProposal/{leadId:int}")]
        public async Task<IActionResult> GetProposals(
            int leadId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            if (!access.IsAdmin && !await _crmService.CanManageLeadAsync(leadId, access.StoreId, access.IsAdmin, access.UserId))
                return Forbid();

            return Ok(await _crmService.GetProposalsAsync(leadId, access.StoreId, page, pageSize));
        }

        [HttpPost("api/CrmProposal")]
        public async Task<ActionResult<CrmProposalDto>> CreateProposal([FromBody] CreateCrmProposalDto dto)
        {
            try
            {
                var currentStoreId = GetStoreId();
                if (IsStoreMismatch(dto.StoreId, currentStoreId))
                    return BadRequest(new { message = "StoreId is not valid for the current tenant." });

                var access = await GetAccessContextAsync(currentStoreId);
                if (!HasPermission(access, "CRM_CREATE_PROPOSAL"))
                    return Forbid();

                if (!access.IsAdmin && !await _crmService.CanManageLeadAsync(dto.LeadId ?? 0, currentStoreId, access.IsAdmin, access.UserId))
                    return Forbid();

                var result = await _crmService.CreateProposalAsync(dto, currentStoreId, access.UserId);
                await _activityLogService.LogAsync("CreateCrmProposal", $"Created proposal '{result.ProposalName}' on lead #{result.LeadId}", "CrmLead", result.LeadId.ToString());
                return CreatedAtAction(nameof(GetProposals), new { leadId = result.LeadId }, result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmProposal/{id:int}")]
        public async Task<ActionResult<CrmProposalDto>> UpdateProposal(int id, [FromBody] UpdateCrmProposalDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_CREATE_PROPOSAL"))
                return Forbid();

            var result = await _crmService.UpdateProposalAsync(id, dto, access.StoreId, access.UserId);
            if (result == null)
                return NotFound(new { message = "Proposal not found." });

            await _activityLogService.LogAsync("UpdateCrmProposal", $"Updated proposal '{result.ProposalName}' on lead #{result.LeadId}", "CrmLead", result.LeadId.ToString());
            return Ok(result);
        }

        [HttpDelete("api/CrmProposal/{id:int}")]
        public async Task<ActionResult> DeleteProposal(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_CREATE_PROPOSAL"))
                return Forbid();
            var proposalLeadId = await _db.CrmProposals.Where(p => p.Id == id).Select(p => p.LeadId).FirstOrDefaultAsync();
            var deleted = await _crmService.DeleteProposalAsync(id, access.StoreId, access.UserId);
            if (!deleted) return NotFound(new { message = "Proposal not found." });
            await _activityLogService.LogAsync("DeleteCrmProposal", $"Deleted proposal #{id} from lead #{proposalLeadId}", "CrmLead", proposalLeadId.ToString());
            return NoContent();
        }

        [HttpPost("api/CrmProposal/{id:int}/revise")]
        public async Task<ActionResult<CrmProposalDto>> ReviseProposal(int id, [FromBody] ReviseProposalDto? dto = null)
        {
            try
            {
                var access = await GetAccessContextAsync();
                if (!HasPermission(access, "CRM_CREATE_PROPOSAL"))
                    return Forbid();

                var result = await _crmService.ReviseProposalAsync(id, dto, access.StoreId, access.UserId);
                await _activityLogService.LogAsync("ReviseCrmProposal", $"Created revision #{result.RevisionNumber} of proposal #{id}", "CrmLead", result.LeadId.ToString());
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("api/CrmProposalStage")]
        public async Task<ActionResult<List<CrmProposalStageDto>>> GetProposalStages()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            return Ok(await _crmService.GetProposalStagesAsync(access.StoreId));
        }

        [HttpPost("api/CrmProposalStage")]
        public async Task<ActionResult<CrmProposalStageDto>> CreateProposalStage([FromBody] CreateCrmProposalStageDto dto)
        {
            try
            {
                var currentStoreId = GetStoreId();
                if (IsStoreMismatch(dto.StoreId, currentStoreId))
                    return BadRequest(new { message = "StoreId is not valid for the current tenant." });

                var access = await GetAccessContextAsync(currentStoreId);
                if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                    return Forbid();

                var result = await _crmService.CreateProposalStageAsync(dto, currentStoreId, access.UserId);
                return CreatedAtAction(nameof(GetProposalStages), result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmProposalStage/{id:int}")]
        public async Task<ActionResult<CrmProposalStageDto>> UpdateProposalStage(int id, [FromBody] UpdateCrmProposalStageDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();
            var result = await _crmService.UpdateProposalStageAsync(id, dto, access.StoreId, access.UserId);
            if (result == null) return NotFound(new { message = "Proposal stage not found." });
            return Ok(result);
        }

        [HttpDelete("api/CrmProposalStage/{id:int}")]
        public async Task<ActionResult> DeleteProposalStage(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();
            var deleted = await _crmService.DeleteProposalStageAsync(id, access.StoreId, access.UserId);
            if (!deleted) return NotFound(new { message = "Proposal stage not found." });
            return NoContent();
        }

        [HttpPost("api/CrmLeadAssignment")]
        public async Task<ActionResult<CrmLeadAssignmentDto>> AssignLead([FromBody] AssignCrmLeadDto dto)
        {
            var currentStoreId = GetStoreId();
            if (IsStoreMismatch(dto.StoreId, currentStoreId))
                return BadRequest(new { message = "StoreId is not valid for the current tenant." });

            var access = await GetAccessContextAsync(currentStoreId);
            if (!HasPermission(access, "CRM_ASSIGN_LEAD") || !access.IsAdmin)
                return Forbid();

            try
            {
                var result = await _crmService.AssignLeadAsync(dto, currentStoreId, access.UserId);
                return CreatedAtAction(nameof(GetLeadAssignments), new { leadId = result.LeadId }, result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpGet("api/CrmLeadAssignment/{leadId:int}")]
        public async Task<ActionResult<List<CrmLeadAssignmentDto>>> GetLeadAssignments(int leadId)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            if (!access.IsAdmin && !await _crmService.CanManageLeadAsync(leadId, access.StoreId, access.IsAdmin, access.UserId))
                return Forbid();

            return Ok(await _crmService.GetLeadAssignmentsAsync(leadId, access.StoreId));
        }

        [HttpGet("api/CrmDashboard/summary")]
        public async Task<ActionResult<CrmDashboardSummaryDto>> GetDashboardSummary()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW_DASHBOARD"))
                return Forbid();

            var storeId = access.StoreId;
            if (access.IsAdmin)
            {
                return Ok(await _crmService.GetDashboardSummaryAsync(storeId));
            }

            var userDashboard = await _crmService.GetUserDashboardAsync(access.UserId!, storeId);
            return Ok(new CrmDashboardSummaryDto
            {
                TotalLeads = userDashboard.LeadsHeld,
                CallsMade = userDashboard.CallsMade,
                WhatsAppSent = userDashboard.WhatsAppSent,
                SmsSent = 0,
                EmailsSent = 0,
                ProposalsSent = userDashboard.ProposalsSent,
                MeetingsCompleted = userDashboard.MeetingsCompleted
            });
        }

        [HttpGet("api/CrmDashboard/user/{userId}")]
        public async Task<ActionResult<CrmDashboardUserDto>> GetUserDashboard(string userId)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW_DASHBOARD"))
                return Forbid();

            if (!access.IsAdmin && !string.Equals(userId, access.UserId, StringComparison.Ordinal))
                return Forbid();

            // Admin mode (includes unowned leads/tasks) only when admin views their OWN dashboard
            var isOwnDashboard = access.IsAdmin && string.Equals(userId, access.UserId, StringComparison.Ordinal);
            return Ok(await _crmService.GetUserDashboardAsync(userId, access.StoreId, isOwnDashboard));
        }

        [HttpGet("api/CrmDashboard/user/{userId}/leads")]
        public async Task<IActionResult> GetUserLeadDetail(
            string userId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW_DASHBOARD"))
                return Forbid();

            if (!access.IsAdmin && !string.Equals(userId, access.UserId, StringComparison.Ordinal))
                return Forbid();

            var isOwnDashboard = access.IsAdmin && string.Equals(userId, access.UserId, StringComparison.Ordinal);
            page = Math.Max(1, page);
            pageSize = Math.Min(Math.Max(1, pageSize), 100);
            return Ok(await _crmService.GetUserLeadDetailAsync(userId, access.StoreId, isOwnDashboard, page, pageSize));
        }

        [HttpGet("api/CrmDashboard/user/{userId}/tasks")]
        public async Task<IActionResult> GetUserTaskDetail(
            string userId,
            [FromQuery] string filter = "today",
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW_DASHBOARD"))
                return Forbid();

            if (!access.IsAdmin && !string.Equals(userId, access.UserId, StringComparison.Ordinal))
                return Forbid();

            var isOwnDashboard = access.IsAdmin && string.Equals(userId, access.UserId, StringComparison.Ordinal);
            page = Math.Max(1, page);
            pageSize = Math.Min(Math.Max(1, pageSize), 100);
            return Ok(await _crmService.GetUserTaskDetailAsync(userId, access.StoreId, filter, page, pageSize, isOwnDashboard));
        }

        [HttpGet("api/CrmDashboard/user/{userId}/interactions")]
        public async Task<IActionResult> GetUserInteractionDetail(
            string userId,
            [FromQuery] string? type,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW_DASHBOARD"))
                return Forbid();

            if (!access.IsAdmin && !string.Equals(userId, access.UserId, StringComparison.Ordinal))
                return Forbid();

            page = Math.Max(1, page);
            pageSize = Math.Min(Math.Max(1, pageSize), 100);
            return Ok(await _crmService.GetUserInteractionDetailAsync(userId, access.StoreId, type, page, pageSize));
        }

        [HttpGet("api/CrmDashboard/user/{userId}/proposals")]
        public async Task<IActionResult> GetUserProposalDetail(
            string userId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW_DASHBOARD"))
                return Forbid();

            if (!access.IsAdmin && !string.Equals(userId, access.UserId, StringComparison.Ordinal))
                return Forbid();

            page = Math.Max(1, page);
            pageSize = Math.Min(Math.Max(1, pageSize), 100);
            return Ok(await _crmService.GetUserProposalDetailAsync(userId, access.StoreId, page, pageSize));
        }

        [HttpGet("api/CrmNotifications")]
        public async Task<ActionResult<CrmNotificationDto>> GetNotifications()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();
            return Ok(await _crmService.GetNotificationsAsync(access.StoreId, access.IsAdmin, access.UserId));
        }

        [HttpGet("api/CrmNotifications/count")]
        public async Task<ActionResult<int>> GetNotificationsCount()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();
            var count = await _crmService.GetNotificationsCountAsync(access.StoreId, access.IsAdmin, access.UserId);
            return Ok(new { count });
        }

        [HttpGet("api/CrmActivityLog")]
        public async Task<IActionResult> GetCrmActivityLogs(
            [FromQuery] string? userId,
            [FromQuery] string? action,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] string? search,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            if (!access.StoreId.HasValue)
                return BadRequest(new { message = "Store context not found." });

            // Non-admin can only see their own activity
            var effectiveUserId = access.IsAdmin ? userId : access.UserId;

            var filter = new ActivityLogFilter
            {
                StoreId = access.StoreId.Value,
                UserId = effectiveUserId,
                Action = action,
                FromDate = fromDate,
                ToDate = toDate,
                Search = search,
                Page = Math.Max(1, page),
                PageSize = Math.Min(Math.Max(1, pageSize), 100),
                EntityType = "CrmLead"
            };

            var result = await _activityLogService.GetLogsAsync(filter);
            return Ok(result);
        }

        [HttpGet("api/CrmActivityLog/lead/{leadId:int}")]
        public async Task<IActionResult> GetLeadActivityLogs(
            int leadId,
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 50)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            if (!access.StoreId.HasValue)
                return BadRequest(new { message = "Store context not found." });

            if (!access.IsAdmin && !await _crmService.CanManageLeadAsync(leadId, access.StoreId, access.IsAdmin, access.UserId))
                return Forbid();

            var filter = new ActivityLogFilter
            {
                StoreId = access.StoreId.Value,
                EntityType = "CrmLead",
                FromDate = fromDate,
                ToDate = toDate,
                Page = Math.Max(1, page),
                PageSize = Math.Min(Math.Max(1, pageSize), 100),
                EntityId = leadId.ToString()
            };

            var result = await _activityLogService.GetLogsAsync(filter);
            return Ok(result);
        }

        // ============================================
        // CRM PRODUCT
        // ============================================

        [HttpGet("api/CrmProduct")]
        public async Task<IActionResult> GetCrmProducts([FromQuery] string? search, [FromQuery] int? categoryId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var access = await GetAccessContextAsync();
            var result = await _crmService.GetCrmProductsAsync(access.StoreId, search, page, Math.Min(pageSize, 100));
            return Ok(result);
        }

        [HttpPost("api/CrmProduct")]
        public async Task<IActionResult> CreateCrmProduct([FromBody] CreateCrmProductDto dto)
        {
            var access = await GetAccessContextAsync();
            var result = await _crmService.CreateCrmProductAsync(dto, access.StoreId, access.UserId);
            return Ok(result);
        }

        [HttpPut("api/CrmProduct/{id:int}")]
        public async Task<IActionResult> UpdateCrmProduct(int id, [FromBody] UpdateCrmProductDto dto)
        {
            var access = await GetAccessContextAsync();
            var result = await _crmService.UpdateCrmProductAsync(id, dto, access.StoreId, access.UserId);
            if (result == null) return NotFound();
            return Ok(result);
        }

        // ─── CRM Product Categories ────────────────────────────────────────────────

        [HttpGet("api/CrmProductCategory")]
        public async Task<IActionResult> GetCrmProductCategories()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            var result = await _crmService.GetCrmProductCategoriesAsync(access.StoreId);
            return Ok(result);
        }

        [HttpPost("api/CrmProductCategory")]
        public async Task<IActionResult> CreateCrmProductCategory([FromBody] CreateCrmProductCategoryDto dto)
        {
            try
            {
                var access = await GetAccessContextAsync();
                if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                    return Forbid();

                var result = await _crmService.CreateCrmProductCategoryAsync(dto, access.StoreId, access.UserId);
                await _activityLogService.LogAsync("CreateCrmProductCategory", $"Created CRM product category: {result.CategoryName}", "CrmProductCategory", result.Id.ToString());
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        [HttpPut("api/CrmProductCategory/{id:int}")]
        public async Task<IActionResult> UpdateCrmProductCategory(int id, [FromBody] UpdateCrmProductCategoryDto dto)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();

            var result = await _crmService.UpdateCrmProductCategoryAsync(id, dto, access.StoreId, access.UserId);
            if (result == null) return NotFound(new { message = "Category not found." });
            return Ok(result);
        }

        [HttpDelete("api/CrmProductCategory/{id:int}")]
        public async Task<IActionResult> DeleteCrmProductCategory(int id)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                return Forbid();

            var deleted = await _crmService.DeleteCrmProductCategoryAsync(id, access.StoreId);
            if (!deleted) return NotFound(new { message = "Category not found." });
            return NoContent();
        }

        [HttpGet("api/CrmProductCategory/{categoryId}/products")]
        public async Task<IActionResult> GetProductsByCategory(
            int categoryId,
            [FromQuery] string? search,
            [FromQuery] int? branchId,
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 30)
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            page = Math.Max(1, page);
            pageSize = Math.Min(Math.Max(1, pageSize), 100);

            var result = await _crmService.GetProductsByCategoryAsync(categoryId, access.StoreId, branchId, search, page, pageSize);
            return Ok(result);
        }

        [HttpPost("api/CrmProduct/backfill-categories")]
        public async Task<IActionResult> BackfillCrmProductCategories()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();
            var count = await _crmService.BackfillCrmProductCategoriesAsync(access.StoreId);
            return Ok(new { updated = count });
        }

        [HttpGet("api/CrmProduct/dropdown")]
        public async Task<IActionResult> GetProductDropdown([FromQuery] string? search, [FromQuery] int page = 1, [FromQuery] int pageSize = 20)
        {
            var access = await GetAccessContextAsync();
            var result = await _crmService.GetProductDropdownAsync(access.StoreId, search, page, Math.Min(pageSize, 100));
            return Ok(result);
        }

        // ─── Combined Settings ─────────────────────────────────────────────────────

        [HttpGet("api/CrmSettings/all")]
        public async Task<IActionResult> GetAllSettings()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            var labels = new List<string>
            {
                "Lead Stages",
                "Priorities",
                "Statuses",
                "Proposal Stages",
                "CRM Products",
                "Activity Log",
                "Proposal Setting"
            };

            return Ok(labels);
        }

        // ─── Proposal Prefix / Suffix Setting ─────────────────────────────────────

        [HttpGet("api/CrmProposalSetting")]
        public async Task<IActionResult> GetProposalSetting()
        {
            var access = await GetAccessContextAsync();
            if (!HasPermission(access, "CRM_VIEW"))
                return Forbid();

            var result = await _crmService.GetProposalSettingAsync(access.StoreId);
            return Ok(result);
        }

        [HttpPut("api/CrmProposalSetting")]
        [Consumes("multipart/form-data")]
        public async Task<IActionResult> UpsertProposalSetting([FromForm] UpsertCrmProposalSettingDto dto)
        {
            try
            {
                var access = await GetAccessContextAsync();
                if (!HasPermission(access, "CRM_MANAGE_MASTERS") || !access.IsAdmin)
                    return Forbid();

                if (dto.CompanyLogoFile != null)
                    dto.CompanyLogoUrl = await SaveProposalSettingFileAsync(dto.CompanyLogoFile, "logos");
                if (dto.CompanySealFile != null)
                    dto.CompanySealUrl = await SaveProposalSettingFileAsync(dto.CompanySealFile, "seals");

                var result = await _crmService.UpsertProposalSettingAsync(dto, access.StoreId, access.UserId);
                await _activityLogService.LogAsync("UpsertCrmProposalSetting", $"Updated proposal settings", "CrmProposalSetting", null);
                return Ok(result);
            }
            catch (InvalidOperationException ex)
            {
                return BadRequest(new { message = ex.Message });
            }
        }

        private async Task<string> SaveProposalSettingFileAsync(IFormFile file, string subfolder)
        {
            var allowedExt = new[] { ".jpg", ".jpeg", ".png", ".webp" };
            var ext = Path.GetExtension(file.FileName).ToLowerInvariant();
            if (!allowedExt.Contains(ext))
                throw new InvalidOperationException($"Only image files are allowed ({string.Join(", ", allowedExt)})");

            var webRoot = _env.WebRootPath ?? Path.Combine(Directory.GetCurrentDirectory(), "wwwroot");
            var folder = Path.Combine(webRoot, "uploads", "crm", subfolder);
            if (!Directory.Exists(folder))
                Directory.CreateDirectory(folder);

            var uniqueName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(folder, uniqueName);
            using var stream = new FileStream(filePath, FileMode.Create);
            await file.CopyToAsync(stream);
            return $"/uploads/crm/{subfolder}/{uniqueName}";
        }
    }
}
