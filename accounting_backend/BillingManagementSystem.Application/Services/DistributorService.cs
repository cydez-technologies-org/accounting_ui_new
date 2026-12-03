using BillingManagementSystem.Application.Dtos.Distributor;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public class DistributorService : IDistributorService
    {
        private readonly ApplicationDbContext _context;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;
        private readonly IEmailSender _emailSender;
        private readonly IWebHostEnvironment _env;

        public DistributorService(
            ApplicationDbContext context,
            UserManager<ApplicationUser> userManager,
            RoleManager<IdentityRole> roleManager,
            IEmailSender emailSender,
            IWebHostEnvironment env)
        {
            _context = context;
            _userManager = userManager;
            _roleManager = roleManager;
            _emailSender = emailSender;
            _env = env;
        }

        public async Task<IEnumerable<DistributorDto>> GetAllDistributorsAsync()
        {
            var distributors = await _context.Distributors
                .Include(d => d.User)
                .OrderByDescending(d => d.CreatedDate)
                .ToListAsync();

            // Get dealer counts per distributor
            var dealerCounts = await _context.Dealers
                .Where(d => d.DistributorId.HasValue)
                .GroupBy(d => d.DistributorId!.Value)
                .Select(g => new { DistributorId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.DistributorId, x => x.Count);

            // Get customer counts per distributor (customers assigned to dealers under each distributor)
            var customerCounts = await _context.DealerUserAssignments
                .Join(_context.Dealers.Where(d => d.DistributorId.HasValue),
                    dua => dua.DealerId,
                    dealer => dealer.Id,
                    (dua, dealer) => new { dealer.DistributorId })
                .GroupBy(x => x.DistributorId!.Value)
                .Select(g => new { DistributorId = g.Key, Count = g.Count() })
                .ToDictionaryAsync(x => x.DistributorId, x => x.Count);

            return distributors.Select(d => new DistributorDto
            {
                Id = d.Id,
                CompanyName = d.CompanyName,
                Address = d.Address,
                Email = d.Email,
                PhoneNumber = d.PhoneNumber,
                Location = d.Location,
                ContactPersonName = d.ContactPersonName,
                ContactPersonEmail = d.ContactPersonEmail,
                ContactPersonPhone = d.ContactPersonPhone,
                BusinessType = d.BusinessType,
                GSTIN = d.GSTIN,
                Domain = d.Domain,
                LogoUrl = d.LogoUrl,
                CreatedDate = d.CreatedDate,
                UpdatedDate = d.UpdatedDate,
                DealerCount = dealerCounts.GetValueOrDefault(d.Id, 0),
                CustomerCount = customerCounts.GetValueOrDefault(d.Id, 0)
            });
        }

        public async Task<DistributorDto?> GetDistributorByIdAsync(int id)
        {
            var distributor = await _context.Distributors
                .Include(d => d.User)
                .FirstOrDefaultAsync(d => d.Id == id);
                
            if (distributor == null) return null;

            return new DistributorDto
            {
                Id = distributor.Id,
                CompanyName = distributor.CompanyName,
                Address = distributor.Address,
                Email = distributor.Email,
                PhoneNumber = distributor.PhoneNumber,
                Location = distributor.Location,
                ContactPersonName = distributor.ContactPersonName,
                ContactPersonEmail = distributor.ContactPersonEmail,
                ContactPersonPhone = distributor.ContactPersonPhone,
                BusinessType = distributor.BusinessType,
                GSTIN = distributor.GSTIN,
                Domain = distributor.Domain,
                LogoUrl = distributor.LogoUrl,
                CreatedDate = distributor.CreatedDate,
                UpdatedDate = distributor.UpdatedDate
            };
        }

        public async Task<(bool Succeeded, string Message, int? DistributorId)> CreateDistributorAsync(CreateDistributorDto dto)
        {
            // Auto-generate admin credentials
            var adminEmail = GenerateAdminEmail(dto.CompanyName);
            var adminPassword = GenerateSecurePassword();
            var adminFullName = $"{dto.ContactPersonName ?? dto.CompanyName}";

            // Check if email already exists
            var existingUser = await _userManager.FindByEmailAsync(adminEmail);
            if (existingUser != null)
            {
                return (false, "Distributor email already exists. Please contact support.", null);
            }

            // Create distributor user
            var distributorUser = new ApplicationUser
            {
                UserName = adminEmail,
                Email = adminEmail,
                EmailConfirmed = true,
                PhoneNumber = dto.ContactPersonPhone ?? dto.PhoneNumber,
                FullName = adminFullName
            };

            var result = await _userManager.CreateAsync(distributorUser, adminPassword);
            if (!result.Succeeded)
            {
                var errors = string.Join(", ", result.Errors.Select(e => e.Description));
                return (false, $"Failed to create distributor user: {errors}", null);
            }

            // Ensure Distributor role exists
            if (!await _roleManager.RoleExistsAsync("Distributor"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Distributor"));
            }

            // Assign Distributor role
            await _userManager.AddToRoleAsync(distributorUser, "Distributor");

            // Create distributor record
            var distributor = new Distributor
            {
                UserId = distributorUser.Id,
                CompanyName = dto.CompanyName,
                Address = dto.Address,
                Email = dto.Email,
                PhoneNumber = dto.PhoneNumber,
                Location = dto.Location,
                ContactPersonName = dto.ContactPersonName,
                ContactPersonEmail = dto.ContactPersonEmail,
                ContactPersonPhone = dto.ContactPersonPhone,
                BusinessType = dto.BusinessType,
                GSTIN = dto.GSTIN,
                Domain = dto.Domain?.Trim().ToLowerInvariant(),
                CreatedDate = DateTimeHelper.IndianNow,
                UpdatedDate = DateTimeHelper.IndianNow
            };

            // Save logo if provided
            if (dto.Logo != null && dto.Logo.Length > 0)
            {
                distributor.LogoUrl = await SaveLogoAsync(dto.Logo);
            }

            _context.Distributors.Add(distributor);
            await _context.SaveChangesAsync();

            // Send welcome email with login credentials to the distributor's email
            var recipientEmail = dto.Email; // Send to the Email field from the form
            var loginPhone = dto.ContactPersonPhone ?? dto.PhoneNumber;
            await SendWelcomeEmailAsync(dto.CompanyName, recipientEmail, adminEmail, adminPassword, adminFullName, loginPhone);

            return (true, "Distributor created successfully. Login credentials sent to email.", distributor.Id);
        }

        private string GenerateAdminEmail(string companyName)
        {
            // Remove special characters and spaces, convert to lowercase
            var cleanName = new string(companyName.Where(c => char.IsLetterOrDigit(c) || c == ' ').ToArray())
                .Replace(" ", "").ToLower();
            return $"admin@{cleanName}.com";
        }

        private async Task<string> SaveLogoAsync(Microsoft.AspNetCore.Http.IFormFile logo)
        {
            var uploadsDir = Path.Combine(_env.WebRootPath, "uploads", "logos");
            Directory.CreateDirectory(uploadsDir);

            var ext = Path.GetExtension(logo.FileName).ToLowerInvariant();
            var fileName = $"{Guid.NewGuid()}{ext}";
            var filePath = Path.Combine(uploadsDir, fileName);

            using (var stream = new FileStream(filePath, FileMode.Create))
            {
                await logo.CopyToAsync(stream);
            }

            return $"/uploads/logos/{fileName}";
        }

        private string GenerateSecurePassword()
        {
            // Generate a secure random password: 12 characters with uppercase, lowercase, numbers, and special chars
            const string upperChars = "ABCDEFGHIJKLMNOPQRSTUVWXYZ";
            const string lowerChars = "abcdefghijklmnopqrstuvwxyz";
            const string numberChars = "0123456789";
            const string specialChars = "@#$%";
            
            var random = new Random();
            var password = new List<char>();
            
            // Ensure at least one of each type
            password.Add(upperChars[random.Next(upperChars.Length)]);
            password.Add(lowerChars[random.Next(lowerChars.Length)]);
            password.Add(numberChars[random.Next(numberChars.Length)]);
            password.Add(specialChars[random.Next(specialChars.Length)]);
            
            // Fill the rest randomly to reach 12 characters
            string allChars = upperChars + lowerChars + numberChars + specialChars;
            for (int i = 4; i < 12; i++)
            {
                password.Add(allChars[random.Next(allChars.Length)]);
            }
            
            // Shuffle the password
            return new string(password.OrderBy(x => random.Next()).ToArray());
        }

        private async Task SendWelcomeEmailAsync(string companyName, string companyEmail, string adminEmail, string adminPassword, string adminName, string loginPhone)
        {
            var subject = $"Welcome to Billing Management System - {companyName}";
            
            var body = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
    <style>
        * {{ margin: 0; padding: 0; box-sizing: border-box; }}
        body {{ font-family: 'Segoe UI', Tahoma, Geneva, Verdana, sans-serif; line-height: 1.6; color: #333; background: #f4f7fa; padding: 20px; }}
        .email-wrapper {{ max-width: 650px; margin: 0 auto; background: white; box-shadow: 0 4px 12px rgba(0,0,0,0.15); border-radius: 12px; overflow: hidden; }}
        .header {{ background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); color: white; padding: 40px 30px; text-align: center; }}
        .header h1 {{ font-size: 28px; margin: 0; font-weight: 600; letter-spacing: 0.5px; }}
        .header .tagline {{ font-size: 14px; opacity: 0.95; margin-top: 8px; }}
        .content {{ padding: 40px 30px; }}
        .welcome-text {{ font-size: 16px; margin-bottom: 25px; color: #555; }}
        .company-name {{ color: #667eea; font-weight: 700; }}
        .credentials-box {{ background: linear-gradient(135deg, #f5f7fa 0%, #c3cfe2 100%); border-radius: 10px; padding: 25px; margin: 25px 0; box-shadow: 0 2px 8px rgba(0,0,0,0.08); }}
        .credentials-box h3 {{ margin: 0 0 20px 0; color: #333; font-size: 20px; display: flex; align-items: center; gap: 10px; }}
        .credentials-box h3::before {{ content: '🔐'; font-size: 24px; }}
        .credential-row {{ display: flex; align-items: center; margin: 15px 0; padding: 12px; background: white; border-radius: 6px; }}
        .credential-label {{ font-weight: 600; color: #555; min-width: 100px; font-size: 14px; }}
        .credential-value {{ color: #667eea; font-family: 'Courier New', monospace; font-weight: 700; font-size: 15px; background: #f0f4ff; padding: 8px 15px; border-radius: 5px; flex: 1; }}
        .alert-box {{ background: #fff9e6; border-left: 4px solid #ffc107; padding: 20px; margin: 25px 0; border-radius: 8px; }}
        .alert-box strong {{ color: #d97706; display: flex; align-items: center; gap: 8px; margin-bottom: 10px; font-size: 16px; }}
        .alert-box ul {{ margin: 10px 0 0 20px; color: #666; }}
        .alert-box li {{ margin: 8px 0; }}
        .cta-button {{ display: inline-block; background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); color: white !important; padding: 15px 40px; text-decoration: none; border-radius: 25px; margin: 30px 0; font-weight: 600; font-size: 16px; box-shadow: 0 4px 12px rgba(102, 126, 234, 0.4); transition: all 0.3s; }}
        .cta-button:hover {{ transform: translateY(-2px); box-shadow: 0 6px 16px rgba(102, 126, 234, 0.5); }}
        .features-list {{ background: #f8fafb; padding: 25px; border-radius: 10px; margin: 25px 0; }}
        .features-list h3 {{ color: #333; margin-bottom: 15px; font-size: 18px; }}
        .features-list ul {{ list-style: none; padding: 0; }}
        .features-list li {{ padding: 10px 0; color: #555; display: flex; align-items: center; gap: 10px; }}
        .features-list li::before {{ content: '✨'; font-size: 18px; }}
        .footer {{ background: #2d3748; color: #a0aec0; text-align: center; padding: 30px; }}
        .footer-logo {{ font-size: 20px; font-weight: 700; color: white; margin-bottom: 10px; }}
        .footer p {{ margin: 5px 0; font-size: 13px; }}
        .divider {{ height: 1px; background: linear-gradient(90deg, transparent, #e2e8f0, transparent); margin: 25px 0; }}
    </style>
</head>
<body>
    <div class='email-wrapper'>
        <div class='header'>
            <h1>Welcome to Billing Management System</h1>
            <div class='tagline'>Powered by Cydez Technologies</div>
        </div>
        
        <div class='content'>
            <div class='welcome-text'>
                <p>Dear <strong>{adminName}</strong>,</p>
                <p style='margin-top: 15px;'>Congratulations! Your company <span class='company-name'>{companyName}</span> has been successfully onboarded to our comprehensive Billing Management System.</p>
            </div>
            
            <div class='credentials-box'>
                <h3>Your Login Credentials</h3>
                <div class='credential-row'>
                    <span class='credential-label'>Phone Number (Login ID)</span>
                    <span class='credential-value'>{loginPhone}</span>
                </div>
                <div class='credential-row'>
                    <span class='credential-label'>Password</span>
                    <span class='credential-value'>{adminPassword}</span>
                </div>
                <div class='credential-row'>
                    <span class='credential-label'>Access Level</span>
                    <span class='credential-value'>Distributor</span>
                </div>
            </div>
            
            <div class='alert-box'>
                <strong>⚠️ Important Security Guidelines</strong>
                <ul>
                    <li>Change your password immediately after first login</li>
                    <li>Never share your credentials with unauthorized personnel</li>
                    <li>Enable two-factor authentication in account settings</li>
                    <li>Use a strong password with minimum 12 characters</li>
                </ul>
            </div>
            
            <div style='text-align: center;'>
                <a href='http://localhost:4200/auth/login' class='cta-button'>Access Your Dashboard →</a>
            </div>
            
            <div class='divider'></div>
            
            <div class='features-list'>
                <h3>Your System Capabilities</h3>
                <ul>
                    <li>Complete inventory and stock management</li>
                    <li>Sales invoicing with multiple payment methods</li>
                    <li>Purchase order and vendor management</li>
                    <li>Real-time analytics and comprehensive reports</li>
                    <li>Multi-user access with role-based permissions</li>
                    <li>Multi-branch operations and management</li>
                    <li>GST-compliant billing and tax reports</li>
                    <li>Cloud backup and data security</li>
                </ul>
            </div>
            
            <div style='margin-top: 30px; padding: 20px; background: #f8fafb; border-radius: 8px; text-align: center;'>
                <p style='color: #555; margin-bottom: 10px;'>Need assistance? Our support team is here to help!</p>
                <p style='color: #667eea; font-weight: 600;'>📧 support@cydeztechnologies.com | 📞 +91-XXXXXXXXXX</p>
            </div>
        </div>
        
        <div class='footer'>
            <div class='footer-logo'>CYDEZ TECHNOLOGIES</div>
            <p>Your Trusted Technology Partner</p>
            <p style='margin-top: 15px;'>© 2026 Cydez Technologies. All rights reserved.</p>
            <p>This is an automated email. Please do not reply to this message.</p>
        </div>
    </div>
</body>
</html>";

            try
            {
                await _emailSender.SendEmailAsync(companyEmail, subject, body);
                Console.WriteLine($"✓ Welcome email sent successfully to: {companyEmail}");
            }
            catch (Exception ex)
            {
                // Log the detailed error but don't fail the distributor creation
                Console.WriteLine($"✗ FAILED to send welcome email to {companyEmail}");
                Console.WriteLine($"   Error: {ex.Message}");
                Console.WriteLine($"   Stack Trace: {ex.StackTrace}");
            }
        }

        public async Task<(bool Succeeded, string Message)> UpdateDistributorAsync(int id, UpdateDistributorDto dto)
        {
            var distributor = await _context.Distributors.FindAsync(id);
            if (distributor == null)
            {
                return (false, "Distributor not found");
            }

            distributor.CompanyName = dto.CompanyName;
            distributor.Address = dto.Address;
            distributor.Email = dto.Email;
            distributor.PhoneNumber = dto.PhoneNumber;
            distributor.Location = dto.Location;
            distributor.ContactPersonName = dto.ContactPersonName;
            distributor.ContactPersonEmail = dto.ContactPersonEmail;
            distributor.ContactPersonPhone = dto.ContactPersonPhone;
            distributor.BusinessType = dto.BusinessType;
            distributor.GSTIN = dto.GSTIN;
            distributor.Domain = dto.Domain?.Trim().ToLowerInvariant();
            distributor.UpdatedDate = DateTimeHelper.IndianNow;

            // Save logo if provided
            if (dto.Logo != null && dto.Logo.Length > 0)
            {
                distributor.LogoUrl = await SaveLogoAsync(dto.Logo);
            }

            await _context.SaveChangesAsync();

            return (true, "Distributor updated successfully");
        }

        public async Task<(bool Succeeded, string Message)> DeleteDistributorAsync(int id)
        {
            var distributor = await _context.Distributors.FindAsync(id);
            if (distributor == null)
            {
                return (false, "Distributor not found");
            }

            // Delete the associated user
            var distributorUser = await _userManager.FindByIdAsync(distributor.UserId);
            if (distributorUser != null)
            {
                await _userManager.DeleteAsync(distributorUser);
            }

            _context.Distributors.Remove(distributor);
            await _context.SaveChangesAsync();

            return (true, "Distributor deleted successfully");
        }

        public async Task<(bool Succeeded, string Message)> ResetDistributorPasswordAsync(string email, string newPassword)
        {
            var user = await _userManager.FindByEmailAsync(email);
            if (user == null)
            {
                return (false, "User not found");
            }

            // Check if user is a distributor or administrator (for backward compatibility)
            var isDistributor = await _userManager.IsInRoleAsync(user, "Distributor");
            var isAdministrator = await _userManager.IsInRoleAsync(user, "Administrator");
            
            if (!isDistributor && !isAdministrator)
            {
                return (false, "User is not authorized to reset password");
            }

            // Use provided password
            var token = await _userManager.GeneratePasswordResetTokenAsync(user);
            var result = await _userManager.ResetPasswordAsync(user, token, newPassword);

            if (!result.Succeeded)
            {
                return (false, "Failed to reset password");
            }

            // Send email with new password
            await SendPasswordResetEmailAsync(user.Email!, user.FullName ?? "User", newPassword);

            return (true, "Password reset successfully. New credentials have been sent to your email.");
        }

        private async Task SendPasswordResetEmailAsync(string email, string fullName, string newPassword)
        {
            var subject = "🔐 Your Password Has Been Reset - Cydez Technologies";
            
            var body = $@"
<!DOCTYPE html>
<html>
<head>
    <meta charset='UTF-8'>
    <meta name='viewport' content='width=device-width, initial-scale=1.0'>
</head>
<body style='margin: 0; padding: 0; font-family: Arial, sans-serif; background: linear-gradient(135deg, #667eea 0%, #764ba2 100%);'>
    <div style='max-width: 600px; margin: 40px auto; background: white; border-radius: 16px; overflow: hidden; box-shadow: 0 8px 32px rgba(0,0,0,0.2);'>
        <div style='background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); padding: 40px 30px; text-align: center;'>
            <h1 style='color: white; margin: 0; font-size: 32px; font-weight: 700; text-shadow: 0 2px 4px rgba(0,0,0,0.2);'>
                🔐 Password Reset
            </h1>
            <p style='color: rgba(255,255,255,0.95); margin: 10px 0 0 0; font-size: 16px;'>
                Your password has been successfully reset
            </p>
        </div>
        
        <div style='padding: 40px 30px;'>
            <p style='color: #333; font-size: 16px; line-height: 1.6;'>Hello <strong>{fullName}</strong>,</p>
            
            <p style='color: #555; font-size: 15px; line-height: 1.6; margin-top: 20px;'>
                Your password has been reset as per your request. Please find your new login credentials below:
            </p>
            
            <div style='background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); border-radius: 12px; padding: 30px; margin: 30px 0; box-shadow: 0 4px 16px rgba(102, 126, 234, 0.3);'>
                <div style='display: flex; justify-content: space-between; padding: 15px 0; border-bottom: 1px solid rgba(255,255,255,0.3);'>
                    <span style='color: rgba(255,255,255,0.9); font-weight: 600;'>Username</span>
                    <span style='color: white; font-weight: 700; font-family: monospace;'>{email}</span>
                </div>
                <div style='display: flex; justify-content: space-between; padding: 15px 0;'>
                    <span style='color: rgba(255,255,255,0.9); font-weight: 600;'>New Password</span>
                    <span style='color: white; font-weight: 700; font-family: monospace; background: rgba(255,255,255,0.2); padding: 8px 16px; border-radius: 6px;'>{newPassword}</span>
                </div>
            </div>
            
            <div style='background: #fff3cd; border-left: 4px solid #ffc107; padding: 20px; border-radius: 8px; margin: 25px 0;'>
                <p style='color: #856404; margin: 0; font-weight: 600;'>⚠️ Security Reminder</p>
                <ul style='color: #856404; margin: 10px 0 0 0; padding-left: 20px;'>
                    <li>Change this temporary password after logging in</li>
                    <li>Never share your password with anyone</li>
                    <li>Use a strong, unique password</li>
                    <li>Enable two-factor authentication for added security</li>
                </ul>
            </div>
            
            <div style='text-align: center; margin: 30px 0;'>
                <a href='http://localhost:4200/auth/login' style='display: inline-block; background: linear-gradient(135deg, #667eea 0%, #764ba2 100%); color: white; text-decoration: none; padding: 15px 40px; border-radius: 8px; font-weight: 600; font-size: 16px; box-shadow: 0 4px 12px rgba(102, 126, 234, 0.4);'>
                    Login to Your Account →
                </a>
            </div>
            
            <div style='margin-top: 30px; padding: 20px; background: #f8fafb; border-radius: 8px; text-align: center;'>
                <p style='color: #555; margin-bottom: 10px;'>If you didn't request this password reset, please contact us immediately!</p>
                <p style='color: #667eea; font-weight: 600;'>📧 support@cydeztechnologies.com | 📞 +91-XXXXXXXXXX</p>
            </div>
        </div>
        
        <div style='background: #2d3748; padding: 30px; text-align: center; color: rgba(255,255,255,0.7);'>
            <div style='font-size: 20px; font-weight: 700; color: white; margin-bottom: 10px;'>CYDEZ TECHNOLOGIES</div>
            <p style='margin: 5px 0;'>Your Trusted Technology Partner</p>
            <p style='margin-top: 15px;'>© 2026 Cydez Technologies. All rights reserved.</p>
            <p style='font-size: 12px; margin-top: 10px;'>This is an automated email. Please do not reply to this message.</p>
        </div>
    </div>
</body>
</html>";

            try
            {
                await _emailSender.SendEmailAsync(email, subject, body);
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Failed to send password reset email: {ex.Message}");
            }
        }
    }
}
