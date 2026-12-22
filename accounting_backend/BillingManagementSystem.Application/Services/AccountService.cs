using BillingManagementSystem.Application.Dtos.Account;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Hosting;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using System.Net;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class AccountService : IAccountService
    {
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly SignInManager<ApplicationUser> _signInManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IEmailSender _emailSender;
        private readonly IConfiguration _configuration;
        private readonly IJwtTokenService _jwtTokenService;
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;
        private readonly ISubscriptionService _subscriptionService;
        private readonly IPermissionService _permissionService;
        private readonly IWhatsAppSender _whatsAppSender;
        private readonly IWebHostEnvironment _env;

        public AccountService(
            UserManager<ApplicationUser> userManager,
            SignInManager<ApplicationUser> signInManager,
            RoleManager<IdentityRole> roleManager,
            IEmailSender emailSender,
            IConfiguration configuration,
            IJwtTokenService jwtTokenService,
            ApplicationDbContext context,
            ITenantService tenantService,
            ISubscriptionService subscriptionService,
            IPermissionService permissionService,
            IWhatsAppSender whatsAppSender,
            IWebHostEnvironment env)
        {
            _userManager = userManager;
            _signInManager = signInManager;
            _roleManager = roleManager;
            _emailSender = emailSender;
            _configuration = configuration;
            _jwtTokenService = jwtTokenService;
            _context = context;
            _tenantService = tenantService;
            _subscriptionService = subscriptionService;
            _permissionService = permissionService;
            _whatsAppSender = whatsAppSender;
            _env = env;
        }

        public async Task<(bool Succeeded, IEnumerable<string> Errors)> RegisterAsync(RegisterDto dto)
        {
            // Validate role - SuperAdmin, Administrator, Manager, Staff, Salesman or Waiter allowed
            var allowedRoles = new[] { "SuperAdmin", "Administrator", "Manager", "Staff", "Salesman", "Waiter" };
            if (!allowedRoles.Contains(dto.Role))
            {
                return (false, new[] { "Invalid role. Only 'SuperAdmin', 'Administrator', 'Manager', 'Staff', 'Salesman' or 'Waiter' roles are allowed for registration." });
            }

            // Validate referral code if provided
            string? referredByUserId = null;
            if (!string.IsNullOrWhiteSpace(dto.ReferralCode))
            {
                var referrer = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.InviteCode == dto.ReferralCode);

                if (referrer == null)
                {
                    return (false, new[] { "Invalid referral code." });
                }
                referredByUserId = referrer.Id;
            }

            // Check for duplicate email and phone
            bool emailTaken = await _context.Users.AnyAsync(u => u.Email == dto.Email);
            bool phoneTaken = !string.IsNullOrWhiteSpace(dto.Phone) &&
                              await _context.Users.AnyAsync(u => u.PhoneNumber == dto.Phone);

            if (emailTaken && phoneTaken)
                return (false, new[] { $"number and email is already taken." });
            if (emailTaken)
                return (false, new[] { $"Email '{dto.Email}' is already taken." });
            if (phoneTaken)
                return (false, new[] { $"number '{dto.Phone}' is already taken." });

            var user = new ApplicationUser
            {
                UserName = dto.Email,
                Email = dto.Email,
                PhoneNumber = dto.Phone,
                CountryCode = dto.CountryCode,
                FullName = dto.FullName,
                InviteCode = await GenerateInviteCodeAsync(dto.FullName),
                ReferredByUserId = referredByUserId,
                DistributorId = _tenantService.GetCurrentDistributorId(),
                IncentivePercentage = dto.IncentivePercentage
            };

            var password = string.IsNullOrEmpty(dto.Password) ? $"Auto@{Guid.NewGuid().ToString("N")[..8]}" : dto.Password;
            var result = await _userManager.CreateAsync(user, password);
            if (!result.Succeeded)
            {
                var errors = result.Errors.Select(e => e.Description.Replace("Username", "Email").Replace("User name", "Email"));
                return (false, errors);
            }

            // Use the role from DTO
            if (!await _roleManager.RoleExistsAsync(dto.Role))
                await _roleManager.CreateAsync(new IdentityRole(dto.Role));

            await _userManager.AddToRoleAsync(user, dto.Role);

            // Get StoreId from authenticated administrator's token
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
            {
                // If no StoreId in token, rollback user creation
                await _userManager.DeleteAsync(user);
                return (false, new[] { "Administrator must be associated with a store to register users." });
            }

            // Create StoreUsers entry with store and branch assignment
            // Administrators are store-level users, so BranchId should always be null
            var storeUser = new StoreUser
            {
                UserId = user.Id,
                StoreId = storeId.Value,
                BranchId = dto.Role == "Administrator" ? null : dto.BranchId,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };
            _context.StoreUsers.Add(storeUser);
            await _context.SaveChangesAsync();

            // Auto-assign modules to the newly registered user.
            // Priority 1: copy the creator's own module assignments.
            // Priority 2 (fallback): copy any module already assigned to this store
            //   so the new user is never left without a module even when the creator's
            //   assignments are absent from the DB (e.g. only cached in localStorage).
            var creatorId = _tenantService.GetCurrentUserId();

            List<(int ModuleId, string ModuleName)> modulesToAssign = new();

            if (!string.IsNullOrEmpty(creatorId))
            {
                var creatorModules = await _context.UserModules
                    .Where(um => um.UserId == creatorId && um.StoreId == storeId.Value && um.IsActive)
                    .Select(um => new { um.ModuleId, um.ModuleName })
                    .ToListAsync();

                modulesToAssign = creatorModules
                    .Select(m => (m.ModuleId, m.ModuleName))
                    .ToList();
            }

            // Fallback: use any module active in this store (deduped by ModuleId in memory)
            if (!modulesToAssign.Any())
            {
                var rawStoreModules = await _context.UserModules
                    .Where(um => um.StoreId == storeId.Value && um.IsActive)
                    .Select(um => new { um.ModuleId, um.ModuleName })
                    .ToListAsync();

                modulesToAssign = rawStoreModules
                    .GroupBy(m => m.ModuleId)
                    .Select(g => (g.Key, g.First().ModuleName))
                    .ToList();
            }

            if (modulesToAssign.Any())
            {
                var newUserModules = modulesToAssign.Select(m => new UserModule
                {
                    UserId = user.Id,
                    StoreId = storeId.Value,
                    ModuleId = m.ModuleId,
                    ModuleName = m.ModuleName,
                    IsActive = true,
                    AssignedDate = DateTimeHelper.Now(_tenantService.GetCountryCode())
                }).ToList();

                _context.UserModules.AddRange(newUserModules);
                await _context.SaveChangesAsync();
            }

            // If referred by a dealer, auto-create DealerUserAssignment with Trial status
            if (referredByUserId != null)
            {
                var dealer = await _context.Dealers
                    .FirstOrDefaultAsync(d => d.Email ==
                        _context.Users.Where(u => u.Id == referredByUserId).Select(u => u.Email).FirstOrDefault());

                if (dealer != null)
                {
                    var assignment = new DealerUserAssignment
                    {
                        UserId = user.Id,
                        DealerId = dealer.Id,
                        SubscriptionStatus = "Trial",
                        TrialStartDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        TrialEndDate = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(7),
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _context.DealerUserAssignments.Add(assignment);
                    await _context.SaveChangesAsync();
                }
            }

            return (true, Enumerable.Empty<string>());
        }

        public async Task<(bool Succeeded, IEnumerable<string> Errors, string? UserId, string? CustomerCode, string? InviteCode)> CreateUserAsync(CreateUserDto dto, bool generateCustomerCode = false)
        {
            // Validate role
            var validRoles = new[] { "SuperAdmin", "Administrator", "Manager", "Staff" };
            if (!validRoles.Contains(dto.Role))
            {
                return (false, new[] { $"Invalid role. Must be one of: {string.Join(", ", validRoles)}" }, null, null, null);
            }

            // Validate referral code if provided
            string? referredByUserId = null;
            if (!string.IsNullOrWhiteSpace(dto.ReferralCode))
            {
                var referrer = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.InviteCode == dto.ReferralCode);

                if (referrer == null)
                {
                    return (false, new[] { "Invalid referral code." }, null, null, null);
                }
                referredByUserId = referrer.Id;
            }

            var user = new ApplicationUser
            {
                UserName = dto.Email,
                Email = dto.Email,
                PhoneNumber = dto.Phone,
                FullName = dto.FullName,
                InviteCode = await GenerateInviteCodeAsync(dto.FullName),
                ReferredByUserId = referredByUserId,
                DistributorId = _tenantService.GetCurrentDistributorId(),
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            if (generateCustomerCode)
            {
                user.CustomerCode = await GenerateCustomerCodeAsync();
            }

            var result = await _userManager.CreateAsync(user, dto.Password);
            if (!result.Succeeded)
            {
                var errors = result.Errors.Select(e => e.Description.Replace("Username", "Email").Replace("User name", "Email"));
                return (false, errors, null, null, null);
            }

            // Ensure role exists
            if (!await _roleManager.RoleExistsAsync(dto.Role))
                await _roleManager.CreateAsync(new IdentityRole(dto.Role));

            // Assign specified role
            await _userManager.AddToRoleAsync(user, dto.Role);

            // If referred by a dealer, auto-create DealerUserAssignment with Trial status
            if (referredByUserId != null)
            {
                var dealer = await _context.Dealers
                    .FirstOrDefaultAsync(d => d.Email == 
                        _context.Users.Where(u => u.Id == referredByUserId).Select(u => u.Email).FirstOrDefault());

                if (dealer != null)
                {
                    var assignment = new DealerUserAssignment
                    {
                        UserId = user.Id,
                        DealerId = dealer.Id,
                        SubscriptionStatus = "Trial",
                        TrialStartDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                        TrialEndDate = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(7),
                        CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                    };
                    _context.DealerUserAssignments.Add(assignment);
                    await _context.SaveChangesAsync();
                }
            }

            return (true, Enumerable.Empty<string>(), user.Id, user.CustomerCode, user.InviteCode);
        }

        public async Task<(bool Succeeded, IEnumerable<string> Errors, string? UserId, string? InviteCode)> CreateAdminManagerAsync(CreateAdminManagerDto dto)
        {
            // Validate role
            if (dto.Role != "Administrator" && dto.Role != "Manager")
            {
                return (false, new[] { "This endpoint only creates Administrator or Manager users." }, null, null);
            }

            // Check if email already exists
            var existingUser = await _userManager.FindByEmailAsync(dto.Email);
            if (existingUser != null)
            {
                return (false, new[] { "EMAIL_EXISTS" }, null, null);
            }

            // Validate referral code if provided
            string? referredByUserId = null;
            if (!string.IsNullOrWhiteSpace(dto.ReferralCode))
            {
                var referrer = await _context.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.InviteCode == dto.ReferralCode);

                if (referrer == null)
                {
                    return (false, new[] { "Invalid referral code." }, null, null);
                }
                referredByUserId = referrer.Id;
            }

            var user = new ApplicationUser
            {
                UserName = dto.Email,
                Email = dto.Email,
                PhoneNumber = dto.Phone,
                CountryCode = dto.CountryCode,
                FullName = dto.FullName,
                InviteCode = await GenerateInviteCodeAsync(dto.FullName),
                ReferredByUserId = referredByUserId,
                DistributorId = _tenantService.GetCurrentDistributorId(),
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            var result = await _userManager.CreateAsync(user, dto.Password);
            if (!result.Succeeded)
            {
                var errors = result.Errors.Select(e => e.Description.Replace("Username", "Email").Replace("User name", "Email"));
                return (false, errors, null, null);
            }

            // Ensure role exists
            if (!await _roleManager.RoleExistsAsync(dto.Role))
                await _roleManager.CreateAsync(new IdentityRole(dto.Role));

            // Assign specified role
            await _userManager.AddToRoleAsync(user, dto.Role);

            // NOTE: DealerUserAssignment is created explicitly by the caller
            // (e.g. the dealer customer onboarding flow) so that planId and
            // executiveId can be included. Do NOT auto-create here to avoid
            // duplicate assignments.

            // Send welcome email in the background so registration doesn't wait on SMTP
            var subject = $"Welcome to Billing Management System";
            var htmlBody = $@"
                    <h2>Welcome, {dto.FullName}!</h2>
                    <p>Your {dto.Role} account has been created successfully.</p>
                    <p>You can log in using your phone number: <strong>{dto.Phone}</strong></p>
                    <p>Thank you!</p>";

            _ = Task.Run(async () =>
            {
                try { await _emailSender.SendEmailAsync(dto.Email, subject, htmlBody); }
                catch { /* Welcome email is non-critical */ }
            });

            return (true, Enumerable.Empty<string>(), user.Id, user.InviteCode);
        }

        private static string GenerateRandomPassword()
        {
            const string upper = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            const string lower = "abcdefghijklmnopqrstuvwxyz";
            const string digits = "0123456789";
            const string special = "@#$!%&";

            var random = new Random();
            var password = new char[12];

            // Ensure at least one of each required type
            password[0] = upper[random.Next(upper.Length)];
            password[1] = lower[random.Next(lower.Length)];
            password[2] = digits[random.Next(digits.Length)];
            password[3] = special[random.Next(special.Length)];

            // Fill remaining characters
            var allChars = upper + lower + digits + special;
            for (int i = 4; i < password.Length; i++)
            {
                password[i] = allChars[random.Next(allChars.Length)];
            }

            // Shuffle
            for (int i = password.Length - 1; i > 0; i--)
            {
                int j = random.Next(i + 1);
                (password[i], password[j]) = (password[j], password[i]);
            }

            return new string(password);
        }

        private async Task<string> GenerateInviteCodeAsync(string fullName)
        {
            // Take first 4 uppercase letters from name (letters only, no spaces/special chars)
            var lettersOnly = new string(fullName.Where(char.IsLetter).ToArray()).ToUpper();
            var prefix = lettersOnly.Length >= 4 ? lettersOnly[..4] : lettersOnly;

            var random = new Random();
            string inviteCode;
            var maxAttempts = 50;
            var attempt = 0;

            do
            {
                var digits = random.Next(10, 99); // 2 random digits (10-99)
                inviteCode = $"{prefix}{digits}";
                attempt++;

                var exists = await _context.Users
                    .AsNoTracking()
                    .AnyAsync(u => u.InviteCode == inviteCode);

                if (!exists) break;

            } while (attempt < maxAttempts);

            // Fallback: append 3 digits if all attempts failed
            if (attempt >= maxAttempts)
            {
                inviteCode = $"{prefix}{random.Next(100, 999)}";
            }

            return inviteCode;
        }

        private async Task<string> GenerateCustomerCodeAsync()
        {
            const string prefix = "CUS-";

            var lastCode = await _context.Users
                .AsNoTracking()
                .Where(u => u.CustomerCode != null && u.CustomerCode.StartsWith(prefix))
                .OrderByDescending(u => u.CustomerCode)
                .Select(u => u.CustomerCode)
                .FirstOrDefaultAsync();

            var nextSequence = 1;
            if (!string.IsNullOrWhiteSpace(lastCode) && lastCode.Length > prefix.Length)
            {
                var numericPart = lastCode.Substring(prefix.Length);
                if (int.TryParse(numericPart, out var parsed))
                {
                    nextSequence = parsed + 1;
                }
            }

            return $"{prefix}{nextSequence:D3}";
        }

        public async Task<LoginResponseDto?> LoginAsync(LoginDto dto)
        {
            var phone = dto.PhoneNumber;
            var user = await _context.Users
                .FirstOrDefaultAsync(u => u.PhoneNumber == phone);

            // If not found and country code provided, try with country code prefix
            if (user == null && !string.IsNullOrWhiteSpace(dto.CountryCode))
            {
                var prefixed = dto.CountryCode.TrimStart('+') + phone.TrimStart('0');
                user = await _context.Users
                    .FirstOrDefaultAsync(u => u.PhoneNumber == prefixed);
            }

            if (user == null) return null;

            // Block inactive (deactivated) accounts
            if (!user.IsActive)
                return null;

            var result = await _signInManager.CheckPasswordSignInAsync(user, dto.Password, false);
            if (!result.Succeeded) return null;

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "Staff";

            // Domain isolation: only enforce when a specific domain is detected
            // (skip when running on localhost/unknown domain — backward compatible)
            if (!_tenantService.IsSuperAdminDomain)
            {
                // Distributor domain → SuperAdmin cannot log in here
                if (role == "SuperAdmin")
                    return null;

                // Non-SuperAdmin users must belong to this domain's distributor
                var domainDistributorId = _tenantService.GetCurrentDistributorId();
                var userDistributorId = await ResolveDistributorIdForUserAsync(user);

                if (domainDistributorId.HasValue && userDistributorId != domainDistributorId)
                    return null;
            }

            var (storeId, branchId) = await GetSessionStoreAndBranchAsync(user.Id, role);
            int? dealerId = null;
            int? distributorId = null;

            if (role == "Dealer")
            {
                dealerId = await ResolveDealerIdForUserAsync(user);
            }

            if (role == "Distributor")
            {
                distributorId = await ResolveDistributorIdForUserAsync(user);
            }

            // Generate access token with claims (DeviceId claim ties it to this device's session)
            var accessToken = _jwtTokenService.GenerateAccessToken(user, roles, storeId, branchId, dealerId, distributorId, dto.DeviceId);
            
            // Generate refresh token
            var refreshToken = _jwtTokenService.GenerateRefreshToken();
            var refreshTokenExpiry = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(7); // 7 days for refresh token

            var loginNow = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // If this device already has active sessions, revoke them so it appears once in the device list.
            if (!string.IsNullOrWhiteSpace(dto.DeviceId))
            {
                var existingDeviceTokens = await _context.RefreshTokens
                    .Where(rt => rt.UserId == user.Id && rt.DeviceId == dto.DeviceId && !rt.IsRevoked)
                    .ToListAsync();
                foreach (var old in existingDeviceTokens)
                {
                    old.IsRevoked = true;
                    old.RevokedAt = loginNow;
                }
            }

            // Save refresh token to database
            var refreshTokenEntity = new RefreshToken
            {
                UserId = user.Id,
                Token = refreshToken,
                ExpiresAt = refreshTokenExpiry,
                CreatedAt = loginNow,
                DeviceId = dto.DeviceId,
                DeviceName = dto.DeviceName,
                Platform = dto.Platform,
                LastActiveAt = loginNow
            };

            _context.RefreshTokens.Add(refreshTokenEntity);
            await _context.SaveChangesAsync();

            // Count how many users were referred by this user
            var referralCount = await _context.Users
                .CountAsync(u => u.ReferredByUserId == user.Id);

            // Check subscription status for this user's store
            var subscriptionStatus = await _subscriptionService.CheckSubscriptionForAnyUserAsync(user.Id);

            // Resolve branding from distributor
            string? companyName = null;
            string? logoUrl = null;

            if (distributorId.HasValue)
            {
                var dist = await _context.Distributors
                    .Where(d => d.Id == distributorId.Value)
                    .Select(d => new { d.CompanyName, d.LogoUrl })
                    .FirstOrDefaultAsync();

                if (dist != null)
                {
                    companyName = dist.CompanyName;
                    logoUrl = dist.LogoUrl;
                }
            }
            else if (role == "Dealer" && dealerId.HasValue)
            {
                // Dealer: resolve via dealer's DistributorId
                var dealer = await _context.Dealers
                    .Where(d => d.Id == dealerId.Value && d.DistributorId.HasValue)
                    .Select(d => d.DistributorId)
                    .FirstOrDefaultAsync();

                if (dealer.HasValue)
                {
                    var dist = await _context.Distributors
                        .Where(d => d.Id == dealer.Value)
                        .Select(d => new { d.CompanyName, d.LogoUrl })
                        .FirstOrDefaultAsync();

                    if (dist != null)
                    {
                        companyName = dist.CompanyName;
                        logoUrl = dist.LogoUrl;
                    }
                }
            }
            else if (companyName == null)
            {
                // Store-level users (Administrator, Manager, Staff): resolve via DealerUserAssignment ? Dealer ? Distributor
                var dealerAssignment = await _context.DealerUserAssignments
                    .Where(dua => dua.UserId == user.Id)
                    .Select(dua => dua.DealerId)
                    .FirstOrDefaultAsync();

                if (dealerAssignment > 0)
                {
                    var distId = await _context.Dealers
                        .Where(d => d.Id == dealerAssignment && d.DistributorId.HasValue)
                        .Select(d => d.DistributorId)
                        .FirstOrDefaultAsync();

                    if (distId.HasValue)
                    {
                        var dist = await _context.Distributors
                            .Where(d => d.Id == distId.Value)
                            .Select(d => new { d.CompanyName, d.LogoUrl })
                            .FirstOrDefaultAsync();

                        if (dist != null)
                        {
                            companyName = dist.CompanyName;
                            logoUrl = dist.LogoUrl;
                        }
                    }
                }
            }

            return new LoginResponseDto
            {
                Message = "Login successful",
                AccessToken = accessToken,
                RefreshToken = refreshToken,
                UserId = user.Id,
                StoreId = storeId,
                BranchId = branchId,
                Role = role,
                ExpiresAt = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddMinutes(60), // Access token expiry
                InviteCode = user.InviteCode,
                ReferralCount = referralCount,
                BranchSubscriptions = subscriptionStatus.BranchSubscriptions,
                CompanyName = companyName,
                LogoUrl = logoUrl
            };
        }

        private async Task<(int? StoreId, int? BranchId)> GetSessionStoreAndBranchAsync(string userId, string role)
        {
            if (role == "SuperAdmin")
                return (null, null);

            var userStore = await _context.StoreUsers.FirstOrDefaultAsync(us => us.UserId == userId);
            return (userStore?.StoreId, role == "Administrator" ? null : userStore?.BranchId);
        }

        public async Task<LoginResponseDto?> RefreshTokenAsync(RefreshTokenRequestDto dto)
        {
            var refreshToken = await _context.RefreshTokens
                .Include(rt => rt.User)
                .FirstOrDefaultAsync(rt => rt.Token == dto.RefreshToken && !rt.IsRevoked);

            if (refreshToken == null || refreshToken.ExpiresAt < DateTimeHelper.Now(_tenantService.GetCountryCode()))
                return null;

            var user = refreshToken.User;
            if (user == null) return null;

            // Block inactive (deactivated) accounts from refreshing tokens
            if (!user.IsActive)
                return null;

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "Staff";

            // Domain isolation on token refresh too
            // (skip when running on localhost/unknown domain — backward compatible)
            if (!_tenantService.IsSuperAdminDomain)
            {
                if (role == "SuperAdmin")
                    return null;

                var domainDistributorId = _tenantService.GetCurrentDistributorId();
                var userDistributorId = await ResolveDistributorIdForUserAsync(user);
                if (domainDistributorId.HasValue && userDistributorId != domainDistributorId)
                    return null;
            }

            var (storeId, branchId) = await GetSessionStoreAndBranchAsync(user.Id, role);
            int? dealerId = null;
            int? distributorId = null;

            if (role == "Dealer")
            {
                dealerId = await ResolveDealerIdForUserAsync(user);
            }

            if (role == "Distributor")
            {
                distributorId = await ResolveDistributorIdForUserAsync(user);
            }

            // Generate new access token (keep it tied to the same device session)
            var accessToken = _jwtTokenService.GenerateAccessToken(user, roles, storeId, branchId, dealerId, distributorId, refreshToken.DeviceId);

            // Generate new refresh token
            var newRefreshToken = _jwtTokenService.GenerateRefreshToken();
            var refreshTokenExpiry = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(7);

            // Revoke old refresh token
            refreshToken.IsRevoked = true;
            refreshToken.RevokedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            // Save new refresh token
            var newRefreshTokenEntity = new RefreshToken
            {
                UserId = user.Id,
                Token = newRefreshToken,
                ExpiresAt = refreshTokenExpiry,
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                DeviceId = refreshToken.DeviceId,
                DeviceName = refreshToken.DeviceName,
                Platform = refreshToken.Platform,
                LastActiveAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            _context.RefreshTokens.Add(newRefreshTokenEntity);
            await _context.SaveChangesAsync();

            var referralCount = await _context.Users
                .CountAsync(u => u.ReferredByUserId == user.Id);

            // Check subscription status for this user's store
            var subscriptionStatus = await _subscriptionService.CheckSubscriptionForAnyUserAsync(user.Id);

            // Resolve branding from distributor
            string? companyName = null;
            string? logoUrl = null;

            if (distributorId.HasValue)
            {
                var dist = await _context.Distributors
                    .Where(d => d.Id == distributorId.Value)
                    .Select(d => new { d.CompanyName, d.LogoUrl })
                    .FirstOrDefaultAsync();

                if (dist != null)
                {
                    companyName = dist.CompanyName;
                    logoUrl = dist.LogoUrl;
                }
            }
            else if (role == "Dealer" && dealerId.HasValue)
            {
                var dealer = await _context.Dealers
                    .Where(d => d.Id == dealerId.Value && d.DistributorId.HasValue)
                    .Select(d => d.DistributorId)
                    .FirstOrDefaultAsync();

                if (dealer.HasValue)
                {
                    var dist = await _context.Distributors
                        .Where(d => d.Id == dealer.Value)
                        .Select(d => new { d.CompanyName, d.LogoUrl })
                        .FirstOrDefaultAsync();

                    if (dist != null)
                    {
                        companyName = dist.CompanyName;
                        logoUrl = dist.LogoUrl;
                    }
                }
            }
            else if (companyName == null)
            {
                // Store-level users: resolve via DealerUserAssignment ? Dealer ? Distributor
                var dealerAssignment = await _context.DealerUserAssignments
                    .Where(dua => dua.UserId == user.Id)
                    .Select(dua => dua.DealerId)
                    .FirstOrDefaultAsync();

                if (dealerAssignment > 0)
                {
                    var distId = await _context.Dealers
                        .Where(d => d.Id == dealerAssignment && d.DistributorId.HasValue)
                        .Select(d => d.DistributorId)
                        .FirstOrDefaultAsync();

                    if (distId.HasValue)
                    {
                        var dist = await _context.Distributors
                            .Where(d => d.Id == distId.Value)
                            .Select(d => new { d.CompanyName, d.LogoUrl })
                            .FirstOrDefaultAsync();

                        if (dist != null)
                        {
                            companyName = dist.CompanyName;
                            logoUrl = dist.LogoUrl;
                        }
                    }
                }
            }

            return new LoginResponseDto
            {
                Message = "Token refreshed successfully",
                AccessToken = accessToken,
                RefreshToken = newRefreshToken,
                UserId = user.Id,
                StoreId = storeId,
                BranchId = branchId,
                Role = role,
                ExpiresAt = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddMinutes(60),
                InviteCode = user.InviteCode,
                ReferralCount = referralCount,
                BranchSubscriptions = subscriptionStatus.BranchSubscriptions,
                CompanyName = companyName,
                LogoUrl = logoUrl
            };
        }

        public async Task<bool> RevokeTokenAsync(string userId)
        {
            var tokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId && !rt.IsRevoked)
                .ToListAsync();

            foreach (var token in tokens)
            {
                token.IsRevoked = true;
                token.RevokedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            }

            await _context.SaveChangesAsync();
            return true;
        }

        public async Task<ActiveDevicesResponseDto> GetActiveDevicesAsync(string userId)
        {
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var devices = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId && !rt.IsRevoked && rt.ExpiresAt > now
                          && rt.DeviceId != null)
                .OrderByDescending(rt => rt.LastActiveAt ?? rt.CreatedAt)
                .Select(rt => new ActiveDeviceDto
                {
                    Id = rt.Id,
                    DeviceId = rt.DeviceId,
                    DeviceName = rt.DeviceName,
                    Platform = rt.Platform,
                    CreatedAt = rt.CreatedAt,
                    LastActiveAt = rt.LastActiveAt
                })
                .ToListAsync();

            return new ActiveDevicesResponseDto
            {
                Count = devices.Count,
                Devices = devices
            };
        }

        public async Task<bool> RevokeDeviceAsync(string userId, int tokenId)
        {
            // Scope to the current user so one user cannot revoke another user's session.
            var token = await _context.RefreshTokens
                .FirstOrDefaultAsync(rt => rt.Id == tokenId && rt.UserId == userId && !rt.IsRevoked);

            if (token == null)
                return false;

            token.IsRevoked = true;
            token.RevokedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _context.SaveChangesAsync();
            return true;
        }

        public async Task LogoutAsync()
        {
            await _signInManager.SignOutAsync();
        }

        private async Task<int?> ResolveDealerIdForUserAsync(ApplicationUser user)
        {
            if (user == null) return null;

            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                var dealerIdFromEmail = await _context.Dealers
                    .Where(d => d.Email == user.Email)
                    .Select(d => (int?)d.Id)
                    .FirstOrDefaultAsync();

                if (dealerIdFromEmail.HasValue)
                {
                    return dealerIdFromEmail;
                }
            }

            var dealerIdFromAssignment = await _context.DealerUserAssignments
                .Where(dua => dua.UserId == user.Id)
                .Select(dua => (int?)dua.DealerId)
                .FirstOrDefaultAsync();

            return dealerIdFromAssignment;
        }

        private async Task<int?> ResolveDistributorIdForUserAsync(ApplicationUser user)
        {
            if (user == null) return null;

            // 1. Check the DistributorId stored on the user (set at registration from domain)
            if (user.DistributorId.HasValue)
            {
                return user.DistributorId;
            }

            // 2. Check if the user themselves IS a distributor
            var distributorIdFromUserId = await _context.Distributors
                .Where(d => d.UserId == user.Id)
                .Select(d => (int?)d.Id)
                .FirstOrDefaultAsync();

            if (distributorIdFromUserId.HasValue)
            {
                return distributorIdFromUserId;
            }

            // 3. Fallback: match by email
            if (!string.IsNullOrWhiteSpace(user.Email))
            {
                var distributorIdFromEmail = await _context.Distributors
                    .Where(d => d.Email == user.Email)
                    .Select(d => (int?)d.Id)
                    .FirstOrDefaultAsync();

                if (distributorIdFromEmail.HasValue)
                {
                    return distributorIdFromEmail;
                }
            }

            return null;
        }

        public async Task<string?> GeneratePasswordResetTokenAsync(ForgotPasswordDto dto)
        {
            var phone = dto.PhoneNumber;
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == phone);

            if (user == null && !string.IsNullOrWhiteSpace(dto.CountryCode))
            {
                var prefixed = dto.CountryCode.TrimStart('+') + phone.TrimStart('0');
                user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == prefixed);
            }

            if (user == null || string.IsNullOrEmpty(user.Email)) return null;

            var otpKey = $"{dto.PhoneNumber}@password-reset.otp";

            var oldOtps = await _context.EmailOtps
                .Where(o => o.Email == otpKey && !o.IsUsed)
                .ToListAsync();
            foreach (var old in oldOtps) old.IsUsed = true;

            var otp = Random.Shared.Next(100000, 999999).ToString();
            _context.EmailOtps.Add(new Domain.Models.EmailOtp
            {
                Email = otpKey,
                Otp = otp,
                ExpiresAt = DateTime.UtcNow.AddMinutes(10),
                IsUsed = false
            });
            await _context.SaveChangesAsync();

            var subject = "Password Reset OTP - Billing Management System";
            var body = $@"
                <!DOCTYPE html>
                <html>
                <head>
                    <style>
                        body {{ font-family: Arial, sans-serif; line-height: 1.6; color: #333; }}
                        .container {{ max-width: 600px; margin: 0 auto; padding: 20px; }}
                        .header {{ background-color: #4CAF50; color: white; padding: 20px; text-align: center; }}
                        .content {{ background-color: #f9f9f9; padding: 20px; border-radius: 5px; }}
                        .otp-box {{ background-color: #fff; border: 2px solid #4CAF50; padding: 20px; border-radius: 5px; margin: 15px 0; text-align: center; }}
                        .otp-code {{ font-size: 32px; font-weight: bold; letter-spacing: 8px; color: #333; }}
                        .footer {{ text-align: center; margin-top: 20px; color: #666; font-size: 12px; }}
                    </style>
                </head>
                <body>
                    <div class='container'>
                        <div class='header'>
                            <h2>Password Reset OTP</h2>
                        </div>
                        <div class='content'>
                            <p>Hello {WebUtility.HtmlEncode(user.FullName ?? user.UserName)},</p>
                            <p>You have requested to reset your password. Use the OTP below to verify your identity:</p>
                            <div class='otp-box'>
                                <p class='otp-code'>{otp}</p>
                            </div>
                            <p>This OTP is valid for <strong>10 minutes</strong>.</p>
                            <p>If you did not request this, please ignore this email.</p>
                        </div>
                        <div class='footer'>
                            <p>&copy; 2026 Billing Management System. All rights reserved.</p>
                        </div>
                    </div>
                </body>
                </html>
            ";
            // Fire-and-forget email to avoid blocking the response
            _ = Task.Run(async () =>
            {
                try { await _emailSender.SendEmailAsync(user.Email, subject, body); } catch { }
            });

            var masked = MaskEmail(user.Email);
            return masked;
        }

        public async Task<(bool Succeeded, string? Token, string? Email)> VerifyResetOtpAsync(VerifyResetOtpDto dto)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == dto.PhoneNumber);
            if (user == null || string.IsNullOrEmpty(user.Email))
                return (false, null, null);

            var otpKey = $"{dto.PhoneNumber}@password-reset.otp";

            var otpRecord = await _context.EmailOtps
                .Where(o => o.Email == otpKey && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (otpRecord == null || otpRecord.Otp != dto.Otp)
                return (false, null, null);

            otpRecord.IsUsed = true;
            await _context.SaveChangesAsync();

            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            return (true, token, user.Email);
        }

        private static string MaskEmail(string email)
        {
            var parts = email.Split('@');
            if (parts.Length != 2) return email;
            var name = parts[0];
            if (name.Length <= 2) return $"{name[0]}***@{parts[1]}";
            return $"{name[0]}***{name[^1]}@{parts[1]}";
        }

        public async Task<(bool Succeeded, IEnumerable<string> Errors)> ResetPasswordAsync(ResetPasswordDto dto)
        {
            var user = await _userManager.Users.FirstOrDefaultAsync(u => u.PhoneNumber == dto.PhoneNumber);
            if (user == null) return (false, new[] { "User not found" });

            var result = await _userManager.ResetPasswordAsync(user, dto.Token, dto.NewPassword);
            if (!result.Succeeded) return (false, result.Errors.Select(e => e.Description));

            return (true, Enumerable.Empty<string>());
        }

        public async Task EnsureRolesAsync()
        {
            string[] roles = { "SuperAdmin", "Administrator", "Manager", "Staff", "Waiter", "Buyer" };

            foreach (var role in roles)
            {
                if (!await _roleManager.RoleExistsAsync(role))
                    await _roleManager.CreateAsync(new IdentityRole(role));
            }
        }

        /// <summary>
        /// Initialize SuperAdmin account for Cydez Technologies
        /// This is a hardcoded super admin that has oversight of the entire system
        /// </summary>
        public async Task<(bool Succeeded, string Message)> InitializeSuperAdminAsync()
        {
            const string SuperAdminEmail = "admin@cydeztechnologies.com";
            const string SuperAdminPassword = "CydezSuper@2026";
            const string SuperAdminFullName = "Cydez Technologies";
            const string SuperAdminPhone = "9544155888";

            // Ensure SuperAdmin role exists
            if (!await _roleManager.RoleExistsAsync("SuperAdmin"))
            {
                await _roleManager.CreateAsync(new IdentityRole("SuperAdmin"));
            }

            // Check if SuperAdmin already exists
            var existingUser = await _userManager.FindByEmailAsync(SuperAdminEmail);
            if (existingUser != null)
            {
                // Ensure user has SuperAdmin role
                var roles = await _userManager.GetRolesAsync(existingUser);
                if (!roles.Contains("SuperAdmin"))
                {
                    await _userManager.AddToRoleAsync(existingUser, "SuperAdmin");
                }
                return (true, "SuperAdmin already exists and role verified");
            }

            // Create SuperAdmin user
            var superAdmin = new ApplicationUser
            {
                UserName = SuperAdminEmail,
                Email = SuperAdminEmail,
                EmailConfirmed = true,
                PhoneNumber = SuperAdminPhone,
                FullName = SuperAdminFullName
            };

            var result = await _userManager.CreateAsync(superAdmin, SuperAdminPassword);
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                return (false, $"Failed to create SuperAdmin: {errors}");
            }

            // Assign SuperAdmin role
            await _userManager.AddToRoleAsync(superAdmin, "SuperAdmin");

            return (true, "SuperAdmin for Cydez Technologies created successfully");
        }

        public async Task<bool> ChangeUserRoleAsync(string email, string role)
        {
            if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(role))
                return false;

            var allowedRoles = new[] { "SuperAdmin", "Administrator", "Manager", "Staff", "Waiter" };
            if (!allowedRoles.Contains(role)) return false;

            var user = await _userManager.FindByEmailAsync(email);
            if (user == null) return false;

            // Protect SuperAdmin users from role changes
            var currentRoles = await _userManager.GetRolesAsync(user);
            if (currentRoles.Contains("SuperAdmin") && email == "admin@cydeztechnologies.com")
            {
                // Cannot change role of the system SuperAdmin
                return false;
            }

            if (currentRoles.Any())
            {
                var removeResult = await _userManager.RemoveFromRolesAsync(user, currentRoles);
                if (!removeResult.Succeeded) return false;
            }

            if (!await _roleManager.RoleExistsAsync(role))
                await _roleManager.CreateAsync(new IdentityRole(role));

            var addResult = await _userManager.AddToRoleAsync(user, role);
            return addResult.Succeeded;
        }

        /// <summary>
        /// Get all users for the current tenant (StoreId), optionally filtered by role
        /// Administrators can see all users in the store
        /// Managers and Staff can see users from their own branch + all Admins of the store
        /// </summary>
        public async Task<IEnumerable<UserDto>> GetUsersAsync(string? role = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var currentUserId = _tenantService.GetCurrentUserId();
            var currentBranchId = _tenantService.GetCurrentBranchId();
            
            if (!storeId.HasValue || string.IsNullOrEmpty(currentUserId))
                return Enumerable.Empty<UserDto>();

            // Get current user's role to determine access level
            var currentUser = await _userManager.FindByIdAsync(currentUserId);
            if (currentUser == null)
                return Enumerable.Empty<UserDto>();

            var currentUserRoles = await _userManager.GetRolesAsync(currentUser);
            var isAdmin = currentUserRoles.Contains("Administrator");

            // Load store info and branches for populating response
            var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId.Value);
            var allBranches = await _context.Branches
                .AsNoTracking()
                .Where(b => b.StoreId == storeId.Value)
                .ToListAsync();

            // Get ALL StoreUsers for this store first
            var allStoreUsers = await _context.StoreUsers
                .Where(su => su.StoreId == storeId.Value)
                .ToListAsync();

            var allUserIds = allStoreUsers.Select(su => su.UserId).ToList();

            // Get all users that belong to this store
            var allUsers = await _userManager.Users
                .Where(u => allUserIds.Contains(u.Id))
                .ToListAsync();

            // Load all active modules for this store in one query, grouped by user
            var allUserModules = await _context.UserModules
                .Where(um => um.StoreId == storeId.Value && um.IsActive && allUserIds.Contains(um.UserId))
                .ToListAsync();

            var modulesByUserId = allUserModules
                .GroupBy(um => um.UserId)
                .ToDictionary(g => g.Key, g => g.Select(um => um.ModuleName).ToList());

            var result = new List<UserDto>();

            foreach (var user in allUsers)
            {
                var roles = await _userManager.GetRolesAsync(user);
                var userRole = roles.FirstOrDefault() ?? "Staff";
                var userIsAdmin = roles.Contains("Administrator");

                var storeUser = allStoreUsers.FirstOrDefault(su => su.UserId == user.Id);

                // For non-admin current users: show only users from same branch OR Administrators
                if (!isAdmin && currentBranchId.HasValue)
                {
                    // Include if: user is an Administrator OR user is in the same branch
                    if (!userIsAdmin && storeUser?.BranchId != currentBranchId.Value)
                        continue;
                }

                // Filter by role if specified
                if (!string.IsNullOrEmpty(role) && !userRole.Equals(role, StringComparison.OrdinalIgnoreCase))
                    continue;

                result.Add(new UserDto
                {
                    Id = user.Id,
                    FullName = user.FullName ?? string.Empty,
                    Email = user.Email ?? string.Empty,
                    Phone = user.PhoneNumber,
                    CountryCode = user.CountryCode,
                    Role = userRole,
                    StoreId = storeId.Value,
                    StoreName = store?.StoreName,
                    BranchId = storeUser?.BranchId,
                    Branches = storeUser?.BranchId.HasValue == true
                        ? allBranches.Where(b => b.Id == storeUser.BranchId).Select(b => new BranchInfoDto { Id = b.Id, Name = b.BranchName ?? string.Empty }).ToList()
                        : allBranches.Select(b => new BranchInfoDto { Id = b.Id, Name = b.BranchName ?? string.Empty }).ToList(),
                    Modules = modulesByUserId.TryGetValue(user.Id, out var mods) ? mods : new List<string>(),
                    CreatedAt = storeUser?.CreatedAt ?? DateTime.MinValue,
                    IsActive = user.IsActive,
                    IncentivePercentage = user.IncentivePercentage
                });
            }

            return result.OrderBy(u => u.Role).ThenBy(u => u.FullName);
        }

        /// <summary>
        /// Get the distinct roles of users in the current store, optionally filtered by branch.
        /// </summary>
        public async Task<IEnumerable<string>> GetRolesAsync(int? branchId = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return Enumerable.Empty<string>();

            var storeUsersQuery = _context.StoreUsers.Where(su => su.StoreId == storeId.Value);
            if (branchId.HasValue)
                storeUsersQuery = storeUsersQuery.Where(su => su.BranchId == branchId.Value);

            var userIds = await storeUsersQuery.Select(su => su.UserId).ToListAsync();
            if (userIds.Count == 0)
                return Enumerable.Empty<string>();

            var users = await _userManager.Users
                .Where(u => userIds.Contains(u.Id))
                .ToListAsync();

            var roles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var user in users)
            {
                foreach (var r in await _userManager.GetRolesAsync(user))
                {
                    if (!string.Equals(r, "SuperAdmin", StringComparison.OrdinalIgnoreCase))
                        roles.Add(r);
                }
            }

            return roles.OrderBy(r => r);
        }

        /// <summary>
        /// Get a specific user by ID (tenant-filtered)
        /// Administrators can see any user in the store
        /// Managers and Staff can only see users from their own branch
        /// </summary>
        public async Task<UserDto?> GetUserByIdAsync(string userId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            var currentUserId = _tenantService.GetCurrentUserId();
            var currentBranchId = _tenantService.GetCurrentBranchId();
            
            if (!storeId.HasValue || string.IsNullOrEmpty(currentUserId))
                return null;

            // Get current user's role to determine access level
            var currentUser = await _userManager.FindByIdAsync(currentUserId);
            if (currentUser == null)
                return null;

            var currentUserRoles = await _userManager.GetRolesAsync(currentUser);
            var isAdmin = currentUserRoles.Contains("Administrator");

            // Verify user belongs to this store
            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId && su.StoreId == storeId.Value);

            if (storeUser == null)
                return null;

            // For non-admins, verify user is in the same branch
            if (!isAdmin && currentBranchId.HasValue && storeUser.BranchId != currentBranchId.Value)
                return null;

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return null;

            var roles = await _userManager.GetRolesAsync(user);

            var store = await _context.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId.Value);
            var branches = await _context.Branches
                .AsNoTracking()
                .Where(b => b.StoreId == storeId.Value)
                .ToListAsync();

            return new UserDto
            {
                Id = user.Id,
                FullName = user.FullName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                Phone = user.PhoneNumber,
                CountryCode = user.CountryCode,
                Role = roles.FirstOrDefault() ?? "Staff",
                StoreId = storeId.Value,
                StoreName = store?.StoreName,
                BranchId = storeUser.BranchId,
                Branches = storeUser.BranchId.HasValue
                    ? branches.Where(b => b.Id == storeUser.BranchId).Select(b => new BranchInfoDto { Id = b.Id, Name = b.BranchName ?? string.Empty }).ToList()
                    : branches.Select(b => new BranchInfoDto { Id = b.Id, Name = b.BranchName ?? string.Empty }).ToList(),
                CreatedAt = storeUser.CreatedAt
            };
        }

        /// <summary>
        /// Partially update a user (tenant-filtered). Only non-null fields in the DTO are applied.
        /// Can only update users that belong to the current store.
        /// </summary>
        public async Task<(bool Succeeded, bool NotFound, IEnumerable<string> Errors)> UpdateUserAsync(string userId, UpdateUserDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return (false, true, new[] { "Store not found in token." });

            // Verify the target user belongs to the current store
            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId && su.StoreId == storeId.Value);
            if (storeUser == null)
                return (false, true, new[] { "User not found or does not belong to your store" });

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return (false, true, new[] { "User not found or does not belong to your store" });

            // Phone — ensure uniqueness across accounts
            if (dto.Phone != null && dto.Phone != user.PhoneNumber)
            {
                var phoneExists = await _userManager.Users
                    .AnyAsync(u => u.PhoneNumber == dto.Phone && u.Id != userId);
                if (phoneExists)
                    return (false, false, new[] { "This phone number is already associated with another account. Please use a different number." });
                user.PhoneNumber = dto.Phone;
            }

            // Email (and UserName, which mirrors the email) — ensure uniqueness
            if (!string.IsNullOrWhiteSpace(dto.Email) &&
                !string.Equals(dto.Email, user.Email, StringComparison.OrdinalIgnoreCase))
            {
                var emailExists = await _userManager.Users
                    .AnyAsync(u => u.Email == dto.Email && u.Id != userId);
                if (emailExists)
                    return (false, false, new[] { $"Email '{dto.Email}' is already taken." });

                var setUserNameResult = await _userManager.SetUserNameAsync(user, dto.Email);
                if (!setUserNameResult.Succeeded)
                    return (false, false, setUserNameResult.Errors.Select(e => e.Description));

                var setEmailResult = await _userManager.SetEmailAsync(user, dto.Email);
                if (!setEmailResult.Succeeded)
                    return (false, false, setEmailResult.Errors.Select(e => e.Description));
            }

            if (dto.FullName != null)
                user.FullName = dto.FullName;

            if (dto.CountryCode != null)
                user.CountryCode = dto.CountryCode;

            if (dto.IncentivePercentage.HasValue)
                user.IncentivePercentage = dto.IncentivePercentage.Value;

            if (dto.IsActive.HasValue)
                user.IsActive = dto.IsActive.Value;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return (false, false, result.Errors.Select(e => e.Description));

            // Invalidate permission cache so updated details reflect immediately
            _permissionService.InvalidateUserCache(userId, storeId.Value);

            return (true, false, Enumerable.Empty<string>());
        }

        /// <summary>
        /// Delete a user (tenant-filtered - can only delete users in same store)
        /// </summary>
        public async Task<bool> DeleteUserAsync(string userId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return false;

            // Verify user belongs to this store
            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId && su.StoreId == storeId.Value);

            if (storeUser == null)
                return false;

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return false;

            await using var transaction = await _context.Database.BeginTransactionAsync();

            // Remove StoreUser entry
            _context.StoreUsers.Remove(storeUser);

            // Revoke all refresh tokens
            var tokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == userId)
                .ToListAsync();
            _context.RefreshTokens.RemoveRange(tokens);

            await _context.SaveChangesAsync();

            // Try a hard delete. It fails when the user is referenced by business records
            // (sales, purchases, KOTs, ...), which must be kept.
            await transaction.CreateSavepointAsync("BeforeUserDelete");
            var hardDeleted = false;
            try
            {
                var result = await _userManager.DeleteAsync(user);
                hardDeleted = result.Succeeded;
            }
            catch (DbUpdateException)
            {
                hardDeleted = false;
            }

            if (!hardDeleted)
            {
                // Undo the failed delete and fall back to deactivating the user.
                // Email and phone are freed so they can be registered again; history stays intact.
                await transaction.RollbackToSavepointAsync("BeforeUserDelete");
                await _context.Entry(user).ReloadAsync();

                var freeEmail = $"deleted_{user.Id}@inactive.local";
                user.IsActive = false;
                user.DeactivatedEmail = user.Email;
                user.Email = freeEmail;
                user.UserName = freeEmail;
                user.NormalizedEmail = freeEmail.ToUpperInvariant();
                user.NormalizedUserName = freeEmail.ToUpperInvariant();
                user.PhoneNumber = null;
                user.LockoutEnabled = true;
                user.LockoutEnd = DateTimeOffset.MaxValue;
                user.SecurityStamp = Guid.NewGuid().ToString();

                await _context.SaveChangesAsync();
            }

            await transaction.CommitAsync();
            return true;
        }

        /// <summary>
        /// Get the current logged-in user's profile
        /// Includes store info and all branches for admins
        /// </summary>
        public async Task<UserDto?> GetCurrentUserProfileAsync()
        {
            var userId = _tenantService.GetCurrentUserId();
            var storeId = _tenantService.GetCurrentStoreId();
            
            if (string.IsNullOrEmpty(userId) || !storeId.HasValue)
                return null;

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return null;

            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId && su.StoreId == storeId.Value);
            if (storeUser == null)
                return null;

            var roles = await _userManager.GetRolesAsync(user);
            var role = roles.FirstOrDefault() ?? "Staff";
            var isAdmin = role == "Administrator";

            // Get store name
            var store = await _context.Stores.FindAsync(storeId.Value);
            var storeName = store?.StoreName;

            // Get branches based on user assignment
            List<BranchInfoDto> branches;
            if (storeUser.BranchId.HasValue)
            {
                // User is assigned to a specific branch - return only that branch
                var branch = await _context.Branches.FindAsync(storeUser.BranchId.Value);
                branches = branch != null 
                    ? new List<BranchInfoDto> { new BranchInfoDto { Id = branch.Id, Name = branch.BranchName } }
                    : new List<BranchInfoDto>();
            }
            else
            {
                // User has no specific branch (admin) - return all branches
                branches = await _context.Branches
                    .Where(b => b.StoreId == storeId.Value)
                    .Select(b => new BranchInfoDto
                    {
                        Id = b.Id,
                        Name = b.BranchName
                    })
                    .ToListAsync();
            }

            // Get active modules assigned to this user for the store
            var modules = await _context.UserModules
                .Where(um => um.UserId == userId && um.StoreId == storeId.Value && um.IsActive)
                .Select(um => um.ModuleName)
                .ToListAsync();

            return new UserDto
            {
                Id = user.Id,
                FullName = user.FullName ?? string.Empty,
                Email = user.Email ?? string.Empty,
                Phone = user.PhoneNumber,
                CountryCode = user.CountryCode,
                Role = role,
                StoreId = storeId.Value,
                StoreName = storeName,
                BranchId = storeUser.BranchId,
                Branches = branches,
                Modules = modules,
                CreatedAt = storeUser.CreatedAt
            };
        }

        /// <summary>
        /// Update the current logged-in user's profile (name, phone)
        /// </summary>
        public async Task<(bool Succeeded, IEnumerable<string> Errors)> UpdateProfileAsync(UpdateProfileDto dto)
        {
            var userId = _tenantService.GetCurrentUserId();
            if (string.IsNullOrEmpty(userId))
                return (false, new[] { "User not authenticated" });

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return (false, new[] { "User not found" });

            // Check if the new phone number is already used by another account
            if (!string.IsNullOrEmpty(dto.Phone) && dto.Phone != user.PhoneNumber)
            {
                var phoneExists = await _userManager.Users
                    .AnyAsync(u => u.PhoneNumber == dto.Phone && u.Id != userId);
                if (phoneExists)
                    return (false, new[] { "This phone number is already associated with another account. Please use a different number." });
            }

            user.FullName = dto.FullName;
            user.PhoneNumber = dto.Phone;

            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return (false, result.Errors.Select(e => e.Description));

            // Invalidate permission cache so updated name reflects immediately
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId.HasValue)
                _permissionService.InvalidateUserCache(userId, storeId.Value);

            return (true, Enumerable.Empty<string>());
        }

        /// <summary>
        /// Change the current logged-in user's password
        /// </summary>
        public async Task<(bool Succeeded, IEnumerable<string> Errors)> ChangePasswordAsync(ChangePasswordDto dto)
        {
            var userId = _tenantService.GetCurrentUserId();
            if (string.IsNullOrEmpty(userId))
                return (false, new[] { "User not authenticated. Please log in and try again." });

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return (false, new[] { "User account not found. Please log in again." });

            // Verify the current password first for a clearer error message
            var isCurrentPasswordValid = await _userManager.CheckPasswordAsync(user, dto.CurrentPassword);
            if (!isCurrentPasswordValid)
                return (false, new[] { "The current password you entered is incorrect. Please try again." });

            // Check if new password is same as current password
            if (dto.CurrentPassword == dto.NewPassword)
                return (false, new[] { "New password must be different from your current password." });

            var result = await _userManager.ChangePasswordAsync(user, dto.CurrentPassword, dto.NewPassword);
            if (!result.Succeeded)
            {
                // Map Identity errors to more user-friendly messages
                var errors = result.Errors.Select(e => e.Code switch
                {
                    "PasswordTooShort" => "Password must be at least 6 characters long.",
                    "PasswordRequiresNonAlphanumeric" => "Password must contain at least one special character (e.g., @, #, $, !).",
                    "PasswordRequiresDigit" => "Password must contain at least one digit (0-9).",
                    "PasswordRequiresUpper" => "Password must contain at least one uppercase letter (A-Z).",
                    "PasswordRequiresLower" => "Password must contain at least one lowercase letter (a-z).",
                    "PasswordRequiresUniqueChars" => "Password must contain more unique characters.",
                    _ => e.Description
                });
                return (false, errors);
            }

            // Log out all other devices while keeping the current device signed in.
            var revokeNow = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var otherDeviceTokens = await _context.RefreshTokens
                .Where(rt => rt.UserId == user.Id
                    && !rt.IsRevoked
                    && (string.IsNullOrWhiteSpace(dto.DeviceId) || rt.DeviceId != dto.DeviceId))
                .ToListAsync();
            foreach (var token in otherDeviceTokens)
            {
                token.IsRevoked = true;
                token.RevokedAt = revokeNow;
            }
            if (otherDeviceTokens.Count > 0)
                await _context.SaveChangesAsync();

            return (true, Enumerable.Empty<string>());
        }

        public async Task<CustomerInviteCodeDto?> GetCustomerInviteCodeAsync()
        {
            var userId = _tenantService.GetCurrentUserId();
            if (string.IsNullOrEmpty(userId))
                return null;

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return null;

            var referrals = await _context.Users
                .AsNoTracking()
                .Where(u => u.ReferredByUserId == userId)
                .OrderByDescending(u => u.CreatedAt)
                .Select(u => new ReferralDto
                {
                    FullName = u.FullName,
                    Email = u.Email,
                    JoinedAt = u.CreatedAt
                })
                .ToListAsync();

            return new CustomerInviteCodeDto
            {
                UserId = user.Id,
                FullName = user.FullName,
                InviteCode = user.InviteCode,
                ReferralCount = referrals.Count,
                Referrals = referrals
            };
        }

        public async Task<object?> FindByEmailAsync(string email)
        {
            return await _userManager.FindByEmailAsync(email);
        }

        public async Task<(bool Succeeded, string Message, bool IsActive)> ToggleUserStatusAsync(string userId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (!storeId.HasValue)
                return (false, "Store not found.", false);

            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId && su.StoreId == storeId.Value);
            if (storeUser == null)
                return (false, "User not found in this store.", false);

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null)
                return (false, "User not found.", false);

            var roles = await _userManager.GetRolesAsync(user);
            if (!roles.Contains("Waiter"))
                return (false, "Only Waiter users can be toggled via this endpoint.", false);

            user.IsActive = !user.IsActive;
            var result = await _userManager.UpdateAsync(user);
            if (!result.Succeeded)
                return (false, "Failed to update waiter status.", user.IsActive);

            // When deactivating: revoke all active refresh tokens so they cannot re-authenticate
            if (!user.IsActive)
            {
                var tokens = await _context.RefreshTokens
                    .Where(rt => rt.UserId == userId && !rt.IsRevoked)
                    .ToListAsync();
                foreach (var token in tokens)
                {
                    token.IsRevoked = true;
                    token.RevokedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }
                await _context.SaveChangesAsync();
            }

            var statusLabel = user.IsActive ? "activated" : "deactivated";
            return (true, $"Waiter {statusLabel} successfully.", user.IsActive);
        }

        public async Task<bool> CheckMobileNumberExistsAsync(string number)
        {
            return await _userManager.Users
                .AnyAsync(u => u.PhoneNumber == number);
        }

        public async Task<(bool Succeeded, string Message)> RequestStoreDeleteOtpAsync()
        {
            var userId = _tenantService.GetCurrentUserId();
            var storeId = _tenantService.GetCurrentStoreId();

            if (string.IsNullOrEmpty(userId) || !storeId.HasValue)
                return (false, "Unable to resolve current user or store");

            var store = await _context.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value);
            if (store == null)
                return (false, "Store not found");

            if (store.AdminId != userId)
                return (false, "Only the store admin can delete the account");

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || string.IsNullOrEmpty(user.PhoneNumber))
                return (false, "User not found or phone number missing");

            var otpKey = $"{user.PhoneNumber}@store-delete.otp";

            var oldOtps = await _context.EmailOtps
                .Where(o => o.Email == otpKey && !o.IsUsed)
                .ToListAsync();
            foreach (var old in oldOtps) old.IsUsed = true;

            var otp = Random.Shared.Next(100000, 999999).ToString();
            _context.EmailOtps.Add(new EmailOtp
            {
                Email = otpKey,
                Otp = otp,
                ExpiresAt = DateTime.UtcNow.AddMinutes(10),
                IsUsed = false
            });
            await _context.SaveChangesAsync();

            var sent = await _whatsAppSender.SendOtpAsync(user.PhoneNumber, user.FullName ?? "User", otp);
            if (!sent)
                return (false, "Failed to send OTP. Please try again.");

            var maskedPhone = user.PhoneNumber.Length > 4
                ? user.PhoneNumber[..2] + new string('*', user.PhoneNumber.Length - 4) + user.PhoneNumber[^2..]
                : user.PhoneNumber;

            return (true, $"OTP sent to {maskedPhone}");
        }

        public async Task<(bool Succeeded, string Message)> ConfirmStoreDeleteAsync(string otp)
        {
            var userId = _tenantService.GetCurrentUserId();
            var storeId = _tenantService.GetCurrentStoreId();

            if (string.IsNullOrEmpty(userId) || !storeId.HasValue)
                return (false, "Unable to resolve current user or store");

            var store = await _context.Stores.FirstOrDefaultAsync(s => s.Id == storeId.Value);
            if (store == null)
                return (false, "Store not found");

            if (store.AdminId != userId)
                return (false, "Only the store admin can delete the account");

            var user = await _userManager.FindByIdAsync(userId);
            if (user == null || string.IsNullOrEmpty(user.PhoneNumber))
                return (false, "User not found or phone number missing");

            var otpKey = $"{user.PhoneNumber}@store-delete.otp";
            var otpRecord = await _context.EmailOtps
                .Where(o => o.Email == otpKey && !o.IsUsed && o.ExpiresAt > DateTime.UtcNow)
                .OrderByDescending(o => o.CreatedAt)
                .FirstOrDefaultAsync();

            if (otpRecord == null || otpRecord.Otp != otp)
                return (false, "Invalid or expired OTP");

            otpRecord.IsUsed = true;
            await _context.SaveChangesAsync();

            var userIds = await _context.StoreUsers
                .Where(su => su.StoreId == storeId.Value)
                .Select(su => su.UserId)
                .ToListAsync();

            var filePaths = new List<string>();
            if (!string.IsNullOrEmpty(store.Logo))
                filePaths.Add(store.Logo);

            var catalogImages = await _context.Set<OnlineCatalogItemImage>()
                .Where(img => _context.Set<OnlineCatalogItem>().Any(ci => ci.Id == img.OnlineCatalogItemId && ci.StoreId == storeId.Value))
                .Select(img => img.ImageUrl)
                .ToListAsync();
            filePaths.AddRange(catalogImages.Where(p => !string.IsNullOrEmpty(p))!);

            var checkinImages = await _context.GuestCheckIns
                .Where(c => c.StoreId == storeId.Value)
                .Select(c => new { c.IdProofImageUrl, c.GuestPhotoUrl })
                .ToListAsync();
            foreach (var ci in checkinImages)
            {
                if (!string.IsNullOrEmpty(ci.IdProofImageUrl)) filePaths.Add(ci.IdProofImageUrl);
                if (!string.IsNullOrEmpty(ci.GuestPhotoUrl)) filePaths.Add(ci.GuestPhotoUrl);
            }

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                var sid = storeId.Value;
                var userIdParams = string.Join(",", userIds.Select((_, i) => $"@u{i}"));
                var userSqlParams = userIds.Select((id, i) => new Microsoft.Data.SqlClient.SqlParameter($"@u{i}", id)).ToArray();
                var storeParam = new Microsoft.Data.SqlClient.SqlParameter("@p0", sid);

                var allParams = new List<Microsoft.Data.SqlClient.SqlParameter> { storeParam };
                allParams.AddRange(userSqlParams);

                var sql = $@"
-- WAVE 1: Leaf/child tables
DELETE FROM SalesItems WHERE SalesHeaderId IN (SELECT Id FROM SalesHeaders WHERE StoreId = @p0);
DELETE FROM PaymentDetails WHERE SalesHeaderId IN (SELECT Id FROM SalesHeaders WHERE StoreId = @p0);
DELETE FROM SalesReturnItems WHERE SalesReturnHeaderId IN (SELECT Id FROM SalesReturnHeaders WHERE StoreId = @p0);
DELETE FROM PurchaseItems WHERE PurchaseId IN (SELECT Id FROM PurchaseHeaders WHERE StoreId = @p0);
DELETE FROM PurchaseOrderItems WHERE PurchaseOrderId IN (SELECT Id FROM PurchaseOrderHeaders WHERE StoreId = @p0);
DELETE FROM PurchaseReturnItems WHERE PurchaseReturnId IN (SELECT Id FROM PurchaseReturns WHERE StoreId = @p0);
DELETE FROM QuotationItems WHERE QuotationHeaderId IN (SELECT Id FROM QuotationHeaders WHERE StoreId = @p0);
DELETE FROM QuotationAdvancePayments WHERE QuotationHeaderId IN (SELECT Id FROM QuotationHeaders WHERE StoreId = @p0);
DELETE FROM BOMFinalProducts WHERE BOMId IN (SELECT Id FROM BOMs WHERE StoreId = @p0);
DELETE FROM BOMRawMaterials WHERE BOMId IN (SELECT Id FROM BOMs WHERE StoreId = @p0);
DELETE FROM ProductionFinalProductItems WHERE ProductionEntryId IN (SELECT Id FROM ProductionEntries WHERE StoreId = @p0);
DELETE FROM ProductionRawMaterialItems WHERE ProductionEntryId IN (SELECT Id FROM ProductionEntries WHERE StoreId = @p0);
DELETE FROM DeliveryNoteItems WHERE DeliveryNoteId IN (SELECT Id FROM DeliveryNotes WHERE StoreId = @p0);
DELETE FROM DeliveryItemNoteItems WHERE DeliveryItemNoteId IN (SELECT Id FROM DeliveryItemNotes WHERE StoreId = @p0);
DELETE FROM ReceiptNoteItems WHERE ReceiptNoteId IN (SELECT Id FROM ReceiptNotes WHERE StoreId = @p0);
DELETE FROM KotItems WHERE KotHeaderId IN (SELECT Id FROM KotHeaders WHERE StoreId = @p0);
DELETE FROM HeldCartItems WHERE HeldCartId IN (SELECT Id FROM HeldCarts WHERE StoreId = @p0);
DELETE FROM CakeOrderItems WHERE CakeOrderId IN (SELECT Id FROM CakeOrders WHERE StoreId = @p0);
DELETE FROM RentalSaleItems WHERE RentalSaleHeaderId IN (SELECT Id FROM RentalSaleHeaders WHERE StoreId = @p0);
DELETE FROM RentalSalePaymentDetails WHERE RentalSaleHeaderId IN (SELECT Id FROM RentalSaleHeaders WHERE StoreId = @p0);
DELETE FROM LaundryOrderItems WHERE LaundryOrderHeaderId IN (SELECT Id FROM LaundryOrderHeaders WHERE StoreId = @p0);
DELETE FROM LaundryOrderPaymentDetails WHERE LaundryOrderHeaderId IN (SELECT Id FROM LaundryOrderHeaders WHERE StoreId = @p0);
DELETE FROM ServiceRegisterEntryFields WHERE EntryId IN (SELECT Id FROM ServiceRegisterEntries WHERE StoreId = @p0);
DELETE FROM ServiceRegisterEntryItems WHERE EntryId IN (SELECT Id FROM ServiceRegisterEntries WHERE StoreId = @p0);
DELETE FROM ServiceRegisterFieldOptions WHERE FieldId IN (SELECT Id FROM ServiceRegisterFields WHERE HeaderId IN (SELECT Id FROM ServiceRegisterHeaders WHERE TemplateId IN (SELECT Id FROM ServiceRegisterTemplates WHERE StoreId = @p0)));
DELETE FROM ServiceRegisterFields WHERE HeaderId IN (SELECT Id FROM ServiceRegisterHeaders WHERE TemplateId IN (SELECT Id FROM ServiceRegisterTemplates WHERE StoreId = @p0));
DELETE FROM ServiceRegisterHeaders WHERE TemplateId IN (SELECT Id FROM ServiceRegisterTemplates WHERE StoreId = @p0);
DELETE FROM ServiceRegisterTemplateTerms WHERE TemplateId IN (SELECT Id FROM ServiceRegisterTemplates WHERE StoreId = @p0);
DELETE FROM ServiceRegisterTemplateAcknowledgementSections WHERE TemplateId IN (SELECT Id FROM ServiceRegisterTemplates WHERE StoreId = @p0);
DELETE FROM RecipeItems WHERE RecipeId IN (SELECT Id FROM Recipes WHERE StoreId = @p0);
DELETE FROM RecipeAdditionalCharges WHERE RecipeId IN (SELECT Id FROM Recipes WHERE StoreId = @p0);
DELETE FROM RecipeConsumptionLogs WHERE StoreId = @p0;
DELETE FROM GuestCheckInGuests WHERE GuestCheckInId IN (SELECT Id FROM GuestCheckIns WHERE StoreId = @p0);
DELETE FROM GuestCheckInPayments WHERE GuestCheckInId IN (SELECT Id FROM GuestCheckIns WHERE StoreId = @p0);
DELETE FROM OnlineCartItems WHERE OnlineCartId IN (SELECT Id FROM OnlineCarts WHERE StoreId = @p0);
DELETE FROM BuyerOrderItems WHERE BuyerOrderId IN (SELECT Id FROM BuyerOrders WHERE StoreId = @p0);
DELETE FROM OnlineCatalogItemImages WHERE OnlineCatalogItemId IN (SELECT Id FROM OnlineCatalogItems WHERE StoreId = @p0);
DELETE FROM OnlineCatalogItemHighlights WHERE OnlineCatalogItemId IN (SELECT Id FROM OnlineCatalogItems WHERE StoreId = @p0);
DELETE FROM OnlineCatalogItemVariants WHERE OnlineCatalogItemId IN (SELECT Id FROM OnlineCatalogItems WHERE StoreId = @p0);
DELETE FROM JournalEntryDetails WHERE JournalEntryId IN (SELECT Id FROM JournalEntries WHERE StoreId = @p0);
DELETE FROM PaymentVoucherEntries WHERE PaymentVoucherId IN (SELECT Id FROM PaymentVouchers WHERE StoreId = @p0);
DELETE FROM ReceiptVoucherEntries WHERE ReceiptVoucherId IN (SELECT Id FROM ReceiptVouchers WHERE StoreId = @p0);
DELETE FROM PriceListItems WHERE PriceListId IN (SELECT Id FROM PriceLists WHERE StoreId = @p0);
DELETE FROM LaundryPriceListItems WHERE LaundryPriceListId IN (SELECT Id FROM LaundryPriceLists WHERE StoreId = @p0);
DELETE FROM StockTransferItems WHERE StockTransferId IN (SELECT Id FROM StockTransfers WHERE StoreId = @p0);

-- WAVE 2: Parent/header tables
DELETE FROM SalesHeaders WHERE StoreId = @p0;
DELETE FROM SalesReturnHeaders WHERE StoreId = @p0;
DELETE FROM SalesReturns WHERE StoreId = @p0;
DELETE FROM PurchaseReturns WHERE StoreId = @p0;
DELETE FROM PurchaseHeaders WHERE StoreId = @p0;
DELETE FROM PurchaseOrderHeaders WHERE StoreId = @p0;
DELETE FROM CakeOrders WHERE StoreId = @p0;
DELETE FROM RentalSaleHeaders WHERE StoreId = @p0;
DELETE FROM LaundryOrderHeaders WHERE StoreId = @p0;
DELETE FROM QuotationHeaders WHERE StoreId = @p0;
DELETE FROM HeldCarts WHERE StoreId = @p0;
DELETE FROM KotHeaders WHERE StoreId = @p0;
DELETE FROM DeliveryNotes WHERE StoreId = @p0;
DELETE FROM DeliveryItemNotes WHERE StoreId = @p0;
DELETE FROM ReceiptNotes WHERE StoreId = @p0;
DELETE FROM BOMs WHERE StoreId = @p0;
DELETE FROM ProductionEntries WHERE StoreId = @p0;
DELETE FROM JournalEntries WHERE StoreId = @p0;
DELETE FROM PaymentVouchers WHERE StoreId = @p0;
DELETE FROM ReceiptVouchers WHERE StoreId = @p0;
DELETE FROM InvoicePayments WHERE StoreId = @p0;
DELETE FROM ServiceRegisterEntries WHERE StoreId = @p0;
DELETE FROM ServiceRegisterTemplates WHERE StoreId = @p0;
DELETE FROM Recipes WHERE StoreId = @p0;
DELETE FROM GuestCheckIns WHERE StoreId = @p0;
DELETE FROM StockTransfers WHERE StoreId = @p0;
DELETE FROM StockAdjustments WHERE StoreId = @p0;
DELETE FROM PriceLists WHERE StoreId = @p0;
DELETE FROM LaundryPriceLists WHERE StoreId = @p0;
DELETE FROM OnlineCarts WHERE StoreId = @p0;
DELETE FROM BuyerOrders WHERE StoreId = @p0;
DELETE FROM OnlineCatalogItems WHERE StoreId = @p0;
DELETE FROM OnlineStoreSettings WHERE StoreId = @p0;
DELETE FROM DeliveryAreas WHERE StoreId = @p0;
DELETE FROM DayEndClosings WHERE StoreId = @p0;

-- CRM
DELETE FROM CrmLeadAssignments WHERE StoreId = @p0;
DELETE FROM CrmLeadInteractions WHERE StoreId = @p0;
DELETE FROM CrmTasks WHERE StoreId = @p0;
DELETE FROM CrmProposals WHERE StoreId = @p0;
DELETE FROM CrmProposalStages WHERE StoreId = @p0;
DELETE FROM CrmLeads WHERE StoreId = @p0;
DELETE FROM CrmLeadStages WHERE StoreId = @p0;
DELETE FROM CrmLeadPriorities WHERE StoreId = @p0;

-- WAVE 3: Master data & settings
DELETE FROM ItemOrderTypePrices WHERE StoreId = @p0;
DELETE FROM ItemVariants WHERE ItemId IN (SELECT Id FROM Items WHERE StoreId = @p0);
DELETE FROM OpeningStocks WHERE StoreId = @p0;
DELETE FROM InventoryBatches WHERE StoreId = @p0;
DELETE FROM Items WHERE StoreId = @p0;
DELETE FROM Categories WHERE StoreId = @p0;
DELETE FROM Customers WHERE StoreId = @p0;
DELETE FROM CustomerAreas WHERE StoreId = @p0;
DELETE FROM Vendors WHERE StoreId = @p0;
DELETE FROM Manufacturers WHERE StoreId = @p0;
DELETE FROM Salesmen WHERE StoreId = @p0;
DELETE FROM Ledgers WHERE StoreId = @p0;
DELETE FROM AccountGroups WHERE StoreId = @p0;
DELETE FROM OrderTypes WHERE StoreId = @p0;
DELETE FROM ReceiptSettings WHERE StoreId = @p0;
DELETE FROM InvoiceSettings WHERE StoreId = @p0;
DELETE FROM GeneralSettings WHERE StoreId = @p0;
DELETE FROM PaymentServices WHERE StoreId = @p0;
DELETE FROM AppModuleSettings WHERE StoreId = @p0;
DELETE FROM BranchBarcodeSettings WHERE StoreId = @p0;
DELETE FROM A4Templates WHERE StoreId = @p0;
DELETE FROM PosTerminals WHERE StoreId = @p0;
DELETE FROM UpiAccounts WHERE StoreId = @p0;
DELETE FROM PrinterCategories WHERE PrinterId IN (SELECT Id FROM Printers WHERE StoreId = @p0);
DELETE FROM Printers WHERE StoreId = @p0;
DELETE FROM Rooms WHERE StoreId = @p0;
DELETE FROM RoomTypes WHERE StoreId = @p0;
DELETE FROM Subscriptions WHERE StoreId = @p0;
DELETE FROM RazorpayOrders WHERE StoreId = @p0;
DELETE FROM ImportHistories WHERE StoreId = @p0;

-- WAVE 4: Branch-level
DELETE FROM BranchTables WHERE BranchId IN (SELECT Id FROM Branches WHERE StoreId = @p0);
DELETE FROM Branches WHERE StoreId = @p0;

-- WAVE 5: User-scoped tables
DELETE FROM UserPermissions WHERE StoreId = @p0;
DELETE FROM UserModules WHERE StoreId = @p0;
DELETE FROM UserActivityLogs WHERE UserId IN ({userIdParams});
DELETE FROM RefreshTokens WHERE UserId IN ({userIdParams});
DELETE FROM DealerUserAssignments WHERE UserId IN ({userIdParams});
DELETE FROM KeyUsages WHERE UserId IN ({userIdParams});
DELETE FROM KeyTransactions WHERE UserId IN ({userIdParams});

-- WAVE 6: StoreUser
DELETE FROM StoreUsers WHERE StoreId = @p0;

-- WAVE 7: Identity tables
UPDATE AspNetUsers SET ReferredByUserId = NULL WHERE ReferredByUserId IN ({userIdParams});
DELETE FROM BuyerDeliveryAddresses WHERE BuyerUserId IN ({userIdParams});
DELETE FROM AspNetUserRoles WHERE UserId IN ({userIdParams});
DELETE FROM AspNetUserClaims WHERE UserId IN ({userIdParams});
DELETE FROM AspNetUserLogins WHERE UserId IN ({userIdParams});
DELETE FROM AspNetUserTokens WHERE UserId IN ({userIdParams});
DELETE FROM AspNetUsers WHERE Id IN ({userIdParams});

-- WAVE 8: Store
DELETE FROM Stores WHERE Id = @p0;
";

                await _context.Database.ExecuteSqlRawAsync(sql, allParams.Cast<object>().ToArray());
                await transaction.CommitAsync();
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }

            foreach (var path in filePaths)
            {
                try
                {
                    var fullPath = Path.Combine(_env.WebRootPath, path.TrimStart('/').Replace('/', Path.DirectorySeparatorChar));
                    if (File.Exists(fullPath))
                        File.Delete(fullPath);
                }
                catch { }
            }

            return (true, "Account deleted successfully");
        }
    }
}
