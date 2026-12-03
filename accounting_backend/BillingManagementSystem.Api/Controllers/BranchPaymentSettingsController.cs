using BillingManagementSystem.Application.Dtos.BranchPaymentSettings;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Api.Controllers
{
    [Route("api/[controller]")]
    [ApiController]
    [Authorize]
    public class BranchPaymentSettingsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public BranchPaymentSettingsController(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        /// <summary>
        /// Get all branches with their POS terminals and UPI accounts.
        /// Returns branches with selected (default) terminal and UPI.
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAll()
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Get all active branches for the store
                var branches = await _context.Branches
                    .Where(b => b.StoreId == storeId && b.Status == "Active")
                    .Select(b => new { b.Id, b.BranchName })
                    .ToListAsync();

                // Get all POS terminals for the store
                var posTerminals = await _context.PosTerminals
                    .Where(pt => pt.StoreId == storeId)
                    .ToListAsync();

                // Get all UPI accounts for the store
                var upiAccounts = await _context.UpiAccounts
                    .Where(ua => ua.StoreId == storeId)
                    .ToListAsync();

                var result = branches.Select(branch =>
                {
                    var branchTerminals = posTerminals.Where(pt => pt.BranchId == branch.Id).ToList();
                    var branchUpiAccounts = upiAccounts.Where(ua => ua.BranchId == branch.Id).ToList();

                    var defaultTerminal = branchTerminals.FirstOrDefault(pt => pt.IsDefault);
                    var defaultUpi = branchUpiAccounts.FirstOrDefault(ua => ua.IsDefault);

                    return new BranchPaymentSettingsDto
                    {
                        BranchId = branch.Id,
                        BranchName = branch.BranchName ?? string.Empty,
                        SelectedPosTerminal = defaultTerminal?.TerminalName,
                        SelectedUPI = defaultUpi?.UpiId,
                        PosTerminals = branchTerminals.Select(pt => new PosTerminalDto
                        {
                            Id = pt.Id,
                            TerminalName = pt.TerminalName,
                            IsDefault = pt.IsDefault
                        }).ToList(),
                        UpiAccounts = branchUpiAccounts.Select(ua => new UpiAccountDto
                        {
                            Id = ua.Id,
                            UpiId = ua.UpiId,
                            AccountName = ua.AccountName,
                            IsDefault = ua.IsDefault
                        }).ToList()
                    };
                }).ToList();

                return Ok(result);
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred", Error = ex.Message });
            }
        }

        /// <summary>
        /// Add a new POS terminal to a branch.
        /// </summary>
        [HttpPost("pos-terminal")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> AddPosTerminal([FromBody] CreatePosTerminalDto dto)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Validate branch belongs to store
                var branchExists = await _context.Branches
                    .AnyAsync(b => b.Id == dto.BranchId && b.StoreId == storeId);
                if (!branchExists)
                    return BadRequest(new { Message = "Invalid branch ID" });

                // If this is set as default, unset other defaults for this branch
                if (dto.IsDefault)
                {
                    var existingDefaults = await _context.PosTerminals
                        .Where(pt => pt.StoreId == storeId && pt.BranchId == dto.BranchId && pt.IsDefault)
                        .ToListAsync();
                    foreach (var existing in existingDefaults)
                    {
                        existing.IsDefault = false;
                    }
                }

                // If this is the first terminal for the branch, make it default
                var hasExisting = await _context.PosTerminals
                    .AnyAsync(pt => pt.StoreId == storeId && pt.BranchId == dto.BranchId);
                var isDefault = dto.IsDefault || !hasExisting;

                var terminal = new PosTerminal
                {
                    StoreId = storeId.Value,
                    BranchId = dto.BranchId,
                    TerminalName = dto.TerminalName,
                    IsDefault = isDefault,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };

                _context.PosTerminals.Add(terminal);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    Message = "POS terminal added successfully",
                    Data = new PosTerminalDto
                    {
                        Id = terminal.Id,
                        TerminalName = terminal.TerminalName,
                        IsDefault = terminal.IsDefault
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred", Error = ex.Message });
            }
        }

        /// <summary>
        /// Add a new UPI account to a branch.
        /// </summary>
        [HttpPost("upi-account")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> AddUpiAccount([FromBody] CreateUpiAccountDto dto)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Validate branch belongs to store
                var branchExists = await _context.Branches
                    .AnyAsync(b => b.Id == dto.BranchId && b.StoreId == storeId);
                if (!branchExists)
                    return BadRequest(new { Message = "Invalid branch ID" });

                // If this is set as default, unset other defaults for this branch
                if (dto.IsDefault)
                {
                    var existingDefaults = await _context.UpiAccounts
                        .Where(ua => ua.StoreId == storeId && ua.BranchId == dto.BranchId && ua.IsDefault)
                        .ToListAsync();
                    foreach (var existing in existingDefaults)
                    {
                        existing.IsDefault = false;
                    }
                }

                // If this is the first UPI for the branch, make it default
                var hasExisting = await _context.UpiAccounts
                    .AnyAsync(ua => ua.StoreId == storeId && ua.BranchId == dto.BranchId);
                var isDefault = dto.IsDefault || !hasExisting;

                var upiAccount = new UpiAccount
                {
                    StoreId = storeId.Value,
                    BranchId = dto.BranchId,
                    UpiId = dto.UpiId,
                    AccountName = dto.AccountName,
                    IsDefault = isDefault,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                    UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };

                _context.UpiAccounts.Add(upiAccount);
                await _context.SaveChangesAsync();

                return Ok(new
                {
                    Message = "UPI account added successfully",
                    Data = new UpiAccountDto
                    {
                        Id = upiAccount.Id,
                        UpiId = upiAccount.UpiId,
                        AccountName = upiAccount.AccountName,
                        IsDefault = upiAccount.IsDefault
                    }
                });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred", Error = ex.Message });
            }
        }

        /// <summary>
        /// Set default POS terminal for a branch.
        /// </summary>
        [HttpPut("pos-terminal-set-default")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> SetDefaultPosTerminal([FromBody] SetDefaultPosTerminalDto dto)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Validate branch belongs to store
                var branchExists = await _context.Branches
                    .AnyAsync(b => b.Id == dto.BranchId && b.StoreId == storeId);
                if (!branchExists)
                    return BadRequest(new { Message = "Invalid branch ID" });

                var terminal = await _context.PosTerminals
                    .FirstOrDefaultAsync(pt => pt.Id == dto.PosTerminalId && pt.BranchId == dto.BranchId && pt.StoreId == storeId);
                if (terminal == null)
                    return BadRequest(new { Message = "Invalid POS terminal ID" });

                // Unset other defaults
                var otherTerminals = await _context.PosTerminals
                    .Where(pt => pt.StoreId == storeId && pt.BranchId == dto.BranchId && pt.IsDefault)
                    .ToListAsync();
                foreach (var other in otherTerminals)
                {
                    other.IsDefault = false;
                    other.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }

                terminal.IsDefault = true;
                terminal.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                await _context.SaveChangesAsync();

                return Ok(new { Message = "Default POS terminal updated successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred", Error = ex.Message });
            }
        }

        /// <summary>
        /// Set default UPI account for a branch.
        /// </summary>
        [HttpPut("upi-account-set-default")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> SetDefaultUpiAccount([FromBody] SetDefaultUpiAccountDto dto)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                // Validate branch belongs to store
                var branchExists = await _context.Branches
                    .AnyAsync(b => b.Id == dto.BranchId && b.StoreId == storeId);
                if (!branchExists)
                    return BadRequest(new { Message = "Invalid branch ID" });

                var upiAccount = await _context.UpiAccounts
                    .FirstOrDefaultAsync(ua => ua.Id == dto.UpiAccountId && ua.BranchId == dto.BranchId && ua.StoreId == storeId);
                if (upiAccount == null)
                    return BadRequest(new { Message = "Invalid UPI account ID" });

                // Unset other defaults
                var otherAccounts = await _context.UpiAccounts
                    .Where(ua => ua.StoreId == storeId && ua.BranchId == dto.BranchId && ua.IsDefault)
                    .ToListAsync();
                foreach (var other in otherAccounts)
                {
                    other.IsDefault = false;
                    other.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }

                upiAccount.IsDefault = true;
                upiAccount.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

                await _context.SaveChangesAsync();

                return Ok(new { Message = "Default UPI account updated successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred", Error = ex.Message });
            }
        }

        /// <summary>
        /// Delete a POS terminal.
        /// </summary>
        [HttpDelete("pos-terminal/{id}")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> DeletePosTerminal(int id)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                var terminal = await _context.PosTerminals
                    .FirstOrDefaultAsync(pt => pt.Id == id && pt.StoreId == storeId);
                if (terminal == null)
                    return NotFound(new { Message = "POS terminal not found" });

                var wasDefault = terminal.IsDefault;
                var branchId = terminal.BranchId;

                _context.PosTerminals.Remove(terminal);
                await _context.SaveChangesAsync();

                // If deleted terminal was default, set another one as default
                if (wasDefault)
                {
                    var nextTerminal = await _context.PosTerminals
                        .FirstOrDefaultAsync(pt => pt.StoreId == storeId && pt.BranchId == branchId);
                    if (nextTerminal != null)
                    {
                        nextTerminal.IsDefault = true;
                        nextTerminal.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                        await _context.SaveChangesAsync();
                    }
                }

                return Ok(new { Message = "POS terminal deleted successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred", Error = ex.Message });
            }
        }

        /// <summary>
        /// Delete a UPI account.
        /// </summary>
        [HttpDelete("upi-account/{id}")]
        [Authorize(Roles = "Administrator,Manager")]
        public async Task<IActionResult> DeleteUpiAccount(int id)
        {
            try
            {
                var storeId = _tenantService.GetCurrentStoreId();
                if (!storeId.HasValue)
                    return BadRequest(new { Message = "Store context not found" });

                var upiAccount = await _context.UpiAccounts
                    .FirstOrDefaultAsync(ua => ua.Id == id && ua.StoreId == storeId);
                if (upiAccount == null)
                    return NotFound(new { Message = "UPI account not found" });

                var wasDefault = upiAccount.IsDefault;
                var branchId = upiAccount.BranchId;

                _context.UpiAccounts.Remove(upiAccount);
                await _context.SaveChangesAsync();

                // If deleted account was default, set another one as default
                if (wasDefault)
                {
                    var nextAccount = await _context.UpiAccounts
                        .FirstOrDefaultAsync(ua => ua.StoreId == storeId && ua.BranchId == branchId);
                    if (nextAccount != null)
                    {
                        nextAccount.IsDefault = true;
                        nextAccount.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                        await _context.SaveChangesAsync();
                    }
                }

                return Ok(new { Message = "UPI account deleted successfully" });
            }
            catch (Exception ex)
            {
                return StatusCode(500, new { Message = "An error occurred", Error = ex.Message });
            }
        }
    }
}
