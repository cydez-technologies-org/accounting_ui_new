using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class UserSalaryInfoController : ControllerBase
    {
        private static readonly string[] AllowedRoleTypes = { "Full Time", "Part Time" };
        private static readonly string[] AllowedSalaryTypes = { "Monthly", "Weekly", "Daily" };

        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;
        private readonly UserManager<ApplicationUser> _userManager;

        public UserSalaryInfoController(
            ApplicationDbContext context,
            ITenantService tenantService,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _tenantService = tenantService;
            _userManager = userManager;
        }

        // GET: api/UserSalaryInfo?branchId=15  (all store users with their salary info; null until set)
        [HttpGet]
        public async Task<ActionResult> GetAll([FromQuery] string? search = null, [FromQuery] int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var userIds = await _context.StoreUsers
                .Where(su => su.StoreId == storeId && (branchId == null || su.BranchId == branchId))
                .Select(su => su.UserId)
                .Distinct()
                .ToListAsync();

            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .ToListAsync();

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                users = users
                    .Where(u => (u.FullName ?? string.Empty).Contains(term, StringComparison.OrdinalIgnoreCase))
                    .ToList();
            }

            var salaryByUserId = await _context.UserSalaryInfos
                .Where(s => s.StoreId == storeId && userIds.Contains(s.UserId))
                .ToDictionaryAsync(s => s.UserId, s => s);

            var result = new List<object>();
            foreach (var user in users.OrderBy(u => u.FullName))
            {
                var roles = await _userManager.GetRolesAsync(user);
                salaryByUserId.TryGetValue(user.Id, out var salary);
                result.Add(ToResponse(user, roles.FirstOrDefault() ?? "Staff", salary));
            }

            return Ok(result);
        }

        // GET: api/UserSalaryInfo/{userId}
        [HttpGet("{userId}")]
        public async Task<ActionResult> GetByUser(string userId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var belongsToStore = await _context.StoreUsers
                .AnyAsync(su => su.StoreId == storeId && su.UserId == userId);
            if (!belongsToStore)
                return NotFound(new { message = "User not found in this store" });

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return NotFound(new { message = "User not found" });

            var roles = await _userManager.GetRolesAsync(user);
            var salary = await _context.UserSalaryInfos
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.UserId == userId);

            return Ok(ToResponse(user, roles.FirstOrDefault() ?? "Staff", salary));
        }

        // PUT: api/UserSalaryInfo/{userId}?branchId=15  (create or update salary info)
        [HttpPut("{userId}")]
        public async Task<ActionResult> Upsert(string userId, [FromBody] UpsertUserSalaryInfoDto dto, [FromQuery] int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var belongsToStore = await _context.StoreUsers
                .AnyAsync(su => su.StoreId == storeId && su.UserId == userId && (branchId == null || su.BranchId == branchId));
            if (!belongsToStore)
                return NotFound(new { message = "User not found in this store" });

            var roleType = NormalizeOption(dto.RoleType, AllowedRoleTypes);
            if (dto.RoleType != null && roleType == null)
                return BadRequest(new { message = "RoleType must be 'Full Time' or 'Part Time'" });

            var salaryType = NormalizeOption(dto.SalaryType, AllowedSalaryTypes);
            if (dto.SalaryType != null && salaryType == null)
                return BadRequest(new { message = "SalaryType must be 'Monthly', 'Weekly', or 'Daily'" });

            if (dto.Salary.HasValue && dto.Salary.Value < 0)
                return BadRequest(new { message = "Salary cannot be negative" });

            if (dto.DaysCount.HasValue && dto.DaysCount.Value < 0)
                return BadRequest(new { message = "DaysCount cannot be negative" });

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var entity = await _context.UserSalaryInfos
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.UserId == userId);

            if (entity == null)
            {
                entity = new UserSalaryInfo
                {
                    StoreId = storeId.Value,
                    UserId = userId,
                    CreatedAt = now,
                    UpdatedAt = now
                };
                _context.UserSalaryInfos.Add(entity);
            }
            else
            {
                entity.UpdatedAt = now;
            }

            entity.RoleType = roleType;
            entity.Salary = dto.Salary;
            entity.SalaryType = salaryType;
            entity.DaysCount = dto.DaysCount;

            await _context.SaveChangesAsync();

            var user = await _userManager.FindByIdAsync(userId);
            var roles = user == null ? new List<string>() : (await _userManager.GetRolesAsync(user)).ToList();

            return Ok(new
            {
                message = "Salary info saved successfully",
                data = ToResponse(user, roles.FirstOrDefault() ?? "Staff", entity)
            });
        }

        // PUT: api/UserSalaryInfo  (bulk create/update salary info)
        [HttpPut]
        public async Task<ActionResult> BulkUpsert([FromBody] BulkUserSalaryInfoDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            if (dto.Users == null || dto.Users.Count == 0)
                return BadRequest(new { message = "At least one salary entry is required" });

            var duplicate = dto.Users
                .GroupBy(u => u.UserId)
                .FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
                return BadRequest(new { message = $"Duplicate entry for user '{duplicate.Key}'" });

            var normalized = new List<(UserSalaryItemDto Item, string? RoleType, string? SalaryType)>();
            foreach (var item in dto.Users)
            {
                var roleType = NormalizeOption(item.RoleType, AllowedRoleTypes);
                if (item.RoleType != null && roleType == null)
                    return BadRequest(new { message = $"User '{item.UserId}': RoleType must be 'Full Time' or 'Part Time'" });

                var salaryType = NormalizeOption(item.SalaryType, AllowedSalaryTypes);
                if (item.SalaryType != null && salaryType == null)
                    return BadRequest(new { message = $"User '{item.UserId}': SalaryType must be 'Monthly', 'Weekly', or 'Daily'" });

                if (item.Salary.HasValue && item.Salary.Value < 0)
                    return BadRequest(new { message = $"User '{item.UserId}': Salary cannot be negative" });

                if (item.DaysCount.HasValue && item.DaysCount.Value < 0)
                    return BadRequest(new { message = $"User '{item.UserId}': DaysCount cannot be negative" });

                normalized.Add((item, roleType, salaryType));
            }

            var requestUserIds = dto.Users.Select(u => u.UserId).ToList();
            var validUserIds = await _context.StoreUsers
                .Where(su => su.StoreId == storeId
                    && requestUserIds.Contains(su.UserId)
                    && (dto.BranchId == null || su.BranchId == dto.BranchId))
                .Select(su => su.UserId)
                .Distinct()
                .ToListAsync();

            var missing = requestUserIds.FirstOrDefault(id => !validUserIds.Contains(id));
            if (missing != null)
                return BadRequest(new { message = $"User '{missing}' not found in this store" });

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var existing = await _context.UserSalaryInfos
                .Where(s => s.StoreId == storeId && requestUserIds.Contains(s.UserId))
                .ToDictionaryAsync(s => s.UserId, s => s);

            foreach (var (item, roleType, salaryType) in normalized)
            {
                if (existing.TryGetValue(item.UserId, out var entity))
                {
                    entity.UpdatedAt = now;
                }
                else
                {
                    entity = new UserSalaryInfo
                    {
                        StoreId = storeId.Value,
                        UserId = item.UserId,
                        CreatedAt = now,
                        UpdatedAt = now
                    };
                    _context.UserSalaryInfos.Add(entity);
                    existing[item.UserId] = entity;
                }

                entity.RoleType = roleType;
                entity.Salary = item.Salary;
                entity.SalaryType = salaryType;
                entity.DaysCount = item.DaysCount;
            }

            await _context.SaveChangesAsync();

            var users = await _userManager.Users
                .Where(u => requestUserIds.Contains(u.Id))
                .ToListAsync();

            var result = new List<object>();
            foreach (var user in users.OrderBy(u => u.FullName))
            {
                var roles = await _userManager.GetRolesAsync(user);
                existing.TryGetValue(user.Id, out var salary);
                result.Add(ToResponse(user, roles.FirstOrDefault() ?? "Staff", salary));
            }

            return Ok(new { message = "Salary info saved successfully", data = result });
        }

        private static string? NormalizeOption(string? value, string[] allowed)
        {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            return allowed.FirstOrDefault(a => a.Equals(value.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private static object ToResponse(ApplicationUser? user, string role, UserSalaryInfo? salary) => new
        {
            userId = user?.Id,
            fullName = user?.FullName ?? string.Empty,
            role,
            roleType = salary?.RoleType,
            salary = salary?.Salary,
            salaryType = salary?.SalaryType,
            daysCount = salary?.DaysCount
        };
    }

    public class UpsertUserSalaryInfoDto
    {
        public string? RoleType { get; set; }
        public decimal? Salary { get; set; }
        public string? SalaryType { get; set; }
        public int? DaysCount { get; set; }
    }

    public class BulkUserSalaryInfoDto
    {
        public int? BranchId { get; set; }
        public List<UserSalaryItemDto> Users { get; set; } = new();
    }

    public class UserSalaryItemDto
    {
        public string UserId { get; set; } = string.Empty;
        public string? RoleType { get; set; }
        public decimal? Salary { get; set; }
        public string? SalaryType { get; set; }
        public int? DaysCount { get; set; }
    }
}
