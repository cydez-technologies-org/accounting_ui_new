using BillingManagementSystem.Application.Dtos.Permission;
using BillingManagementSystem.Application.Dtos.PaymentServices;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class PermissionController : ControllerBase
    {
        private readonly IPermissionService _permissionService;
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public PermissionController(IPermissionService permissionService, ApplicationDbContext context, ITenantService tenantService)
        {
            _permissionService = permissionService;
            _context = context;
            _tenantService = tenantService;
        }

        /// <summary>
        /// Get all available permissions (with isGranted based on current user's role)
        /// </summary>
        [HttpGet]
        [Authorize(Roles = "Administrator,Manager,Staff")]
        public async Task<IActionResult> GetAllPermissions()
        {
            var userId = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();
                
            var permissions = await _permissionService.GetAllPermissionsAsync(userId);
            return Ok(permissions);
        }

        /// <summary>
        /// Get all user permissions for the store
        /// </summary>
        [HttpGet("store")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> GetAllUserPermissions()
        {
            var permissions = await _permissionService.GetAllUserPermissionsAsync();
            return Ok(permissions);
        }

        /// <summary>
        /// Get permissions for a specific user
        /// </summary>
        [HttpGet("user/{userId}")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> GetUserPermissions(string userId)
        {
            var permissions = await _permissionService.GetUserPermissionsAsync(userId);
            if (permissions == null)
                return NotFound(new { Message = "User not found or does not belong to your store" });

            return Ok(permissions);
        }

        /// <summary>
        /// Get current user's own permissions
        /// </summary>
        [HttpGet("my")]
        public async Task<IActionResult> GetMyPermissions()
        {
            var userId = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var permissions = await _permissionService.GetUserPermissionsAsync(userId);
            if (permissions == null)
                return NotFound(new { Message = "User permissions not found" });

            return Ok(permissions);
        }

        /// <summary>
        /// Check if current user has a specific permission
        /// </summary>
        [HttpGet("check/{permissionCode}")]
        public async Task<IActionResult> CheckPermission(string permissionCode, [FromQuery] int? branchId = null)
        {
            var userId = User.FindFirst("UserId")?.Value;
            if (string.IsNullOrEmpty(userId))
                return Unauthorized();

            var hasPermission = await _permissionService.HasPermissionAsync(userId, permissionCode, branchId);
            return Ok(new { HasPermission = hasPermission, PermissionCode = permissionCode });
        }

        /// <summary>
        /// Assign permission to a user
        /// </summary>
        [HttpPost("assign")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> AssignPermission([FromBody] AssignPermissionDto dto)
        {
            var (success, message) = await _permissionService.AssignPermissionAsync(dto);
            if (!success)
                return BadRequest(new { Message = message });

            return Ok(new { Message = message });
        }

        /// <summary>
        /// Bulk update permissions for a user (multiple permissions at once)
        /// Admin: can use branchId = null (all branches) or specific branch
        /// Manager: automatically uses their branch
        /// </summary>
        [HttpPost("bulk-update/{userId}")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> BulkUpdatePermissions(string userId, [FromBody] BulkUpdatePermissionsDto dto)
        {
            var (success, message) = await _permissionService.BulkUpdatePermissionsAsync(userId, dto);
            if (!success)
                return BadRequest(new { Message = message });

            return Ok(new { Message = message });
        }

        /// <summary>
        /// Revoke permission from a user
        /// </summary>
        [HttpDelete("revoke/{userId}/{permissionId}")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> RevokePermission(string userId, int permissionId)
        {
            var (success, message) = await _permissionService.RevokePermissionAsync(userId, permissionId);
            if (!success)
                return BadRequest(new { Message = message });

            return Ok(new { Message = message });
        }

        /// <summary>
        /// Get payment services settings for all branches (Admin only).
        /// Returns a list of all branches with their payment configurations.
        /// </summary>
        [HttpGet("payment-services/all-branches")]
        [Authorize(Roles = "Administrator")]
        public async Task<IActionResult> GetAllBranchPaymentServices()
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();

                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Get all branches for the store
                var branches = await _context.Branches
                    .Where(b => b.StoreId == storeId)
                    .Select(b => new { b.Id, b.BranchName, b.BranchCode })
                    .ToListAsync();

                // Get all payment settings for the store
                var allSettings = await _context.PaymentServices
                    .Where(ps => ps.StoreId == storeId)
                    .ToListAsync();

                // Get all POS terminals and UPI accounts for the store
                var allPosTerminals = await _context.PosTerminals
                    .Where(pt => pt.StoreId == storeId)
                    .ToListAsync();
                var allUpiAccounts = await _context.UpiAccounts
                    .Where(ua => ua.StoreId == storeId)
                    .ToListAsync();

                // Get store-level defaults (BranchId = null)
                var storeDefaults = allSettings.FirstOrDefault(ps => ps.BranchId == null);

                var result = branches.Select(branch =>
                {
                    var branchSettings = allSettings.FirstOrDefault(ps => ps.BranchId == branch.Id);
                    var effectiveSettings = branchSettings ?? storeDefaults;

                    // Get default POS terminal and UPI account for the branch
                    var defaultPosTerminal = allPosTerminals.FirstOrDefault(pt => pt.BranchId == branch.Id && pt.IsDefault);
                    var defaultUpiAccount = allUpiAccounts.FirstOrDefault(ua => ua.BranchId == branch.Id && ua.IsDefault);

                    return new
                    {
                        BranchId = branch.Id,
                        BranchName = branch.BranchName,
                        BranchCode = branch.BranchCode,
                        HasOwnSettings = branchSettings != null,
                        Settings = effectiveSettings != null ? new
                        {
                            Cash = effectiveSettings.Cash,
                            Card = effectiveSettings.Card,
                            Upi = effectiveSettings.Upi,
                            Credit = effectiveSettings.Credit,
                            Split = effectiveSettings.Split
                        } : new
                        {
                            Cash = true,
                            Card = false,
                            Upi = false,
                            Credit = true,
                            Split = true
                        },
                        SelectedPosTerminal = defaultPosTerminal?.TerminalName,
                        SelectedUPI = defaultUpiAccount?.UpiId
                    };
                }).ToList();

                return Ok(new
                {
                    StoreDefaults = storeDefaults != null ? new
                    {
                        Cash = storeDefaults.Cash,
                        Card = storeDefaults.Card,
                        Upi = storeDefaults.Upi,
                        Credit = storeDefaults.Credit,
                        Split = storeDefaults.Split
                    } : null,
                    Branches = result
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred while fetching branch payment services", Error = ex.Message });
            }
        }

        /// <summary>
        /// Get payment services settings for the tenant.
        /// Admin can pass branchId to get settings for a specific branch.
        /// Manager/Staff can only see their own branch settings.
        /// Falls back to store-level defaults if branch-specific settings don't exist.
        /// </summary>
        [HttpGet("payment-services")]
        [Authorize(Roles = "Administrator,Manager,Staff")]
        public async Task<IActionResult> GetPaymentServices([FromQuery] int? branchId = null)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                var userBranchId = _tenantService.GetCurrentBranchId();
                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

                // Only Admin can query other branches; Manager/Staff can only see their own branch
                int? effectiveBranchId;
                if (userRole == "Administrator")
                {
                    effectiveBranchId = branchId ?? userBranchId;
                }
                else
                {
                    // Manager/Staff - ignore branchId param, always use their own branch
                    effectiveBranchId = userBranchId;
                    
                    if (!effectiveBranchId.HasValue)
                        return BadRequest(new { Message = "Branch context not found for your account" });
                }

                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Validate that branchId belongs to this store (security check)
                if (effectiveBranchId.HasValue)
                {
                    var branchExists = await _context.Branches
                        .AnyAsync(b => b.Id == effectiveBranchId && b.StoreId == storeId);
                    if (!branchExists)
                        return BadRequest(new { Message = "Invalid branch ID or branch does not belong to this store" });
                }

                // First try to get branch-specific settings
                var settings = await _context.PaymentServices
                    .FirstOrDefaultAsync(ps => ps.StoreId == storeId && ps.BranchId == effectiveBranchId);

                // If no branch-specific settings and we have a branchId, fall back to store-level defaults
                if (settings == null && effectiveBranchId.HasValue)
                {
                    settings = await _context.PaymentServices
                        .FirstOrDefaultAsync(ps => ps.StoreId == storeId && ps.BranchId == null);
                }

                // Get default POS terminal and UPI account for the branch
                string? selectedPosTerminal = null;
                string? selectedUPI = null;
                
                if (effectiveBranchId.HasValue)
                {
                    var defaultPosTerminal = await _context.PosTerminals
                        .FirstOrDefaultAsync(pt => pt.StoreId == storeId && pt.BranchId == effectiveBranchId && pt.IsDefault);
                    var defaultUpiAccount = await _context.UpiAccounts
                        .FirstOrDefaultAsync(ua => ua.StoreId == storeId && ua.BranchId == effectiveBranchId && ua.IsDefault);
                    
                    selectedPosTerminal = defaultPosTerminal?.TerminalName;
                    selectedUPI = defaultUpiAccount?.UpiId;
                }

                // Get store/branch name for UPI deep link
                var store = await _context.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value);
                var storeName = store?.StoreName ?? "Store";
                
                // Use branch name if branch-specific settings exist
                string displayName = storeName;
                if (effectiveBranchId.HasValue)
                {
                    var branch = await _context.Branches.FirstOrDefaultAsync(b => b.Id == effectiveBranchId);
                    if (branch?.BranchName != null)
                        displayName = $"{storeName} - {branch.BranchName}";
                }

                // Generate UPI deep link template using selectedUPI
                string? upiDeepLinkTemplate = null;
                if (!string.IsNullOrEmpty(selectedUPI))
                {
                    var escapedDisplayName = Uri.EscapeDataString(displayName);
                    upiDeepLinkTemplate = $"upi://pay?pa={selectedUPI}&pn={escapedDisplayName}&am={{amount}}&tn={{transactionNote}}&cu=INR";
                }

                // If no settings exist, return defaults
                if (settings == null)
                {
                    return Ok(new PaymentServicesDto
                    {
                        Cash = true,
                        Card = false,
                        Upi = false,
                        Credit = true,
                        Split = true,
                        SelectedPosTerminal = selectedPosTerminal,
                        SelectedUPI = selectedUPI,
                        UpiDeepLinkTemplate = upiDeepLinkTemplate
                    });
                }

                return Ok(new PaymentServicesDto
                {
                    Cash = settings.Cash,
                    Card = settings.Card,
                    Upi = settings.Upi,
                    Credit = settings.Credit,
                    Split = settings.Split,
                    SelectedPosTerminal = selectedPosTerminal,
                    SelectedUPI = selectedUPI,
                    UpiDeepLinkTemplate = upiDeepLinkTemplate
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred while fetching payment services", Error = ex.Message });
            }
        }

        /// <summary>
        /// Get payment services settings for a specific branch by branch ID.
        /// Admin only. BranchId is required as a route parameter.
        /// Falls back to store-level defaults if branch-specific settings don't exist.
        /// </summary>
        [HttpGet("payment-services/{branchId:int}")]
        [Authorize(Roles = "Administrator,Manager,Staff")]
        public async Task<IActionResult> GetPaymentServicesByBranch(int branchId)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                var userBranchId = _tenantService.GetCurrentBranchId();
                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Manager/Staff can only access their own branch
                if (userRole != "Administrator" && userBranchId.HasValue && userBranchId.Value != branchId)
                    return Forbid();

                // Validate branch belongs to this store
                var branch = await _context.Branches
                    .FirstOrDefaultAsync(b => b.Id == branchId && b.StoreId == storeId);
                if (branch == null)
                    return BadRequest(new { Message = "Invalid branch ID or branch does not belong to this store" });

                // Try branch-specific settings first, then fall back to store-level defaults
                var settings = await _context.PaymentServices
                    .FirstOrDefaultAsync(ps => ps.StoreId == storeId && ps.BranchId == branchId);

                if (settings == null)
                {
                    settings = await _context.PaymentServices
                        .FirstOrDefaultAsync(ps => ps.StoreId == storeId && ps.BranchId == null);
                }

                // Get default POS terminal and UPI account for the branch
                var defaultPosTerminal = await _context.PosTerminals
                    .FirstOrDefaultAsync(pt => pt.StoreId == storeId && pt.BranchId == branchId && pt.IsDefault);
                var defaultUpiAccount = await _context.UpiAccounts
                    .FirstOrDefaultAsync(ua => ua.StoreId == storeId && ua.BranchId == branchId && ua.IsDefault);

                var selectedPosTerminal = defaultPosTerminal?.TerminalName;
                var selectedUPI = defaultUpiAccount?.UpiId;

                // Build UPI deep link template
                var store = await _context.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value);
                var storeName = store?.StoreName ?? "Store";
                var displayName = branch.BranchName != null ? $"{storeName} - {branch.BranchName}" : storeName;

                string? upiDeepLinkTemplate = null;
                if (!string.IsNullOrEmpty(selectedUPI))
                {
                    var escapedDisplayName = Uri.EscapeDataString(displayName);
                    upiDeepLinkTemplate = $"upi://pay?pa={selectedUPI}&pn={escapedDisplayName}&am={{amount}}&tn={{transactionNote}}&cu=INR";
                }

                if (settings == null)
                {
                    return Ok(new PaymentServicesDto
                    {
                        Cash = true,
                        Card = false,
                        Upi = false,
                        Credit = true,
                        Split = true,
                        SelectedPosTerminal = selectedPosTerminal,
                        SelectedUPI = selectedUPI,
                        UpiDeepLinkTemplate = upiDeepLinkTemplate
                    });
                }

                return Ok(new PaymentServicesDto
                {
                    Cash = settings.Cash,
                    Card = settings.Card,
                    Upi = settings.Upi,
                    Credit = settings.Credit,
                    Split = settings.Split,
                    SelectedPosTerminal = selectedPosTerminal,
                    SelectedUPI = selectedUPI,
                    UpiDeepLinkTemplate = upiDeepLinkTemplate
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred while fetching branch payment services", Error = ex.Message });
            }
        }

        /// <summary>
        /// Update payment services settings for the tenant.
        /// Admin can pass branchId to set settings for any branch.
        /// Manager/Staff can only update their own branch settings.
        /// </summary>
        [HttpPut("payment-services")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> UpdatePaymentServices([FromBody] UpdatePaymentServicesDto dto, [FromQuery] int? branchId = null)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                var userBranchId = _tenantService.GetCurrentBranchId();
                var userRole = User.FindFirst(System.Security.Claims.ClaimTypes.Role)?.Value;

                // Only Admin can update other branches; Manager can only update their own branch
                int? effectiveBranchId;
                if (userRole == "Administrator")
                {
                    effectiveBranchId = branchId ?? userBranchId;
                }
                else
                {
                    // Manager - ignore branchId param, always use their own branch
                    effectiveBranchId = userBranchId;
                    
                    if (!effectiveBranchId.HasValue)
                        return BadRequest(new { Message = "Branch context not found for your account" });
                }

                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Validate that branchId belongs to this store (security check - only for Admin with custom branchId)
                if (effectiveBranchId.HasValue && userRole == "Administrator" && branchId.HasValue)
                {
                    var branchExists = await _context.Branches
                        .AnyAsync(b => b.Id == effectiveBranchId && b.StoreId == storeId);
                    if (!branchExists)
                        return BadRequest(new { Message = "Invalid branch ID or branch does not belong to this store" });
                }

                var settings = await _context.PaymentServices
                    .FirstOrDefaultAsync(ps => ps.StoreId == storeId && ps.BranchId == effectiveBranchId);

                if (settings == null)
                {
                    // Create new settings
                    settings = new Domain.Models.PaymentServices
                    {
                        StoreId = storeId,
                        BranchId = effectiveBranchId,
                        Cash = dto.Cash,
                        Card = dto.Card,
                        Upi = dto.Upi,
                        Credit = dto.Credit,
                        Split = dto.Split,
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _context.PaymentServices.Add(settings);
                }
                else
                {
                    // Update existing settings
                    settings.Cash = dto.Cash;
                    settings.Card = dto.Card;
                    settings.Upi = dto.Upi;
                    settings.Credit = dto.Credit;
                    settings.Split = dto.Split;
                    settings.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }

                await _context.SaveChangesAsync();

                // Get selected POS terminal and UPI for response
                string? selectedPosTerminal = null;
                string? selectedUPI = null;
                
                if (effectiveBranchId.HasValue)
                {
                    var defaultPosTerminal = await _context.PosTerminals
                        .FirstOrDefaultAsync(pt => pt.StoreId == storeId && pt.BranchId == effectiveBranchId && pt.IsDefault);
                    var defaultUpiAccount = await _context.UpiAccounts
                        .FirstOrDefaultAsync(ua => ua.StoreId == storeId && ua.BranchId == effectiveBranchId && ua.IsDefault);
                    
                    selectedPosTerminal = defaultPosTerminal?.TerminalName;
                    selectedUPI = defaultUpiAccount?.UpiId;
                }

                return Ok(new
                {
                    Message = "Payment services updated successfully",
                    Data = new PaymentServicesDto
                    {
                        Cash = settings.Cash,
                        Card = settings.Card,
                        Upi = settings.Upi,
                        Credit = settings.Credit,
                        Split = settings.Split,
                        SelectedPosTerminal = selectedPosTerminal,
                        SelectedUPI = selectedUPI
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred while updating payment services", Error = ex.Message });
            }
        }
    }
}
