using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Application.Services.Interfaces;
using ClosedXML.Excel;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.ComponentModel.DataAnnotations;

using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    public class DealerUserAssignmentController : ControllerBase
    {
        private readonly ApplicationDbContext _db;
        private readonly IKeyManagementService _keyManagementService;
        private readonly ISubscriptionService _subscriptionService;
        private readonly ITenantService _tenantService;

        public DealerUserAssignmentController(ApplicationDbContext db, IKeyManagementService keyManagementService, ISubscriptionService subscriptionService, ITenantService tenantService)
        {
            _db = db;
            _keyManagementService = keyManagementService;
            _subscriptionService = subscriptionService;
            _tenantService = tenantService;
        }

        [Authorize]
        [HttpGet("dealer-users")]
        public async Task<ActionResult<IEnumerable<DealerAssignedUserDto>>> GetDealerUsers([FromQuery] int? dealerId = null)
        {
            var resolvedDealerId = dealerId;

            if (User.IsInRole("Dealer") || User.IsInRole("Executive"))
            {
                resolvedDealerId = GetDealerIdFromClaims();
                if (!resolvedDealerId.HasValue)
                {
                    return Forbid("Dealer context missing from token.");
                }
            }

            if (!resolvedDealerId.HasValue)
            {
                return BadRequest(new { message = "dealerId query parameter is required." });
            }

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var firstOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            var assignments = await _db.DealerUserAssignments
                .AsNoTracking()
                .Include(dua => dua.User)
                .Include(dua => dua.Executive)
                .Where(dua => dua.DealerId == resolvedDealerId.Value)
                .OrderByDescending(dua => dua.CreatedAt)
                .Select(dua => new DealerAssignedUserDto
                {
                    AssignmentId = dua.Id,
                    DealerId = dua.DealerId,
                    ExecutiveId = dua.ExecutiveId,
                    ExecutiveName = dua.Executive != null ? dua.Executive.Name : null,
                    UserId = dua.UserId,
                    CustomerCode = dua.User != null ? dua.User.CustomerCode : null,
                    FullName = dua.User != null ? (dua.User.FullName ?? dua.User.UserName) : null,
                    Email = dua.User != null ? dua.User.Email : null,
                    PhoneNumber = dua.User != null ? dua.User.PhoneNumber : null,
                     StoreName = _db.Stores.Where(s => s.AdminId == dua.UserId).Select(s => s.StoreName).FirstOrDefault(),
                    PlanId = dua.PlanId,
                    PlanName = dua.PlanId != null
                        ? _db.Plans.Where(p => p.Id == dua.PlanId).Select(p => p.PlanName).FirstOrDefault()
                        : null,
                    TotalCost = dua.TotalCost,
                    PaymentMode = dua.PaymentMode,
                    SubscriptionStatus = dua.SubscriptionStatus,
                    TrialStartDate = dua.TrialStartDate,
                    TrialEndDate = dua.TrialEndDate,
                    ActivatedAt = dua.ActivatedAt,
                    SubscriptionEndDate = dua.SubscriptionEndDate,
                    ActivationKeyCode = dua.ActivationKeyCode,
                    CreatedAt = dua.CreatedAt,
                    SalesMtd = _db.Stores
                        .Where(s => s.AdminId == dua.UserId)
                        .SelectMany(s => _db.SalesHeaders
                            .Where(sh => sh.StoreId == s.Id
                                      && sh.InvoiceDate >= firstOfMonth
                                      && sh.Status == Domain.Enums.InvoiceStatus.Active))
                        .Sum(sh => sh.Total ?? 0),
                    TotalSales = _db.Stores
                        .Where(s => s.AdminId == dua.UserId)
                        .SelectMany(s => _db.SalesHeaders
                            .Where(sh => sh.StoreId == s.Id
                                      && sh.Status == Domain.Enums.InvoiceStatus.Active))
                        .Sum(sh => sh.Total ?? 0)
                })
                .ToListAsync();

            return Ok(assignments);
        }

        /// <summary>
        /// Returns customers who registered using this dealer's referral/invite code
        /// but are NOT already in the DealerUserAssignment table for this dealer.
        /// </summary>
        [Authorize]
        [HttpGet("dealer-referred-customers")]
        public async Task<ActionResult> GetDealerReferredCustomers()
        {
            var resolvedDealerId = GetDealerIdFromClaims();
            if (!resolvedDealerId.HasValue)
                return Forbid("Dealer context missing from token.");

            // Find the dealer record to get their email
            var dealer = await _db.Dealers.AsNoTracking()
                .FirstOrDefaultAsync(d => d.Id == resolvedDealerId.Value);
            if (dealer == null)
                return NotFound(new { message = "Dealer not found." });

            // Find the dealer's user account by email match
            var dealerUser = await _db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email == dealer.Email);

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var firstOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            // Get IDs of users referred by this dealer's referral code
            var referralUserIds = dealerUser != null
                ? await _db.Users
                    .Where(u => u.ReferredByUserId == dealerUser.Id)
                    .Select(u => u.Id)
                    .ToListAsync()
                : new List<string>();

            // Get IDs of users assigned to this dealer by superadmin
            var assignedUserIds = await _db.DealerUserAssignments
                .Where(dua => dua.DealerId == resolvedDealerId.Value)
                .Select(dua => dua.UserId)
                .ToListAsync();

            // Union: all users associated with this dealer (referral + assigned)
            var allUserIds = referralUserIds.Union(assignedUserIds).ToHashSet();

            if (allUserIds.Count == 0)
                return Ok(Array.Empty<object>());

            // Fetch all associated customers
            var referredCustomers = await _db.Users
                .AsNoTracking()
                .Where(u => allUserIds.Contains(u.Id))
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new
                {
                    UserId = u.Id,
                    u.CustomerCode,
                    FullName = u.FullName ?? u.UserName,
                    u.Email,
                    u.PhoneNumber,
                    StoreName = _db.Stores.Where(s => s.AdminId == u.Id).Select(s => s.StoreName).FirstOrDefault(),
                    u.CreatedAt,
                    u.IsActive,
                    // Subscription info from the best active subscription across all branches
                    SubscriptionStatus = _db.Stores
                        .Where(s => s.AdminId == u.Id)
                        .SelectMany(s => _db.Subscriptions.Where(sub => sub.StoreId == s.Id))
                        .OrderByDescending(sub => sub.Status == "active" ? 2 : sub.Status == "trial" ? 1 : 0)
                        .ThenByDescending(sub => sub.EndDate)
                        .Select(sub => sub.Status == "active" ? "Active" : sub.Status == "trial" ? "Trial" : "Expired")
                        .FirstOrDefault(),
                    SubscriptionEndDate = _db.Stores
                        .Where(s => s.AdminId == u.Id)
                        .SelectMany(s => _db.Subscriptions.Where(sub => sub.StoreId == s.Id && sub.Status == "active"))
                        .OrderByDescending(sub => sub.EndDate)
                        .Select(sub => sub.EndDate)
                        .FirstOrDefault(),
                    PlanName = _db.Stores
                        .Where(s => s.AdminId == u.Id)
                        .SelectMany(s => _db.Subscriptions.Where(sub => sub.StoreId == s.Id && (sub.Status == "active" || sub.Status == "trial")))
                        .OrderByDescending(sub => sub.Status == "active" ? 2 : 1)
                        .ThenByDescending(sub => sub.EndDate)
                        .Select(sub => _db.Plans.Where(p => p.Id == sub.PlanId).Select(p => p.PlanName).FirstOrDefault())
                        .FirstOrDefault(),
                    SalesMtd = _db.Stores
                        .Where(s => s.AdminId == u.Id)
                        .SelectMany(s => _db.SalesHeaders
                            .Where(sh => sh.StoreId == s.Id
                                      && sh.InvoiceDate >= firstOfMonth
                                      && sh.Status == Domain.Enums.InvoiceStatus.Active))
                        .Sum(sh => sh.Total ?? 0),
                    TotalSales = _db.Stores
                        .Where(s => s.AdminId == u.Id)
                        .SelectMany(s => _db.SalesHeaders
                            .Where(sh => sh.StoreId == s.Id
                                      && sh.Status == Domain.Enums.InvoiceStatus.Active))
                        .Sum(sh => sh.Total ?? 0)
                })
                .ToListAsync();

            return Ok(referredCustomers);
        }

        /// <summary>
        /// Export dealer customers to an Excel (.xlsx) file.
        /// Reuses the same data as GetDealerUsers.
        /// </summary>
        [Authorize]
        [HttpGet("export-customers")]
        public async Task<ActionResult> ExportCustomers([FromQuery] int? dealerId = null)
        {
            var resolvedDealerId = dealerId;

            if (User.IsInRole("Dealer") || User.IsInRole("Executive"))
            {
                resolvedDealerId = GetDealerIdFromClaims();
                if (!resolvedDealerId.HasValue)
                    return Forbid("Dealer context missing from token.");
            }

            if (!resolvedDealerId.HasValue)
                return BadRequest(new { message = "dealerId query parameter is required." });

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var firstOfMonth = new DateTime(now.Year, now.Month, 1, 0, 0, 0, DateTimeKind.Utc);

            var assignments = await _db.DealerUserAssignments
                .AsNoTracking()
                .Include(dua => dua.User)
                .Include(dua => dua.Executive)
                .Where(dua => dua.DealerId == resolvedDealerId.Value)
                .OrderByDescending(dua => dua.CreatedAt)
                .Select(dua => new
                {
                    CustomerCode = dua.User != null ? dua.User.CustomerCode : null,
                    FullName = dua.User != null ? (dua.User.FullName ?? dua.User.UserName) : null,
                    Email = dua.User != null ? dua.User.Email : null,
                    PhoneNumber = dua.User != null ? dua.User.PhoneNumber : null,
                    StoreName = _db.Stores.Where(s => s.AdminId == dua.UserId).Select(s => s.StoreName).FirstOrDefault(),
                    ExecutiveName = dua.Executive != null ? dua.Executive.Name : null,
                    PlanName = dua.PlanId != null
                        ? _db.Plans.Where(p => p.Id == dua.PlanId).Select(p => p.PlanName).FirstOrDefault()
                        : null,
                    SubscriptionStatus = dua.SubscriptionStatus,
                    SalesMtd = _db.Stores
                        .Where(s => s.AdminId == dua.UserId)
                        .SelectMany(s => _db.SalesHeaders
                            .Where(sh => sh.StoreId == s.Id
                                      && sh.InvoiceDate >= firstOfMonth
                                      && sh.Status == Domain.Enums.InvoiceStatus.Active))
                        .Sum(sh => sh.Total ?? 0),
                    TotalSales = _db.Stores
                        .Where(s => s.AdminId == dua.UserId)
                        .SelectMany(s => _db.SalesHeaders
                            .Where(sh => sh.StoreId == s.Id
                                      && sh.Status == Domain.Enums.InvoiceStatus.Active))
                        .Sum(sh => sh.Total ?? 0)
                })
                .ToListAsync();

            using var workbook = new XLWorkbook();
            var worksheet = workbook.Worksheets.Add("Customers");

            // Headers
            var headers = new[] { "Customer Code", "Name", "Email", "Phone", "Store Name", "Executive", "Plan", "Status", "Sales MTD", "Total Sales" };
            for (int i = 0; i < headers.Length; i++)
                worksheet.Cell(1, i + 1).Value = headers[i];

            var headerRow = worksheet.Row(1);
            headerRow.Style.Font.Bold = true;
            headerRow.Style.Fill.BackgroundColor = XLColor.LightGray;

            // Data rows
            int rowNum = 2;
            foreach (var c in assignments)
            {
                worksheet.Cell(rowNum, 1).Value = c.CustomerCode ?? "";
                worksheet.Cell(rowNum, 2).Value = c.FullName ?? "";
                worksheet.Cell(rowNum, 3).Value = c.Email ?? "";
                worksheet.Cell(rowNum, 4).Value = c.PhoneNumber ?? "";
                worksheet.Cell(rowNum, 5).Value = c.StoreName ?? "";
                worksheet.Cell(rowNum, 6).Value = c.ExecutiveName ?? "";
                worksheet.Cell(rowNum, 7).Value = c.PlanName ?? "";
                worksheet.Cell(rowNum, 8).Value = c.SubscriptionStatus ?? "";
                worksheet.Cell(rowNum, 9).Value = c.SalesMtd;
                worksheet.Cell(rowNum, 10).Value = c.TotalSales;
                rowNum++;
            }

            worksheet.Columns().AdjustToContents();

            using var stream = new MemoryStream();
            workbook.SaveAs(stream);
            var bytes = stream.ToArray();

            return File(bytes, "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet", "dealer_customers.xlsx");
        }

        /// <summary>
        /// Get all subscriptions across all dealers belonging to a distributor (for Subscriptions page).
        /// Returns summary tiles + detailed subscription list.
        /// </summary>
        [Authorize]
        [HttpGet("distributor-subscriptions")]
        public async Task<ActionResult<DistributorSubscriptionsResponse>> GetDistributorSubscriptions([FromQuery] int? distributorId = null)
        {
            var resolvedDistributorId = distributorId;

            if (User.IsInRole("Distributor"))
            {
                var claim = User.FindFirst("DistributorId")?.Value;
                resolvedDistributorId = int.TryParse(claim, out var id) ? id : null;
                if (!resolvedDistributorId.HasValue)
                    return Forbid("Distributor context missing from token.");
            }

            if (!resolvedDistributorId.HasValue)
                return BadRequest(new { message = "distributorId query parameter is required." });

            // Get all dealer IDs under this distributor
            var dealerIds = await _db.Dealers
                .AsNoTracking()
                .Where(d => d.DistributorId == resolvedDistributorId.Value)
                .Select(d => d.Id)
                .ToListAsync();

            if (!dealerIds.Any())
                return Ok(new DistributorSubscriptionsResponse());

            var assignments = await _db.DealerUserAssignments
                .AsNoTracking()
                .Where(dua => dealerIds.Contains(dua.DealerId))
                .OrderByDescending(dua => dua.CreatedAt)
                .Select(dua => new DistributorSubscriptionItem
                {
                    AssignmentId = dua.Id,
                    DealerId = dua.DealerId,
                    DealerName = _db.Dealers.Where(d => d.Id == dua.DealerId).Select(d => d.DealerCompanyName).FirstOrDefault() ?? "Unknown",
                    UserId = dua.UserId,
                    CustomerName = dua.User != null ? (dua.User.FullName ?? dua.User.UserName ?? "Unknown") : "Unknown",
                    StoreName = _db.Stores.Where(s => s.AdminId == dua.UserId).Select(s => s.StoreName).FirstOrDefault(),
                    PlanId = dua.PlanId,
                    PlanName = dua.PlanId != null
                        ? _db.Plans.Where(p => p.Id == dua.PlanId).Select(p => p.PlanName).FirstOrDefault()
                        : "No Plan",
                    PlanDurationDays = dua.PlanId != null
                        ? _db.Plans.Where(p => p.Id == dua.PlanId).Select(p => (int?)p.DurationInDays).FirstOrDefault()
                        : null,
                    Status = dua.SubscriptionStatus,
                    TotalCost = dua.TotalCost,
                    PaymentMode = dua.PaymentMode,
                    TrialStartDate = dua.TrialStartDate,
                    TrialEndDate = dua.TrialEndDate,
                    ActivatedAt = dua.ActivatedAt,
                    SubscriptionEndDate = dua.SubscriptionEndDate,
                    CreatedAt = dua.CreatedAt,
                    ActivationKeyCode = dua.ActivationKeyCode
                })
                .ToListAsync();

            // ── Query 2: Direct registration users (no dealer assignment, but have subscriptions) ──
            var assignedUserIds = assignments.Select(a => a.UserId).ToHashSet();
            var directUsers = await _db.Subscriptions
                .AsNoTracking()
                .Include(s => s.User)
                .Where(s => !assignedUserIds.Contains(s.UserId))
                .Where(s => !_db.DealerUserAssignments.Any(dua => dua.UserId == s.UserId))
                .Where(s => _db.Stores.Any(st => st.AdminId == s.UserId))
                .GroupBy(s => s.UserId)
                .Select(g => g.OrderByDescending(s => s.CreatedAt).First())
                .ToListAsync();

            foreach (var sub in directUsers)
            {
                assignments.Add(new DistributorSubscriptionItem
                {
                    AssignmentId = 0,
                    DealerId = 0,
                    DealerName = "Direct",
                    UserId = sub.UserId,
                    CustomerName = sub.User?.FullName ?? sub.User?.UserName ?? "Unknown",
                    StoreName = await _db.Stores.Where(s => s.AdminId == sub.UserId).Select(s => s.StoreName).FirstOrDefaultAsync(),
                    PlanId = sub.PlanId,
                    PlanName = sub.PlanId != null
                        ? await _db.Plans.Where(p => p.Id == sub.PlanId).Select(p => p.PlanName).FirstOrDefaultAsync()
                        : "No Plan",
                    PlanDurationDays = sub.PlanId != null
                        ? await _db.Plans.Where(p => p.Id == sub.PlanId).Select(p => (int?)p.DurationInDays).FirstOrDefaultAsync()
                        : null,
                    Status = sub.Status == "trial" ? "Trial" : sub.Status == "active" ? "Active" : sub.Status == "expired" ? "Expired" : sub.Status,
                    TotalCost = 0,
                    PaymentMode = null,
                    TrialStartDate = sub.StartDate,
                    TrialEndDate = sub.EndDate,
                    ActivatedAt = sub.ActivatedAt,
                    SubscriptionEndDate = sub.EndDate,
                    CreatedAt = sub.CreatedAt,
                    ActivationKeyCode = null
                });
            }

            // Compute derived fields
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            foreach (var a in assignments)
            {
                // Demo days remaining (for trial)
                if (a.Status == "Trial" && a.TrialEndDate > now)
                    a.DemoDaysRemaining = (int)Math.Ceiling((a.TrialEndDate - now).TotalDays);
                else if (a.Status == "Trial")
                    a.DemoDaysRemaining = 0;

                // Billing label
                a.Billing = a.PlanDurationDays switch
                {
                    <= 31 => "Monthly",
                    <= 93 => "Quarterly",
                    <= 186 => "Half-Yearly",
                    <= 366 => "Yearly",
                    _ => a.PlanDurationDays.HasValue ? $"{a.PlanDurationDays} days" : "N/A"
                };

                // Period string
                if (a.Status == "Active" && a.ActivatedAt.HasValue && a.SubscriptionEndDate.HasValue)
                    a.Period = $"{a.ActivatedAt.Value:MMM dd, yyyy} - {a.SubscriptionEndDate.Value:MMM dd, yyyy}";
                else if (a.Status == "Trial")
                    a.Period = $"{a.TrialStartDate:MMM dd, yyyy} - {a.TrialEndDate:MMM dd, yyyy}";
                else
                    a.Period = "N/A";

                // Licenses: count branches in the store
                var storeId = await _db.Stores
                    .AsNoTracking()
                    .Where(s => s.AdminId == a.UserId)
                    .Select(s => (int?)s.Id)
                    .FirstOrDefaultAsync();
                if (storeId.HasValue)
                {
                    a.TotalLicenses = await _db.Branches.CountAsync(b => b.StoreId == storeId.Value);
                    a.ActiveLicenses = await _db.Subscriptions
                        .CountAsync(s => s.StoreId == storeId.Value && (s.Status == "active" || s.Status == "trial"));
                }
            }

            // Summary tiles
            var response = new DistributorSubscriptionsResponse
            {
                ActiveSubscriptions = assignments.Count(a => a.Status == "Active"),
                ActiveTrials = assignments.Count(a => a.Status == "Trial"),
                PastDue = assignments.Count(a => a.Status == "Expired"),
                MonthlyRevenue = assignments.Where(a => a.Status == "Active").Sum(a => a.TotalCost),
                Subscriptions = assignments
            };

            return Ok(response);
        }

        /// <summary>
        /// Update trial days for a dealer user assignment
        /// </summary>
        [Authorize]
        [HttpPatch("{assignmentId}/trial-days")]
        public async Task<ActionResult> UpdateTrialDays(int assignmentId, [FromBody] UpdateTrialDaysRequest request)
        {
            var assignment = await _db.DealerUserAssignments.FindAsync(assignmentId);
            if (assignment == null)
                return NotFound(new { message = "Assignment not found." });

            if (assignment.SubscriptionStatus != "Trial")
                return BadRequest(new { message = "Can only update trial days for Trial subscriptions." });

            if (request.TrialDays <= 0)
                return BadRequest(new { message = "Trial days must be greater than 0." });

            // Update trial end date from today
            assignment.TrialEndDate = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(request.TrialDays);
            await _db.SaveChangesAsync();

            return Ok(new { message = "Trial days updated successfully.", trialEndDate = assignment.TrialEndDate });
        }

        /// <summary>
        /// Update trial days for a user's subscription directly (for unassigned/direct registration customers).
        /// </summary>
        [Authorize(Roles = "Distributor")]
        [HttpPatch("subscription-trial/{userId}")]
        public async Task<ActionResult> UpdateSubscriptionTrial(string userId, [FromBody] UpdateTrialDaysRequest request)
        {
            if (request.TrialDays <= 0)
                return BadRequest(new { message = "Trial days must be greater than 0." });

            var subscriptions = await _db.Subscriptions
                .Where(s => s.UserId == userId && (s.Status == "trial" || s.Status == "expired") && s.PlanId == null)
                .ToListAsync();

            if (!subscriptions.Any())
                return NotFound(new { message = "No active trial subscription found for this user." });

            foreach (var sub in subscriptions)
            {
                sub.EndDate = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(request.TrialDays);
                sub.Status = "trial";
            }

            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = "Trial days updated successfully.",
                trialEndDate = subscriptions.First().EndDate,
                branchesUpdated = subscriptions.Count
            });
        }

        /// <summary>
        /// Assign a dealer to a direct-registration customer (SuperAdmin only).
        /// Creates a DealerUserAssignment record linking the customer to the dealer.
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("assign-dealer")]
        public async Task<IActionResult> AssignDealerToCustomer([FromBody] AssignDealerRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.UserId) || request.DealerId <= 0)
                return BadRequest(new { message = "UserId and DealerId are required." });

            var user = await _db.Users.FindAsync(request.UserId);
            if (user == null)
                return NotFound(new { message = "Customer not found." });

            var dealer = await _db.Dealers.FindAsync(request.DealerId);
            if (dealer == null)
                return NotFound(new { message = "Dealer not found." });

            // Find the dealer's user account to set ReferredByUserId
            var dealerUser = await _db.Users.AsNoTracking()
                .FirstOrDefaultAsync(u => u.Email == dealer.Email);

            // Check if assignment already exists
            var existing = await _db.DealerUserAssignments
                .FirstOrDefaultAsync(dua => dua.UserId == request.UserId && dua.DealerId == request.DealerId);

            if (existing != null)
                return Conflict(new { message = "Customer is already assigned to this dealer." });

            // Set ReferredByUserId so customer shows in dealer's referral list
            if (dealerUser != null && user.ReferredByUserId == null)
            {
                user.ReferredByUserId = dealerUser.Id;
                _db.Users.Update(user);
            }

            var assignment = new DealerUserAssignment
            {
                UserId = request.UserId,
                DealerId = request.DealerId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                SubscriptionStatus = "Pending"
            };

            _db.DealerUserAssignments.Add(assignment);
            await _db.SaveChangesAsync();

            return Ok(new
            {
                message = "Dealer assigned successfully.",
                assignmentId = assignment.Id,
                dealerName = dealer.DealerCompanyName
            });
        }

        /// <summary>
        /// SuperAdmin: Activate or extend a subscription for any customer without a key.
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("superadmin-activate")]
        public async Task<IActionResult> SuperAdminActivate([FromBody] SuperAdminActivateRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
                return BadRequest(new { message = "UserId is required." });

            var user = await _db.Users.FindAsync(request.UserId);
            if (user == null) return NotFound(new { message = "User not found." });

            // Resolve plan and duration
            Plan? activePlan = null;
            if (request.PlanId.HasValue)
                activePlan = await _db.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == request.PlanId.Value);

            var days = activePlan?.DurationInDays > 0 ? activePlan.DurationInDays : (request.Days > 0 ? request.Days : 365);
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Find branches for this user
            IQueryable<Branch> branchQuery = _db.Branches.Where(b => b.AdminId == request.UserId);
            if (request.BranchId.HasValue)
                branchQuery = branchQuery.Where(b => b.Id == request.BranchId.Value);

            var branches = await branchQuery.ToListAsync();
            if (branches.Count == 0)
                return NotFound(new { message = "No branches found for this user." });

            foreach (var branch in branches)
            {
                // Find existing subscription for this branch
                var sub = await _db.Subscriptions
                    .FirstOrDefaultAsync(s => s.BranchId == branch.Id && s.UserId == request.UserId);

                if (sub != null)
                {
                    // Extend: if already active and end date is in future, extend from current end; otherwise from now
                    var baseDate = (sub.Status == "active" && sub.EndDate > now) ? sub.EndDate : now;
                    sub.EndDate = baseDate.AddDays(days);
                    sub.Status = "active";
                    sub.ActivatedAt = now;
                    if (request.PlanId.HasValue) sub.PlanId = request.PlanId;
                    if (!string.IsNullOrWhiteSpace(request.DeviceId)) sub.DeviceId = request.DeviceId;
                }
                else
                {
                    // Create new subscription
                    _db.Subscriptions.Add(new Domain.Models.Subscription
                    {
                        UserId = request.UserId,
                        StoreId = branch.StoreId,
                        BranchId = branch.Id,
                        PlanId = request.PlanId,
                        DeviceId = request.DeviceId,
                        Status = "active",
                        StartDate = now,
                        EndDate = now.AddDays(days),
                        CreatedAt = now,
                        ActivatedAt = now
                    });
                }

                // Update DealerUserAssignment if exists
                var assignment = await _db.DealerUserAssignments
                    .FirstOrDefaultAsync(a => a.UserId == request.UserId);
                if (assignment != null)
                {
                    assignment.SubscriptionStatus = "Active";
                    assignment.SubscriptionEndDate = (sub != null ? sub.EndDate : now.AddDays(days));
                    assignment.ActivatedAt = now;
                }
            }

            await _db.SaveChangesAsync();

            // Return the actual computed end date from the last processed branch
            var activatedSub = await _db.Subscriptions
                .Where(s => s.UserId == request.UserId)
                .OrderByDescending(s => s.EndDate)
                .FirstOrDefaultAsync();
            var endDate = activatedSub?.EndDate ?? now.AddDays(days);
            return Ok(new { message = $"Activated for {days} days.", endDate = endDate.ToString("yyyy-MM-dd") });
        }

        /// <summary>
        /// SuperAdmin: Edit the expiry date of an existing subscription.
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("superadmin-extend")]
        public async Task<IActionResult> SuperAdminExtend([FromBody] SuperAdminExtendRequest request)
        {
            if (string.IsNullOrWhiteSpace(request.UserId))
                return BadRequest(new { message = "UserId is required." });

            if (request.Days == 0)
                return BadRequest(new { message = "Days must be non-zero." });

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var days = request.Days;

            IQueryable<Domain.Models.Subscription> subQuery = _db.Subscriptions
                .Where(s => s.UserId == request.UserId);
            if (request.BranchId.HasValue)
                subQuery = subQuery.Where(s => s.BranchId == request.BranchId.Value);

            var subs = await subQuery.ToListAsync();
            if (subs.Count == 0)
                return NotFound(new { message = "No subscription found. Please activate first." });

            DateTime newEndDate = now;
            foreach (var sub in subs)
            {
                // Add days to existing expiry if still active, otherwise add from today
                var baseDate = (sub.Status == "active" && sub.EndDate > now) ? sub.EndDate : now;
                newEndDate = baseDate.AddDays(days);
                sub.EndDate = newEndDate;
                sub.Status = newEndDate >= now ? "active" : "expired";
                sub.ActivatedAt = now;

                var assignment = await _db.DealerUserAssignments
                    .FirstOrDefaultAsync(a => a.UserId == request.UserId);
                if (assignment != null)
                {
                    assignment.SubscriptionStatus = newEndDate >= now ? "Active" : "Expired";
                    assignment.SubscriptionEndDate = newEndDate;
                }
            }

            var status = newEndDate >= now ? "Active" : "Expired";
            var action = days > 0 ? "Added" : "Reduced";
            await _db.SaveChangesAsync();
            return Ok(new { message = $"{action} {Math.Abs(days)} days on subscription.", endDate = newEndDate.ToString("yyyy-MM-dd"), status });
        }

        /// <summary>
        /// Get all registered customers across ALL distributors/dealers (SuperAdmin only).
        /// Returns Direct Registration, Dealer Referral, and Customer Referral types.
        /// </summary>
        [Authorize(Roles = "SuperAdmin")]
        [HttpGet("superadmin-customers")]
        public async Task<ActionResult<IEnumerable<DistributorCustomerDto>>> GetAllCustomersForSuperAdmin()
        {
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // ── Query 1: All dealer-assigned customers ──
            var assignedCustomers = await _db.DealerUserAssignments
                .AsNoTracking()
                .Include(dua => dua.User)
                    .ThenInclude(u => u.ReferredByUser)
                .Include(dua => dua.Executive)
                .OrderByDescending(dua => dua.CreatedAt)
                .Select(dua => new DistributorCustomerDto
                {
                    AssignmentId = dua.Id,
                    DealerId = dua.DealerId,
                    DealerName = _db.Dealers.Where(d => d.Id == dua.DealerId).Select(d => d.DealerCompanyName).FirstOrDefault(),
                    ExecutiveId = dua.ExecutiveId,
                    ExecutiveName = dua.Executive != null ? dua.Executive.Name : null,
                    UserId = dua.UserId,
                    CustomerCode = dua.User != null ? dua.User.CustomerCode : null,
                    FullName = dua.User != null ? (dua.User.FullName ?? dua.User.UserName) : null,
                    Email = dua.User != null ? dua.User.Email : null,
                    PhoneNumber = dua.User != null ? dua.User.PhoneNumber : null,
                    StoreName = _db.Stores.Where(s => s.AdminId == dua.UserId).Select(s => s.StoreName).FirstOrDefault(),
                    PlanId = dua.PlanId,
                    PlanName = dua.PlanId != null
                        ? _db.Plans.Where(p => p.Id == dua.PlanId).Select(p => p.PlanName).FirstOrDefault()
                        : null,
                    TotalCost = dua.TotalCost,
                    PaymentMode = dua.PaymentMode,
                    SubscriptionStatus = dua.SubscriptionStatus,
                    TrialStartDate = dua.TrialStartDate,
                    TrialEndDate = dua.TrialEndDate,
                    ActivatedAt = dua.ActivatedAt,
                    SubscriptionEndDate = dua.SubscriptionEndDate,
                    ActivationKeyCode = dua.ActivationKeyCode,
                    CreatedAt = dua.CreatedAt,
                    InviteCode = dua.User != null ? dua.User.InviteCode : null,
                    ReferredByUserId = dua.User != null ? dua.User.ReferredByUserId : null,
                    ReferredByName = dua.User != null && dua.User.ReferredByUser != null
                        ? (dua.User.ReferredByUser.FullName ?? dua.User.ReferredByUser.UserName)
                        : null,
                    ReferredByInviteCode = dua.User != null && dua.User.ReferredByUser != null
                        ? dua.User.ReferredByUser.InviteCode
                        : null,
                    ReferralType = dua.User != null && dua.User.ReferredByUser != null
                        ? (_db.Dealers.Any(d => d.Email == dua.User.ReferredByUser.Email) ? "Dealer" : "Customer")
                        : null,
                    Source = "Dealer Referral",
                    IsActive = dua.User != null ? dua.User.IsActive : true
                })
                .ToListAsync();

            // Deduplicate: keep only the most recent assignment per user
            // (query is already ordered by CreatedAt desc, so First() = latest)
            assignedCustomers = assignedCustomers
                .GroupBy(c => c.UserId)
                .Select(g => g.First())
                .ToList();

            var assignedUserIds = assignedCustomers.Select(c => c.UserId).ToHashSet();

            // ── Query 2: Referred-only customers (referred but not formally assigned) ──
            var referredOnlyCustomers = await _db.Users
                .AsNoTracking()
                .Include(u => u.ReferredByUser)
                .Where(u => u.ReferredByUserId != null)
                .Where(u => !_db.DealerUserAssignments.Any(dua => dua.UserId == u.Id))
                .Where(u => _db.Stores.Any(s => s.AdminId == u.Id))
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new DistributorCustomerDto
                {
                    AssignmentId = null,
                    DealerId = null,
                    DealerName = null,
                    ExecutiveId = null,
                    ExecutiveName = null,
                    UserId = u.Id,
                    CustomerCode = u.CustomerCode,
                    FullName = u.FullName ?? u.UserName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    StoreName = _db.Stores.Where(s => s.AdminId == u.Id).Select(s => s.StoreName).FirstOrDefault(),
                    PlanId = null,
                    PlanName = null,
                    TotalCost = null,
                    PaymentMode = null,
                    SubscriptionStatus = _db.Subscriptions
                        .Where(s => s.UserId == u.Id)
                        .OrderByDescending(s => s.CreatedAt)
                        .Select(s => s.Status)
                        .FirstOrDefault(),
                    TrialStartDate = _db.Subscriptions
                        .Where(s => s.UserId == u.Id && s.Status == "trial")
                        .Select(s => (DateTime?)s.StartDate)
                        .FirstOrDefault(),
                    TrialEndDate = _db.Subscriptions
                        .Where(s => s.UserId == u.Id && s.Status == "trial")
                        .Select(s => (DateTime?)s.EndDate)
                        .FirstOrDefault(),
                    ActivatedAt = _db.Subscriptions
                        .Where(s => s.UserId == u.Id && s.Status == "active")
                        .Select(s => s.ActivatedAt)
                        .FirstOrDefault(),
                    SubscriptionEndDate = _db.Subscriptions
                        .Where(s => s.UserId == u.Id && s.Status == "active")
                        .Select(s => (DateTime?)s.EndDate)
                        .FirstOrDefault(),
                    ActivationKeyCode = null,
                    CreatedAt = u.CreatedAt,
                    InviteCode = u.InviteCode,
                    ReferredByUserId = u.ReferredByUserId,
                    ReferredByName = u.ReferredByUser != null ? (u.ReferredByUser.FullName ?? u.ReferredByUser.UserName) : null,
                    ReferredByInviteCode = u.ReferredByUser != null ? u.ReferredByUser.InviteCode : null,
                    ReferralType = u.ReferredByUser != null
                        ? (_db.Dealers.Any(d => d.Email == u.ReferredByUser.Email) ? "Dealer" : "Customer")
                        : null,
                    Source = u.ReferredByUser != null && _db.Dealers.Any(d => d.Email == u.ReferredByUser.Email)
                        ? "Dealer Referral"
                        : "Customer Referral",
                    IsActive = u.IsActive
                })
                .ToListAsync();

            var knownUserIds = assignedUserIds
                .Union(referredOnlyCustomers.Select(c => c.UserId!))
                .ToHashSet();

            // ── Query 3: Direct self-registered customers (no referral, no dealer assignment) ──
            var directCustomers = await _db.Users
                .AsNoTracking()
                .Where(u => u.ReferredByUserId == null)
                .Where(u => !knownUserIds.Contains(u.Id))
                .Where(u => !_db.DealerUserAssignments.Any(dua => dua.UserId == u.Id))
                .Where(u => _db.Stores.Any(s => s.AdminId == u.Id))
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new DistributorCustomerDto
                {
                    AssignmentId = null,
                    DealerId = null,
                    DealerName = null,
                    ExecutiveId = null,
                    ExecutiveName = null,
                    UserId = u.Id,
                    CustomerCode = u.CustomerCode,
                    FullName = u.FullName ?? u.UserName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    StoreName = _db.Stores.Where(s => s.AdminId == u.Id).Select(s => s.StoreName).FirstOrDefault(),
                    PlanId = null,
                    PlanName = null,
                    TotalCost = null,
                    PaymentMode = null,
                    SubscriptionStatus = _db.Subscriptions
                        .Where(s => s.UserId == u.Id)
                        .OrderByDescending(s => s.CreatedAt)
                        .Select(s => s.Status)
                        .FirstOrDefault(),
                    TrialStartDate = _db.Subscriptions
                        .Where(s => s.UserId == u.Id && s.Status == "trial")
                        .Select(s => (DateTime?)s.StartDate)
                        .FirstOrDefault(),
                    TrialEndDate = _db.Subscriptions
                        .Where(s => s.UserId == u.Id && s.Status == "trial")
                        .Select(s => (DateTime?)s.EndDate)
                        .FirstOrDefault(),
                    ActivatedAt = _db.Subscriptions
                        .Where(s => s.UserId == u.Id && s.Status == "active")
                        .Select(s => s.ActivatedAt)
                        .FirstOrDefault(),
                    SubscriptionEndDate = _db.Subscriptions
                        .Where(s => s.UserId == u.Id && s.Status == "active")
                        .Select(s => (DateTime?)s.EndDate)
                        .FirstOrDefault(),
                    ActivationKeyCode = null,
                    CreatedAt = u.CreatedAt,
                    InviteCode = u.InviteCode,
                    ReferredByUserId = null,
                    ReferredByName = null,
                    ReferredByInviteCode = null,
                    ReferralType = null,
                    Source = "Direct Registration",
                    IsActive = u.IsActive
                })
                .ToListAsync();

            var allCustomers = assignedCustomers
                .Concat(referredOnlyCustomers)
                .Concat(directCustomers)
                .OrderByDescending(c => c.CreatedAt)
                .ToList();

            return Ok(allCustomers);
        }

        /// <summary>
        /// Get all customers (onboarded users) across all dealers belonging to a distributor.
        /// </summary>
        [Authorize]
        [HttpGet("distributor-customers")]
        public async Task<ActionResult<IEnumerable<DistributorCustomerDto>>> GetDistributorCustomers([FromQuery] int? distributorId = null)
        {
            var resolvedDistributorId = distributorId;

            if (User.IsInRole("Distributor"))
            {
                var claim = User.FindFirst("DistributorId")?.Value;
                resolvedDistributorId = int.TryParse(claim, out var id) ? id : null;
                if (!resolvedDistributorId.HasValue)
                    return Forbid("Distributor context missing from token.");
            }

            if (!resolvedDistributorId.HasValue)
                return BadRequest(new { message = "distributorId query parameter is required." });

            // Get all dealers under this distributor
            var dealers = await _db.Dealers
                .AsNoTracking()
                .Where(d => d.DistributorId == resolvedDistributorId.Value)
                .ToListAsync();

            var dealerIds = dealers.Select(d => d.Id).ToList();

            if (!dealerIds.Any())
                return Ok(new List<DistributorCustomerDto>());

            // ── Query 1: Customers with DealerUserAssignment ──
            var assignedCustomers = await _db.DealerUserAssignments
                .AsNoTracking()
                .Include(dua => dua.User)
                    .ThenInclude(u => u.ReferredByUser)
                .Include(dua => dua.Executive)
                .Where(dua => dealerIds.Contains(dua.DealerId))
                .OrderByDescending(dua => dua.CreatedAt)
                .Select(dua => new DistributorCustomerDto
                {
                    AssignmentId = dua.Id,
                    DealerId = dua.DealerId,
                    DealerName = _db.Dealers.Where(d => d.Id == dua.DealerId).Select(d => d.DealerCompanyName).FirstOrDefault(),
                    ExecutiveId = dua.ExecutiveId,
                    ExecutiveName = dua.Executive != null ? dua.Executive.Name : null,
                    UserId = dua.UserId,
                    CustomerCode = dua.User != null ? dua.User.CustomerCode : null,
                    FullName = dua.User != null ? (dua.User.FullName ?? dua.User.UserName) : null,
                    Email = dua.User != null ? dua.User.Email : null,
                    PhoneNumber = dua.User != null ? dua.User.PhoneNumber : null,
                    StoreName = _db.Stores.Where(s => s.AdminId == dua.UserId).Select(s => s.StoreName).FirstOrDefault(),
                    PlanId = dua.PlanId,
                    PlanName = dua.PlanId != null
                        ? _db.Plans.Where(p => p.Id == dua.PlanId).Select(p => p.PlanName).FirstOrDefault()
                        : null,
                    TotalCost = dua.TotalCost,
                    PaymentMode = dua.PaymentMode,
                    SubscriptionStatus = dua.SubscriptionStatus,
                    TrialStartDate = dua.TrialStartDate,
                    TrialEndDate = dua.TrialEndDate,
                    ActivatedAt = dua.ActivatedAt,
                    SubscriptionEndDate = dua.SubscriptionEndDate,
                    ActivationKeyCode = dua.ActivationKeyCode,
                    CreatedAt = dua.CreatedAt,
                    InviteCode = dua.User != null ? dua.User.InviteCode : null,
                    ReferredByUserId = dua.User != null ? dua.User.ReferredByUserId : null,
                    ReferredByName = dua.User != null && dua.User.ReferredByUser != null
                        ? (dua.User.ReferredByUser.FullName ?? dua.User.ReferredByUser.UserName)
                        : null,
                    ReferredByInviteCode = dua.User != null && dua.User.ReferredByUser != null
                        ? dua.User.ReferredByUser.InviteCode
                        : null,
                    ReferralType = dua.User != null && dua.User.ReferredByUser != null
                        ? (_db.Dealers.Any(d => d.Email == dua.User.ReferredByUser.Email)
                            ? "Dealer"
                            : "Customer")
                        : null,
                    Source = "Dealer Assignment",
                    IsActive = dua.User != null ? dua.User.IsActive : true
                })
                .ToListAsync();

            // Collect assigned user IDs so we can exclude them from query 2
            var assignedUserIds = assignedCustomers.Select(c => c.UserId).ToHashSet();

            // ── Query 2: Referred-only customers (no dealer assignment) ──
            // These are users who were referred by:
            //   a) A dealer under this distributor (referrer email matches a dealer email)
            //   b) A customer who is assigned to a dealer under this distributor
            var referredOnlyCustomers = await _db.Users
                .AsNoTracking()
                .Include(u => u.ReferredByUser)
                .Where(u => u.ReferredByUserId != null)
                .Where(u => !_db.DealerUserAssignments.Any(dua => dealerIds.Contains(dua.DealerId) && dua.UserId == u.Id)) // no assignment
                .Where(u =>
                    // Referred by a dealer (email match)
                    _db.Dealers.Any(d => d.DistributorId == resolvedDistributorId.Value && d.Email == u.ReferredByUser!.Email)
                    ||
                    // Referred by an assigned customer under this distributor
                    _db.DealerUserAssignments.Any(dua => dealerIds.Contains(dua.DealerId) && dua.UserId == u.ReferredByUserId)
                )
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new DistributorCustomerDto
                {
                    AssignmentId = null,
                    DealerId = null,
                    DealerName = null,
                    ExecutiveId = null,
                    ExecutiveName = null,
                    UserId = u.Id,
                    CustomerCode = u.CustomerCode,
                    FullName = u.FullName ?? u.UserName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    StoreName = _db.Stores.Where(s => s.AdminId == u.Id).Select(s => s.StoreName).FirstOrDefault(),
                    PlanId = null,
                    PlanName = null,
                    TotalCost = null,
                    PaymentMode = null,
                    SubscriptionStatus = null,
                    TrialStartDate = null,
                    TrialEndDate = null,
                    ActivatedAt = null,
                    SubscriptionEndDate = null,
                    ActivationKeyCode = null,
                    CreatedAt = u.CreatedAt,
                    InviteCode = u.InviteCode,
                    ReferredByUserId = u.ReferredByUserId,
                    ReferredByName = u.ReferredByUser != null
                        ? (u.ReferredByUser.FullName ?? u.ReferredByUser.UserName)
                        : null,
                    ReferredByInviteCode = u.ReferredByUser != null
                        ? u.ReferredByUser.InviteCode
                        : null,
                    ReferralType = u.ReferredByUser != null
                        ? (_db.Dealers.Any(d => d.Email == u.ReferredByUser.Email)
                            ? "Dealer"
                            : "Customer")
                        : null,
                    Source = u.ReferredByUser != null && _db.Dealers.Any(d => d.Email == u.ReferredByUser.Email)
                        ? "Dealer Referral"
                        : "Customer Referral",
                    IsActive = u.IsActive
                })
                .ToListAsync();

            // Collect all known user IDs from Query 1 and Query 2
            var knownUserIds = assignedUserIds
                .Union(referredOnlyCustomers.Select(c => c.UserId!))
                .ToHashSet();

            // ── Query 3: Self-registered customers (no referral, no dealer assignment) ──
            // These are users who registered without any referral code and have a store (are Administrators)
            var selfRegisteredCustomers = await _db.Users
                .AsNoTracking()
                .Where(u => u.ReferredByUserId == null)
                .Where(u => !knownUserIds.Contains(u.Id))
                .Where(u => !_db.DealerUserAssignments.Any(dua => dua.UserId == u.Id))
                .Where(u => _db.Stores.Any(s => s.AdminId == u.Id)) // Only users who have a store
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new DistributorCustomerDto
                {
                    AssignmentId = null,
                    DealerId = null,
                    DealerName = null,
                    ExecutiveId = null,
                    ExecutiveName = null,
                    UserId = u.Id,
                    CustomerCode = u.CustomerCode,
                    FullName = u.FullName ?? u.UserName,
                    Email = u.Email,
                    PhoneNumber = u.PhoneNumber,
                    StoreName = _db.Stores.Where(s => s.AdminId == u.Id).Select(s => s.StoreName).FirstOrDefault(),
                    PlanId = null,
                    PlanName = null,
                    TotalCost = null,
                    PaymentMode = null,
                    SubscriptionStatus = null,
                    TrialStartDate = null,
                    TrialEndDate = null,
                    ActivatedAt = null,
                    SubscriptionEndDate = null,
                    ActivationKeyCode = null,
                    CreatedAt = u.CreatedAt,
                    InviteCode = u.InviteCode,
                    ReferredByUserId = null,
                    ReferredByName = null,
                    ReferredByInviteCode = null,
                    ReferralType = null,
                    Source = "Direct Registration",
                    IsActive = u.IsActive
                })
                .ToListAsync();

            // Combine all three sources
            var allCustomers = assignedCustomers
                .Concat(referredOnlyCustomers)
                .Concat(selfRegisteredCustomers)
                .OrderByDescending(c => c.CreatedAt)
                .ToList();

            return Ok(allCustomers);
        }

        // List all assignments
        [Authorize]
        [HttpGet]
        public async Task<ActionResult<IEnumerable<DealerUserAssignment>>> GetAll()
        {
            var items = await _db.DealerUserAssignments
                .AsNoTracking()
                .ToListAsync();
            return Ok(items);
        }

        // Get single assignment
        [Authorize]
        [HttpGet("{id:int}")]
        public async Task<ActionResult<DealerUserAssignment>> GetById(int id)
        {
            var item = await _db.DealerUserAssignments.FindAsync(id);
            if (item == null) return NotFound();
            return Ok(item);
        }

        // Create assignment — always starts as Trial (7 days), no key deduction
        [Authorize]
        [HttpPost]
        public async Task<ActionResult<DealerUserAssignment>> Create([FromBody] DealerUserAssignmentRequest dto)
        {
            if (!ModelState.IsValid) return BadRequest(ModelState);

            var dealerResolution = await ResolveDealerIdAsync(dto);
            if (!dealerResolution.Success)
            {
                return BadRequest(new { Message = dealerResolution.ErrorMessage });
            }

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var entity = new DealerUserAssignment
            {
                UserId = dto.UserId,
                DealerId = dealerResolution.DealerId,
                ExecutiveId = dto.ExecutiveId,
                PlanId = dto.PlanId,
                TotalCost = 0,
                PaymentMode = null,
                SubscriptionStatus = "Trial",
                TrialStartDate = now,
                TrialEndDate = now.AddDays(7),
                ActivatedAt = null,
                SubscriptionEndDate = null,
                ActivationKeyCode = null,
            };

            _db.DealerUserAssignments.Add(entity);
            await _db.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, entity);
        }

        // Activate subscription using a unique key code
        [Authorize]
        [HttpPost("{id:int}/activate")]
        public async Task<IActionResult> ActivateSubscription(int id, [FromBody] ActivateSubscriptionRequest request)
        {
            var assignment = await _db.DealerUserAssignments.FindAsync(id);
            if (assignment == null) return NotFound(new { Message = "Assignment not found." });

            if (assignment.SubscriptionStatus == "Active")
            {
                return BadRequest(new { Message = "Subscription is already active.", ActivationKeyCode = assignment.ActivationKeyCode });
            }

            // Resolve dealer ID
            var dealerId = assignment.DealerId;

            // Find the key by code from the dealer's available keys
            var dealerKey = await _db.DealerKeys
                .Include(k => k.Plan)
                .FirstOrDefaultAsync(k => k.KeyCode == request.KeyCode && k.DealerId == dealerId && !k.IsUsed);

            if (dealerKey == null)
            {
                return BadRequest(new { Message = $"Key code '{request.KeyCode}' is invalid, already used, or does not belong to this dealer." });
            }

            // Mark the key as used
            dealerKey.IsUsed = true;
            dealerKey.UsedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Promotional keys are not added to billing — set cost to 0
            var isPromotional = dealerKey.KeyType == "Promotional";
            var effectiveCost = isPromotional ? 0m : request.AmountPaid;

            // Create KeyUsage record
            var usage = new KeyUsage
            {
                DealerId = dealerId,
                DealerUserAssignmentId = assignment.Id,
                KeysUsed = 1,
                TotalCost = effectiveCost,
                PaymentMode = isPromotional ? "Promotional" : "Cash",
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _db.KeyUsages.Add(usage);
            await _db.SaveChangesAsync();

            // Link the DealerKey to the KeyUsage
            dealerKey.KeyUsageId = usage.Id;

            // Update DealerKeyBalance wallet
            var balance = await _db.DealerKeyBalances.FirstOrDefaultAsync(b => b.DealerId == dealerId);
            if (balance != null)
            {
                balance.TotalKeysUsed += 1;
                balance.AvailableKeys -= 1;
            }

            // Activate subscription
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            assignment.SubscriptionStatus = "Active";
            assignment.ActivatedAt = now;
            assignment.SubscriptionEndDate = now.AddYears(1);
            assignment.ActivationKeyCode = request.KeyCode;
            assignment.TotalCost = effectiveCost;
            assignment.PaymentMode = isPromotional ? "Promotional" : "Cash";

            await _db.SaveChangesAsync();

            // Also create a Subscription record for the user (key-based, 1 year or plan duration)
            var durationDays = dealerKey.Plan?.DurationInDays ?? 365;
            try
            {
                // Resolve the user's StoreId
                var storeUser = await _db.StoreUsers
                    .FirstOrDefaultAsync(su => su.UserId == assignment.UserId);
                int? storeId = storeUser?.StoreId;

                // Expire trial if exists, then activate real subscription
                Subscription? existingActive = null;
                if (storeId.HasValue)
                {
                    existingActive = await _db.Subscriptions
                        .FirstOrDefaultAsync(s => s.StoreId == storeId && (s.Status == "active" || s.Status == "trial"));
                }
                else
                {
                    existingActive = await _db.Subscriptions
                        .FirstOrDefaultAsync(s => s.UserId == assignment.UserId && (s.Status == "active" || s.Status == "trial"));
                }

                if (existingActive != null && existingActive.Status == "trial")
                {
                    existingActive.Status = "expired";
                    existingActive.ExpiredAt = now;
                }

                var subscription = new Subscription
                {
                    UserId = assignment.UserId,
                    StoreId = storeId,
                    PlanId = dealerKey.PlanId,
                    Status = (existingActive == null || existingActive.Status == "expired") ? "active" : "queued",
                    CreatedAt = now
                };

                if (subscription.Status == "active")
                {
                    subscription.StartDate = now;
                    subscription.EndDate = now.AddDays(durationDays);
                    subscription.ActivatedAt = now;
                }
                else
                {
                    // Queue after current active subscription
                    subscription.StartDate = existingActive!.EndDate;
                    subscription.EndDate = existingActive.EndDate.AddDays(durationDays);
                }

                _db.Subscriptions.Add(subscription);
                await _db.SaveChangesAsync();
            }
            catch
            {
                // Subscription record creation failure should not block the key activation
            }

            return Ok(new
            {
                Message = "Subscription activated successfully.",
                assignment.SubscriptionStatus,
                assignment.ActivatedAt,
                assignment.SubscriptionEndDate,
                assignment.ActivationKeyCode
            });
        }

        /// <summary>
        /// Get all branches for a customer (by assignment ID) with per-branch subscription status.
        /// </summary>
        [Authorize]
        [HttpGet("{id:int}/branches")]
        public async Task<IActionResult> GetCustomerBranches(int id)
        {
            var assignment = await _db.DealerUserAssignments.FindAsync(id);
            if (assignment == null) return NotFound(new { Message = "Assignment not found." });

            // Find the store for this user
            var store = await _db.Stores
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.AdminId == assignment.UserId);

            if (store == null)
                return Ok(new List<CustomerBranchDto>());

            // Get all branches for this store
            var branches = await _db.Branches
                .AsNoTracking()
                .Where(b => b.StoreId == store.Id)
                .OrderBy(b => b.Id)
                .ToListAsync();

            var branchDtos = new List<CustomerBranchDto>();
            foreach (var branch in branches)
            {
                // Get subscription status for this branch
                var subscription = await _db.Subscriptions
                    .AsNoTracking()
                    .Include(s => s.Plan)
                    .Where(s => s.BranchId == branch.Id && (s.Status == "active" || s.Status == "trial"))
                    .OrderByDescending(s => s.CreatedAt)
                    .FirstOrDefaultAsync();

                // Fallback: check store-level subscription if no branch-level one
                if (subscription == null)
                {
                    subscription = await _db.Subscriptions
                        .AsNoTracking()
                        .Include(s => s.Plan)
                        .Where(s => s.StoreId == store.Id && s.BranchId == null && (s.Status == "active" || s.Status == "trial"))
                        .OrderByDescending(s => s.CreatedAt)
                        .FirstOrDefaultAsync();
                }

                var status = "Inactive";
                DateTime? subEndDate = null;
                DateTime? activatedAt = null;
                string? activationKeyCode = null;
                string? planName = null;

                if (subscription != null)
                {
                    if (subscription.Status == "trial")
                    {
                        status = subscription.EndDate > DateTimeHelper.Now(_tenantService.GetCountryCode()) ? "Trial" : "Expired";
                    }
                    else if (subscription.Status == "active")
                    {
                        status = subscription.EndDate > DateTimeHelper.Now(_tenantService.GetCountryCode()) ? "Active" : "Expired";
                    }
                    subEndDate = subscription.EndDate;
                    activatedAt = subscription.ActivatedAt;
                    planName = subscription.Plan?.PlanName;
                }

                branchDtos.Add(new CustomerBranchDto
                {
                    BranchId = branch.Id,
                    BranchName = branch.BranchName ?? "Unnamed Branch",
                    BranchType = branch.BranchType ?? "Main",
                    City = branch.City,
                    Status = branch.Status ?? "Active",
                    SubscriptionStatus = status,
                    SubscriptionEndDate = subEndDate,
                    ActivatedAt = activatedAt,
                    ActivationKeyCode = activationKeyCode,
                    PlanName = planName
                });
            }

            return Ok(branchDtos);
        }

        /// <summary>
        /// Activate a key for a specific branch under a customer assignment.
        /// </summary>
        [Authorize]
        [HttpPost("{id:int}/activate-branch")]
        public async Task<IActionResult> ActivateBranchSubscription(int id, [FromBody] ActivateBranchRequest request)
        {
            var assignment = await _db.DealerUserAssignments.FindAsync(id);
            if (assignment == null) return NotFound(new { Message = "Assignment not found." });

            var dealerId = assignment.DealerId;

            // Validate the branch belongs to this customer's store
            var store = await _db.Stores
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.AdminId == assignment.UserId);

            if (store == null)
                return BadRequest(new { Message = "Customer store not found." });

            var branch = await _db.Branches
                .FirstOrDefaultAsync(b => b.Id == request.BranchId && b.StoreId == store.Id);

            if (branch == null)
                return BadRequest(new { Message = "Branch not found or does not belong to this customer." });

            // Check if branch already has an active subscription
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var existingActive = await _db.Subscriptions
                .FirstOrDefaultAsync(s => s.BranchId == request.BranchId && s.Status == "active" && s.EndDate > now);

            if (existingActive != null)
                return BadRequest(new { Message = "This branch already has an active subscription." });

            // Find the key
            var dealerKey = await _db.DealerKeys
                .Include(k => k.Plan)
                .FirstOrDefaultAsync(k => k.KeyCode == request.KeyCode && k.DealerId == dealerId && !k.IsUsed);

            if (dealerKey == null)
                return BadRequest(new { Message = $"Key code '{request.KeyCode}' is invalid, already used, or does not belong to this dealer." });

            // Mark key as used
            dealerKey.IsUsed = true;
            dealerKey.UsedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Create KeyUsage record
            var usage = new KeyUsage
            {
                DealerId = dealerId,
                DealerUserAssignmentId = assignment.Id,
                KeysUsed = 1,
                TotalCost = request.AmountPaid,
                PaymentMode = "Cash",
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _db.KeyUsages.Add(usage);
            await _db.SaveChangesAsync();

            dealerKey.KeyUsageId = usage.Id;

            // Update DealerKeyBalance wallet
            var balance = await _db.DealerKeyBalances.FirstOrDefaultAsync(b => b.DealerId == dealerId);
            if (balance != null)
            {
                balance.TotalKeysUsed += 1;
                balance.AvailableKeys -= 1;
            }

            // Resolve effective plan: request.PlanId overrides key's linked plan
            var effectivePlanId = request.PlanId ?? dealerKey.PlanId;
            Plan? effectivePlan = null;
            if (effectivePlanId.HasValue)
                effectivePlan = await _db.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == effectivePlanId.Value);

            var durationDays = effectivePlan?.DurationInDays ?? dealerKey.Plan?.DurationInDays ?? 365;

            // Expire any existing trial for this branch
            var existingTrial = await _db.Subscriptions
                .FirstOrDefaultAsync(s => s.BranchId == request.BranchId && s.Status == "trial");

            if (existingTrial != null)
            {
                existingTrial.Status = "expired";
                existingTrial.ExpiredAt = now;
            }

            // Create branch-level subscription
            var subscription = new Subscription
            {
                UserId = assignment.UserId,
                StoreId = store.Id,
                BranchId = request.BranchId,
                PlanId = effectivePlanId,
                DeviceId = request.DeviceId,
                Status = "active",
                StartDate = now,
                EndDate = now.AddDays(durationDays),
                ActivatedAt = now,
                CreatedAt = now
            };

            _db.Subscriptions.Add(subscription);

            // Update assignment status if all branches are now active
            // (or at least mark that activation happened)
            if (assignment.SubscriptionStatus != "Active")
            {
                assignment.SubscriptionStatus = "Active";
                assignment.ActivatedAt = now;
                assignment.SubscriptionEndDate = now.AddDays(durationDays);
                assignment.ActivationKeyCode = request.KeyCode;
                assignment.TotalCost += request.AmountPaid;
                assignment.PaymentMode = "Cash";
            }

            await _db.SaveChangesAsync();

            return Ok(new
            {
                Message = $"Branch '{branch.BranchName}' activated successfully.",
                BranchId = branch.Id,
                BranchName = branch.BranchName,
                SubscriptionStatus = "Active",
                SubscriptionEndDate = subscription.EndDate,
                ActivationKeyCode = request.KeyCode
            });
        }

        // Update assignment
        [Authorize]
        [HttpPut("{id:int}")]
        public async Task<IActionResult> Update(int id, [FromBody] DealerUserAssignmentRequest dto)
        {
            if (dto.Id.HasValue && id != dto.Id.Value) return BadRequest(new { Message = "ID mismatch" });

            var dealerResolution = await ResolveDealerIdAsync(dto);
            if (!dealerResolution.Success)
            {
                return BadRequest(new { Message = dealerResolution.ErrorMessage });
            }

            var existing = await _db.DealerUserAssignments.FindAsync(id);
            if (existing == null) return NotFound();

            existing.UserId = dto.UserId;
            existing.DealerId = dealerResolution.DealerId;
            existing.ExecutiveId = dto.ExecutiveId;
            existing.PlanId = dto.PlanId;

            await _db.SaveChangesAsync();
            return NoContent();
        }

        // Delete assignment
        [Authorize]
        [HttpDelete("{id:int}")]
        public async Task<IActionResult> Delete(int id)
        {
            var existing = await _db.DealerUserAssignments.FindAsync(id);
            if (existing == null) return NotFound();

            _db.DealerUserAssignments.Remove(existing);
            await _db.SaveChangesAsync();
            return NoContent();
        }

        private async Task<(bool Success, int DealerId, string? ErrorMessage)> ResolveDealerIdAsync(DealerUserAssignmentRequest dto)
        {
            if (dto.ExecutiveId.HasValue)
            {
                var executiveDealerId = await _db.Executives
                    .AsNoTracking()
                    .Where(e => e.Id == dto.ExecutiveId.Value)
                    .Select(e => (int?)e.DealerId)
                    .FirstOrDefaultAsync();

                if (!executiveDealerId.HasValue)
                {
                    return (false, 0, "Executive does not exist or is not linked to a dealer.");
                }

                if (dto.DealerId.HasValue && dto.DealerId.Value != executiveDealerId.Value)
                {
                    return (false, 0, "DealerId does not match the executive's dealer.");
                }

                return (true, executiveDealerId.Value, null);
            }

            if (!dto.DealerId.HasValue)
            {
                return (false, 0, "DealerId is required.");
            }

            return (true, dto.DealerId.Value, null);
        }

        /// <summary>
        /// Get branches for a referred customer by userId (no assignment required).
        /// </summary>
        [Authorize]
        [HttpGet("user-branches/{userId}")]
        public async Task<IActionResult> GetUserBranches(string userId)
        {
            var store = await _db.Stores
                .AsNoTracking()
                .FirstOrDefaultAsync(s => s.AdminId == userId);

            if (store == null)
                return Ok(new List<CustomerBranchDto>());

            var branches = await _db.Branches
                .AsNoTracking()
                .Where(b => b.StoreId == store.Id)
                .OrderBy(b => b.Id)
                .ToListAsync();

            var branchDtos = new List<CustomerBranchDto>();
            foreach (var branch in branches)
            {
                var subscription = await _db.Subscriptions
                    .AsNoTracking()
                    .Include(s => s.Plan)
                    .Where(s => s.BranchId == branch.Id && (s.Status == "active" || s.Status == "trial"))
                    .OrderByDescending(s => s.CreatedAt)
                    .FirstOrDefaultAsync();

                if (subscription == null)
                {
                    subscription = await _db.Subscriptions
                        .AsNoTracking()
                        .Include(s => s.Plan)
                        .Where(s => s.StoreId == store.Id && s.BranchId == null && (s.Status == "active" || s.Status == "trial"))
                        .OrderByDescending(s => s.CreatedAt)
                        .FirstOrDefaultAsync();
                }

                var status = "Inactive";
                DateTime? subEndDate = null;
                DateTime? activatedAt = null;
                string? planName = null;

                if (subscription != null)
                {
                    if (subscription.Status == "trial")
                        status = subscription.EndDate > DateTimeHelper.Now(_tenantService.GetCountryCode()) ? "Trial" : "Expired";
                    else if (subscription.Status == "active")
                        status = subscription.EndDate > DateTimeHelper.Now(_tenantService.GetCountryCode()) ? "Active" : "Expired";
                    subEndDate = subscription.EndDate;
                    activatedAt = subscription.ActivatedAt;
                    planName = subscription.Plan?.PlanName;
                }

                branchDtos.Add(new CustomerBranchDto
                {
                    BranchId = branch.Id,
                    BranchName = branch.BranchName ?? "Unnamed Branch",
                    BranchType = branch.BranchType ?? "Main",
                    City = branch.City,
                    Status = branch.Status ?? "Active",
                    SubscriptionStatus = status,
                    SubscriptionEndDate = subEndDate,
                    ActivatedAt = activatedAt,
                    PlanName = planName
                });
            }

            return Ok(branchDtos);
        }

        /// <summary>
        /// Activate a branch for a referred customer. Auto-creates a DealerUserAssignment if needed.
        /// </summary>
        [Authorize]
        [HttpPost("activate-referred-branch")]
        public async Task<IActionResult> ActivateReferredBranch([FromBody] ActivateReferredBranchRequest request)
        {
            var resolvedDealerId = GetDealerIdFromClaims();
            if (!resolvedDealerId.HasValue)
                return Forbid("Dealer context missing from token.");

            // Validate the user exists
            var user = await _db.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == request.UserId);
            if (user == null)
                return NotFound(new { Message = "User not found." });

            // Find the store
            var store = await _db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.AdminId == request.UserId);
            if (store == null)
                return BadRequest(new { Message = "Customer store not found." });

            // Validate the branch
            var branch = await _db.Branches.FirstOrDefaultAsync(b => b.Id == request.BranchId && b.StoreId == store.Id);
            if (branch == null)
                return BadRequest(new { Message = "Branch not found or does not belong to this customer." });

            // Check if branch already has an active subscription
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var existingActive = await _db.Subscriptions
                .FirstOrDefaultAsync(s => s.BranchId == request.BranchId && s.Status == "active" && s.EndDate > now);
            if (existingActive != null)
                return BadRequest(new { Message = "This branch already has an active subscription." });

            // Find the key
            var dealerKey = await _db.DealerKeys
                .Include(k => k.Plan)
                .FirstOrDefaultAsync(k => k.KeyCode == request.KeyCode && k.DealerId == resolvedDealerId.Value && !k.IsUsed);
            if (dealerKey == null)
                return BadRequest(new { Message = $"Key code '{request.KeyCode}' is invalid, already used, or does not belong to this dealer." });

            // Find or create assignment
            var assignment = await _db.DealerUserAssignments
                .FirstOrDefaultAsync(a => a.DealerId == resolvedDealerId.Value && a.UserId == request.UserId);

            if (assignment == null)
            {
                assignment = new DealerUserAssignment
                {
                    DealerId = resolvedDealerId.Value,
                    UserId = request.UserId,
                    SubscriptionStatus = "Trial",
                    TrialStartDate = now,
                    TrialEndDate = now.AddDays(7),
                    CreatedAt = now
                };
                _db.DealerUserAssignments.Add(assignment);
                await _db.SaveChangesAsync();
            }

            // Mark key as used
            dealerKey.IsUsed = true;
            dealerKey.UsedAt = now;

            // Create KeyUsage record
            var usage = new KeyUsage
            {
                DealerId = resolvedDealerId.Value,
                DealerUserAssignmentId = assignment.Id,
                KeysUsed = 1,
                TotalCost = request.AmountPaid,
                PaymentMode = "Cash",
                CreatedAt = now
            };
            _db.KeyUsages.Add(usage);
            await _db.SaveChangesAsync();

            dealerKey.KeyUsageId = usage.Id;

            // Update DealerKeyBalance
            var balance = await _db.DealerKeyBalances.FirstOrDefaultAsync(b => b.DealerId == resolvedDealerId.Value);
            if (balance != null)
            {
                balance.TotalKeysUsed += 1;
                balance.AvailableKeys -= 1;
            }

            // Resolve effective plan: request.PlanId overrides key's linked plan
            var effectivePlanId = request.PlanId ?? dealerKey.PlanId;
            Plan? effectivePlan = null;
            if (effectivePlanId.HasValue)
                effectivePlan = await _db.Plans.AsNoTracking().FirstOrDefaultAsync(p => p.Id == effectivePlanId.Value);

            var durationDays = effectivePlan?.DurationInDays ?? dealerKey.Plan?.DurationInDays ?? 365;

            // Expire any existing trial for this branch
            var existingTrial = await _db.Subscriptions
                .FirstOrDefaultAsync(s => s.BranchId == request.BranchId && s.Status == "trial");
            if (existingTrial != null)
            {
                existingTrial.Status = "expired";
                existingTrial.ExpiredAt = now;
            }

            // Create branch-level subscription
            var subscription = new Subscription
            {
                UserId = request.UserId,
                StoreId = store.Id,
                BranchId = request.BranchId,
                PlanId = effectivePlanId,
                DeviceId = request.DeviceId,
                Status = "active",
                StartDate = now,
                EndDate = now.AddDays(durationDays),
                ActivatedAt = now,
                CreatedAt = now
            };
            _db.Subscriptions.Add(subscription);

            // Update assignment status
            assignment.SubscriptionStatus = "Active";
            assignment.ActivatedAt = now;
            assignment.SubscriptionEndDate = now.AddDays(durationDays);
            assignment.ActivationKeyCode = request.KeyCode;
            assignment.TotalCost += request.AmountPaid;
            assignment.PaymentMode = "Cash";

            await _db.SaveChangesAsync();

            return Ok(new
            {
                Message = $"Branch '{branch.BranchName}' activated successfully.",
                BranchId = branch.Id,
                BranchName = branch.BranchName,
                SubscriptionStatus = "Active",
                SubscriptionEndDate = subscription.EndDate,
                ActivationKeyCode = request.KeyCode
            });
        }

        private int? GetDealerIdFromClaims()
        {
            var value = User.FindFirst("DealerId")?.Value;
            return int.TryParse(value, out var dealerId) ? dealerId : null;
        }

        /// <summary>
        /// Toggle a customer's active status. When deactivated the user cannot log in
        /// and their email is freed for re-registration.
        /// </summary>
        [Authorize]
        [HttpPatch("toggle-customer-status/{userId}")]
        public async Task<IActionResult> ToggleCustomerStatus(string userId)
        {
            var user = await _db.Users.FindAsync(userId);
            if (user == null)
                return NotFound(new { message = "User not found." });

            if (user.IsActive)
            {
                // Deactivate: store original email, change email to free it up
                user.IsActive = false;
                user.DeactivatedEmail = user.Email;
                var freeEmail = $"deactivated_{user.Id}@inactive.local";
                user.Email = freeEmail;
                user.UserName = freeEmail;
                user.NormalizedEmail = freeEmail.ToUpperInvariant();
                user.NormalizedUserName = freeEmail.ToUpperInvariant();
            }
            else
            {
                // Reactivate: restore original email
                user.IsActive = true;
                if (!string.IsNullOrEmpty(user.DeactivatedEmail))
                {
                    user.Email = user.DeactivatedEmail;
                    user.UserName = user.DeactivatedEmail;
                    user.NormalizedEmail = user.DeactivatedEmail.ToUpperInvariant();
                    user.NormalizedUserName = user.DeactivatedEmail.ToUpperInvariant();
                    user.DeactivatedEmail = null;
                }
            }

            await _db.SaveChangesAsync();

            return Ok(new { message = user.IsActive ? "Customer activated." : "Customer deactivated.", isActive = user.IsActive });
        }
    }

    public class DealerAssignedUserDto
    {
        public int AssignmentId { get; set; }
        public int? DealerId { get; set; }
        public int? ExecutiveId { get; set; }
        public string? ExecutiveName { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string? CustomerCode { get; set; }
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public string? StoreName { get; set; }
        public int? PlanId { get; set; }
        public string? PlanName { get; set; }
        public decimal TotalCost { get; set; }
        public string? PaymentMode { get; set; }
        public string SubscriptionStatus { get; set; } = "Trial";
        public DateTime TrialStartDate { get; set; }
        public DateTime TrialEndDate { get; set; }
        public DateTime? ActivatedAt { get; set; }
        public DateTime? SubscriptionEndDate { get; set; }
        public string? ActivationKeyCode { get; set; }
        public DateTime CreatedAt { get; set; }
        public decimal SalesMtd { get; set; }
        public decimal TotalSales { get; set; }
    }

    public class ActivateSubscriptionRequest
    {
        [Required]
        [MaxLength(20)]
        public string KeyCode { get; set; } = string.Empty;

        /// <summary>
        /// Amount paid by the customer in cash to the dealer
        /// </summary>
        public decimal AmountPaid { get; set; } = 0;
    }

    public class DealerUserAssignmentRequest
    {
        public int? Id { get; set; }

        [Required]
        [MaxLength(450)]
        public string UserId { get; set; } = string.Empty;

        public int? DealerId { get; set; }
        public int? ExecutiveId { get; set; }
        public int? PlanId { get; set; }

        /// <summary>
        /// Total cost for onboarding. If PaymentMode is Cash, keys = TotalCost / 10000 will be deducted.
        /// </summary>
        public decimal TotalCost { get; set; } = 0;

        /// <summary>
        /// Payment mode: "Cash" or "OnlinePayment". If Cash, keys are deducted from dealer.
        /// </summary>
        [MaxLength(20)]
        public string? PaymentMode { get; set; }
    }

    public class CustomerBranchDto
    {
        public int BranchId { get; set; }
        public string BranchName { get; set; } = string.Empty;
        public string BranchType { get; set; } = "Main";
        public string? City { get; set; }
        public string Status { get; set; } = "Active";
        public string SubscriptionStatus { get; set; } = "Inactive";
        public DateTime? SubscriptionEndDate { get; set; }
        public DateTime? ActivatedAt { get; set; }
        public string? ActivationKeyCode { get; set; }
        public string? PlanName { get; set; }
    }

    public class ActivateBranchRequest
    {
        [Required]
        public int BranchId { get; set; }

        [Required]
        [MaxLength(20)]
        public string KeyCode { get; set; } = string.Empty;

        public decimal AmountPaid { get; set; } = 0;

        /// <summary>
        /// Optional plan to activate with this key. Overrides the plan linked to the key.
        /// </summary>
        public int? PlanId { get; set; }

        /// <summary>
        /// Required for Offline plans. The device identifier to bind this subscription to.
        /// </summary>
        public string? DeviceId { get; set; }
    }

    public class AssignDealerRequest
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required]
        public int DealerId { get; set; }
    }

    public class SuperAdminActivateRequest
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        public int? BranchId { get; set; }

        public int Days { get; set; } = 365;

        /// <summary>
        /// Optional plan to activate. When provided, Days is derived from the plan's DurationInDays.
        /// </summary>
        public int? PlanId { get; set; }

        /// <summary>
        /// Required for Offline plans. The device identifier to bind this subscription to.
        /// </summary>
        public string? DeviceId { get; set; }
    }

    public class SuperAdminExtendRequest
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        public int? BranchId { get; set; }

        public int Days { get; set; } = 365;
    }

    public class ActivateReferredBranchRequest
    {
        [Required]
        public string UserId { get; set; } = string.Empty;

        [Required]
        public int BranchId { get; set; }

        [Required]
        [MaxLength(20)]
        public string KeyCode { get; set; } = string.Empty;

        public decimal AmountPaid { get; set; } = 0;

        /// <summary>
        /// Optional plan to activate with this key. Overrides the plan linked to the key.
        /// </summary>
        public int? PlanId { get; set; }

        /// <summary>
        /// Required for Offline plans. The device identifier to bind this subscription to.
        /// </summary>
        public string? DeviceId { get; set; }
    }

    public class DistributorCustomerDto
    {
        public int? AssignmentId { get; set; }
        public int? DealerId { get; set; }
        public string? DealerName { get; set; }
        public string? DealerCode { get; set; }
        public string? DistributorName { get; set; }
        public int? ExecutiveId { get; set; }
        public string? ExecutiveName { get; set; }
        public string UserId { get; set; } = string.Empty;
        public string? CustomerCode { get; set; }
        public string? FullName { get; set; }
        public string? Email { get; set; }
        public string? PhoneNumber { get; set; }
        public string? StoreName { get; set; }
        public int? PlanId { get; set; }
        public string? PlanName { get; set; }
        public decimal? TotalCost { get; set; }
        public string? PaymentMode { get; set; }
        public string? SubscriptionStatus { get; set; }
        public DateTime? TrialStartDate { get; set; }
        public DateTime? TrialEndDate { get; set; }
        public DateTime? ActivatedAt { get; set; }
        public DateTime? SubscriptionEndDate { get; set; }
        public string? ActivationKeyCode { get; set; }
        public DateTime CreatedAt { get; set; }
        
        // Referral tracking
        public string? InviteCode { get; set; }
        public string? ReferredByUserId { get; set; }
        public string? ReferredByName { get; set; }
        public string? ReferredByInviteCode { get; set; }
        public string? ReferralType { get; set; } // "Dealer" or "Customer" or null
        
        /// <summary>
        /// How this customer is connected: "Dealer Assignment", "Dealer Referral", "Customer Referral"
        /// </summary>
        public string? Source { get; set; }

        /// <summary>
        /// Whether the customer account is active (can log in).
        /// </summary>
        public bool IsActive { get; set; } = true;
    }

    public class DistributorSubscriptionsResponse
    {
        public int ActiveSubscriptions { get; set; }
        public int ActiveTrials { get; set; }
        public int PastDue { get; set; }
        public decimal MonthlyRevenue { get; set; }
        public List<DistributorSubscriptionItem> Subscriptions { get; set; } = new();
    }

    public class UpdateTrialDaysRequest
    {
        public int TrialDays { get; set; }
    }

    public class DistributorSubscriptionItem
    {
        public int AssignmentId { get; set; }
        public int DealerId { get; set; }
        public string DealerName { get; set; } = string.Empty;
        public string UserId { get; set; } = string.Empty;
        public string CustomerName { get; set; } = string.Empty;
        public string? StoreName { get; set; }
        public int? PlanId { get; set; }
        public string? PlanName { get; set; }
        public int? PlanDurationDays { get; set; }
        public string Status { get; set; } = "Trial";
        public decimal TotalCost { get; set; }
        public string? PaymentMode { get; set; }
        public DateTime TrialStartDate { get; set; }
        public DateTime TrialEndDate { get; set; }
        public DateTime? ActivatedAt { get; set; }
        public DateTime? SubscriptionEndDate { get; set; }
        public string? ActivationKeyCode { get; set; }
        public DateTime CreatedAt { get; set; }

        // Computed fields
        public int? DemoDaysRemaining { get; set; }
        public string Billing { get; set; } = "N/A";
        public string Period { get; set; } = "N/A";
        public int TotalLicenses { get; set; }
        public int ActiveLicenses { get; set; }
    }
}