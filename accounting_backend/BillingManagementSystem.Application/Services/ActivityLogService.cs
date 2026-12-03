using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Http;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public interface IActivityLogService
    {
        Task LogAsync(string action, string? description = null, string? entityType = null, string? entityId = null, string? changes = null, decimal? amountBefore = null, decimal? amountAfter = null);
        Task LogAsync(string userId, int? storeId, int? branchId, string action, string? description = null, string? entityType = null, string? entityId = null, string? changes = null, decimal? amountBefore = null, decimal? amountAfter = null);
        Task<ActivityLogPagedResult> GetLogsAsync(ActivityLogFilter filter);
    }

    public class ActivityLogService : IActivityLogService
    {
        private readonly ApplicationDbContext _db;
        private readonly IHttpContextAccessor _httpContextAccessor;
        private readonly ITenantService _tenantService;

        public ActivityLogService(ApplicationDbContext db, IHttpContextAccessor httpContextAccessor, ITenantService tenantService)
        {
            _db = db;
            _httpContextAccessor = httpContextAccessor;
            _tenantService = tenantService;
        }

        public async Task LogAsync(string action, string? description = null, string? entityType = null, string? entityId = null, string? changes = null, decimal? amountBefore = null, decimal? amountAfter = null)
        {
            var httpContext = _httpContextAccessor.HttpContext;
            if (httpContext == null) return;

            var userId = httpContext.User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId)) return;

            var storeId = httpContext.User.FindFirstValue("StoreId");
            var branchId = httpContext.User.FindFirstValue("BranchId");

            await LogAsync(
                userId,
                string.IsNullOrEmpty(storeId) ? null : int.Parse(storeId),
                string.IsNullOrEmpty(branchId) ? null : int.Parse(branchId),
                action, description, entityType, entityId, changes, amountBefore, amountAfter);
        }

        public async Task LogAsync(string userId, int? storeId, int? branchId, string action, string? description = null, string? entityType = null, string? entityId = null, string? changes = null, decimal? amountBefore = null, decimal? amountAfter = null)
        {
            var httpContext = _httpContextAccessor.HttpContext;

            var log = new UserActivityLog
            {
                UserId = userId,
                StoreId = storeId,
                BranchId = branchId,
                Action = action,
                Description = description,
                EntityType = entityType,
                EntityId = entityId,
                Changes = changes,
                AmountBefore = amountBefore,
                AmountAfter = amountAfter,
                IpAddress = httpContext?.Connection.RemoteIpAddress?.ToString(),
                UserAgent = httpContext?.Request.Headers["User-Agent"].FirstOrDefault(),
                Timestamp = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            _db.UserActivityLogs.Add(log);
            await _db.SaveChangesAsync();
        }

        public async Task<ActivityLogPagedResult> GetLogsAsync(ActivityLogFilter filter)
        {
            var query = _db.UserActivityLogs
                .Include(l => l.User)
                .AsNoTracking()
                .Where(l => l.StoreId == filter.StoreId);

            if (filter.BranchId.HasValue)
                query = query.Where(l => l.BranchId == filter.BranchId);

            if (!string.IsNullOrEmpty(filter.UserId))
                query = query.Where(l => l.UserId == filter.UserId);

            if (!string.IsNullOrEmpty(filter.Action))
                query = query.Where(l => l.Action == filter.Action);

            if (filter.FromDate.HasValue)
                query = query.Where(l => l.Timestamp >= filter.FromDate.Value);

            if (filter.ToDate.HasValue)
            {
                var endDate = filter.ToDate.Value.Date.AddDays(1).AddTicks(-1);
                query = query.Where(l => l.Timestamp <= endDate);
            }

            if (!string.IsNullOrEmpty(filter.Search))
                query = query.Where(l =>
                    (l.Description != null && l.Description.Contains(filter.Search)) ||
                    (l.User != null && l.User.FullName != null && l.User.FullName.Contains(filter.Search)));

            if (!string.IsNullOrEmpty(filter.EntityType))
                query = query.Where(l => l.EntityType == filter.EntityType);

            if (!string.IsNullOrEmpty(filter.EntityId))
                query = query.Where(l => l.EntityId == filter.EntityId);

            var totalCount = await query.CountAsync();

            var logs = await query
                .OrderByDescending(l => l.Timestamp)
                .Skip((filter.Page - 1) * filter.PageSize)
                .Take(filter.PageSize)
                .Select(l => new ActivityLogDto
                {
                    Id = l.Id,
                    UserId = l.UserId,
                    UserName = l.User != null ? l.User.FullName : null,
                    UserEmail = l.User != null ? l.User.Email : null,
                    Action = l.Action,
                    Description = l.Description,
                    EntityType = l.EntityType,
                    EntityId = l.EntityId,
                    IpAddress = l.IpAddress,
                    BranchId = l.BranchId,
                    Timestamp = l.Timestamp
                })
                .ToListAsync();

            // Get user roles
            var userIds = logs.Select(l => l.UserId).Distinct().ToList();
            var userRoles = await _db.UserRoles
                .Where(ur => userIds.Contains(ur.UserId))
                .Join(_db.Roles, ur => ur.RoleId, r => r.Id, (ur, r) => new { ur.UserId, r.Name })
                .ToDictionaryAsync(x => x.UserId, x => x.Name ?? "");

            foreach (var log in logs)
            {
                log.Role = userRoles.ContainsKey(log.UserId) ? userRoles[log.UserId] : "";
            }

            return new ActivityLogPagedResult
            {
                Logs = logs,
                TotalCount = totalCount,
                Page = filter.Page,
                PageSize = filter.PageSize
            };
        }
    }

    public class ActivityLogFilter
    {
        public int StoreId { get; set; }
        public int? BranchId { get; set; }
        public string? UserId { get; set; }
        public string? Action { get; set; }
        public DateTime? FromDate { get; set; }
        public DateTime? ToDate { get; set; }
        public string? Search { get; set; }
        public string? EntityType { get; set; }
        public string? EntityId { get; set; }
        public int Page { get; set; } = 1;
        public int PageSize { get; set; } = 50;
    }

    public class ActivityLogDto
    {
        public long Id { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string? UserName { get; set; }
        public string? UserEmail { get; set; }
        public string? Role { get; set; }
        public string Action { get; set; } = string.Empty;
        public string? Description { get; set; }
        public string? EntityType { get; set; }
        public string? EntityId { get; set; }
        public string? IpAddress { get; set; }
        public int? BranchId { get; set; }
        public DateTime Timestamp { get; set; }
    }

    public class ActivityLogPagedResult
    {
        public List<ActivityLogDto> Logs { get; set; } = new();
        public int TotalCount { get; set; }
        public int Page { get; set; }
        public int PageSize { get; set; }
    }
}
