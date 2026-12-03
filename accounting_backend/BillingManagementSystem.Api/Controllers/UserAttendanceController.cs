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
    public class UserAttendanceController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;
        private readonly UserManager<ApplicationUser> _userManager;

        public UserAttendanceController(
            ApplicationDbContext context,
            ITenantService tenantService,
            UserManager<ApplicationUser> userManager)
        {
            _context = context;
            _tenantService = tenantService;
            _userManager = userManager;
        }

        // GET: api/UserAttendance?date=2026-09-18&branchId=15  (all store users with attendance for the date)
        [HttpGet]
        public async Task<ActionResult> GetByDate([FromQuery] DateTime? date = null, [FromQuery] int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var day = (date ?? DateTimeHelper.Now(_tenantService.GetCountryCode())).Date;

            var userIds = await _context.StoreUsers
                .Where(su => su.StoreId == storeId && (branchId == null || su.BranchId == branchId))
                .Select(su => su.UserId)
                .Distinct()
                .ToListAsync();

            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .ToListAsync();

            var attendanceByUserId = await _context.UserAttendances
                .Where(a => a.StoreId == storeId && a.Date == day && userIds.Contains(a.UserId))
                .ToDictionaryAsync(a => a.UserId, a => a);

            var result = users
                .OrderBy(u => u.FullName)
                .Select(u =>
                {
                    attendanceByUserId.TryGetValue(u.Id, out var a);
                    return new
                    {
                        userId = u.Id,
                        fullName = u.FullName ?? string.Empty,
                        fullDay = a?.FullDay ?? false,
                        halfDay = a?.HalfDay ?? false,
                        leave = a?.Leave ?? false
                    };
                })
                .ToList();

            return Ok(new { date = day.ToString("yyyy-MM-dd"), branchId, users = result });
        }

        // GET: api/UserAttendance/attendanceReport?fromDate=2026-09-01&toDate=2026-09-30&branchId=15
        [HttpGet("attendanceReport")]
        public async Task<ActionResult> GetAttendanceReport(
            [FromQuery] DateTime fromDate,
            [FromQuery] DateTime toDate,
            [FromQuery] int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var from = fromDate.Date;
            var to = toDate.Date;
            if (to < from)
                return BadRequest(new { message = "toDate must be on or after fromDate" });

            var userIds = await _context.StoreUsers
                .Where(su => su.StoreId == storeId && (branchId == null || su.BranchId == branchId))
                .Select(su => su.UserId)
                .Distinct()
                .ToListAsync();

            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .ToListAsync();

            var attendance = await _context.UserAttendances
                .Where(a => a.StoreId == storeId && userIds.Contains(a.UserId)
                    && a.Date >= from && a.Date <= to)
                .ToListAsync();

            var attendanceByUser = attendance
                .GroupBy(a => a.UserId)
                .ToDictionary(g => g.Key, g => g.ToList());

            var salaryByUser = await _context.UserSalaryInfos
                .Where(s => s.StoreId == storeId && userIds.Contains(s.UserId))
                .ToDictionaryAsync(s => s.UserId, s => s);

            var result = new List<object>();
            foreach (var user in users.OrderBy(u => u.FullName))
            {
                var roles = await _userManager.GetRolesAsync(user);
                attendanceByUser.TryGetValue(user.Id, out var records);
                records ??= new List<UserAttendance>();
                salaryByUser.TryGetValue(user.Id, out var salaryInfo);

                var fullDayCount = records.Count(r => r.FullDay);
                var halfDayCount = records.Count(r => r.HalfDay);

                decimal? payoutAmount = null;
                if (salaryInfo?.Salary != null && salaryInfo.DaysCount is int days && days > 0)
                {
                    var perDayRate = salaryInfo.Salary.Value / days;
                    var workedDays = fullDayCount + (halfDayCount * 0.5m);
                    payoutAmount = Math.Round(perDayRate * workedDays, 2);
                }

                result.Add(new
                {
                    userId = user.Id,
                    fullName = user.FullName ?? string.Empty,
                    role = roles.FirstOrDefault() ?? "Staff",
                    fullDayWorkCount = fullDayCount,
                    halfDayWorkCount = halfDayCount,
                    leaveCount = records.Count(r => r.Leave),
                    salary = salaryInfo?.Salary,
                    payoutAmount
                });
            }

            return Ok(new
            {
                fromDate = from.ToString("yyyy-MM-dd"),
                toDate = to.ToString("yyyy-MM-dd"),
                branchId,
                users = result
            });
        }

        // PUT: api/UserAttendance  (bulk create/update attendance for a date)
        [HttpPut]
        public async Task<ActionResult> BulkUpsert([FromBody] BulkUserAttendanceDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            if (dto.Users == null || dto.Users.Count == 0)
                return BadRequest(new { message = "At least one attendance entry is required" });

            var day = (dto.Date ?? DateTimeHelper.Now(_tenantService.GetCountryCode())).Date;

            var duplicate = dto.Users
                .GroupBy(u => u.UserId)
                .FirstOrDefault(g => g.Count() > 1);
            if (duplicate != null)
                return BadRequest(new { message = $"Duplicate entry for user '{duplicate.Key}'" });

            foreach (var item in dto.Users)
            {
                if ((item.FullDay ? 1 : 0) + (item.HalfDay ? 1 : 0) + (item.Leave ? 1 : 0) > 1)
                    return BadRequest(new { message = $"User '{item.UserId}': only one of fullDay, halfDay, or leave can be true" });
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

            var existing = await _context.UserAttendances
                .Where(a => a.StoreId == storeId && a.Date == day && requestUserIds.Contains(a.UserId))
                .ToDictionaryAsync(a => a.UserId, a => a);

            foreach (var item in dto.Users)
            {
                if (existing.TryGetValue(item.UserId, out var entity))
                {
                    entity.BranchId = dto.BranchId;
                    entity.FullDay = item.FullDay;
                    entity.HalfDay = item.HalfDay;
                    entity.Leave = item.Leave;
                    entity.UpdatedAt = now;
                }
                else
                {
                    _context.UserAttendances.Add(new UserAttendance
                    {
                        StoreId = storeId.Value,
                        BranchId = dto.BranchId,
                        UserId = item.UserId,
                        Date = day,
                        FullDay = item.FullDay,
                        HalfDay = item.HalfDay,
                        Leave = item.Leave,
                        CreatedAt = now,
                        UpdatedAt = now
                    });
                }
            }

            await _context.SaveChangesAsync();

            return await GetByDate(day, dto.BranchId);
        }
    }

    public class BulkUserAttendanceDto
    {
        public DateTime? Date { get; set; }
        public int? BranchId { get; set; }
        public List<UserAttendanceItemDto> Users { get; set; } = new();
    }

    public class UserAttendanceItemDto
    {
        public string UserId { get; set; } = string.Empty;
        public bool FullDay { get; set; }
        public bool HalfDay { get; set; }
        public bool Leave { get; set; }
    }
}
