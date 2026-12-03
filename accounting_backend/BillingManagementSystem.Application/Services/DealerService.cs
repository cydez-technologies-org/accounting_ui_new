using BillingManagementSystem.Application.Dtos.Dealer;
using BillingManagementSystem.Application.Services.Interfaces;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using System.Security.Cryptography;
using System.Text;

namespace BillingManagementSystem.Application.Services
{
    public class DealerService : IDealerService
    {
        private readonly IDealerRepository _repository;
        private readonly IEmailSender _emailSender;
        private readonly UserManager<ApplicationUser> _userManager;
        private readonly RoleManager<IdentityRole> _roleManager;

        public DealerService(IDealerRepository repository, IEmailSender emailSender, 
            UserManager<ApplicationUser> userManager, RoleManager<IdentityRole> roleManager)
        {
            _repository = repository;
            _emailSender = emailSender;
            _userManager = userManager;
            _roleManager = roleManager;
        }

        public async Task<IEnumerable<DealerDto>> GetAllAsync()
        {
            var dealers = await _repository.GetAllAsync();
            var dtos = new List<DealerDto>();
            foreach (var dealer in dealers)
            {
                dtos.Add(await MapToDtoAsync(dealer));
            }
            return dtos;
        }

        public async Task<DealerDto?> GetByIdAsync(int id)
        {
            var dealer = await _repository.GetByIdAsync(id);
            return dealer != null ? await MapToDtoAsync(dealer) : null;
        }

        public async Task<IEnumerable<DealerDto>> GetByDistributorIdAsync(int distributorId)
        {
            var dealers = await _repository.GetByDistributorIdAsync(distributorId);
            var dtos = new List<DealerDto>();
            foreach (var dealer in dealers)
            {
                dtos.Add(await MapToDtoAsync(dealer));
            }
            return dtos;
        }

        public async Task<DealerDto> CreateAsync(CreateDealerDto dto)
        {
            // Check for duplicate email
            if (await _repository.ExistsByEmailAsync(dto.Email))
            {
                throw new InvalidOperationException($"A dealer with email '{dto.Email}' already exists.");
            }

            // Check for duplicate license number (only if provided)
            if (!string.IsNullOrWhiteSpace(dto.LicenseNumber) && 
                await _repository.ExistsByLicenseNumberAsync(dto.LicenseNumber))
            {
                throw new InvalidOperationException($"A dealer with license number '{dto.LicenseNumber}' already exists.");
            }

            // Check if user account already exists
            var existingUser = await _userManager.FindByEmailAsync(dto.Email);
            if (existingUser != null)
            {
                throw new InvalidOperationException($"A user account with email '{dto.Email}' already exists.");
            }

            // Generate a secure password for the dealer
            var generatedPassword = GenerateSecurePassword();

            // Generate invite code using same logic as customer (first 4 letters of name + 2 unique digits)
            var inviteCode = await GenerateInviteCodeAsync(dto.DealerCompanyName);

            // Create ApplicationUser account first
            var user = new ApplicationUser
            {
                UserName = dto.Email,
                Email = dto.Email,
                PhoneNumber = dto.PhoneNumber,
                FullName = dto.DealerCompanyName,
                InviteCode = inviteCode,
                EmailConfirmed = true // Auto-confirm dealer emails
            };

            var userResult = await _userManager.CreateAsync(user, generatedPassword);
            if (!userResult.Succeeded)
            {
                var errors = string.Join(", ", userResult.Errors.Select(e => e.Description));
                throw new InvalidOperationException($"Failed to create user account: {errors}");
            }

            // Ensure Dealer role exists
            if (!await _roleManager.RoleExistsAsync("Dealer"))
            {
                await _roleManager.CreateAsync(new IdentityRole("Dealer"));
            }

            // Assign Dealer role to user
            await _userManager.AddToRoleAsync(user, "Dealer");

            // Create dealer record
            var dealer = new Dealer
            {
                DealerCompanyName = dto.DealerCompanyName,
                DealerAddress = dto.DealerAddress,
                Email = dto.Email,
                PhoneNumber = dto.PhoneNumber,
                Region = dto.Region,
                LicenseNumber = dto.LicenseNumber,
                Status = dto.Status,
                BillexLicenses = dto.BillexLicenses,
                DistributorId = dto.DistributorId
            };

            try
            {
                await _repository.AddAsync(dealer);
                
                // Send welcome email with login credentials
                await SendDealerWelcomeEmail(dealer, generatedPassword);
                
                Console.WriteLine($"✅ Dealer created successfully: {dealer.Email} with user account ID: {user.Id}");
                
                var result = MapToDtoSync(dealer);
                result.InviteCode = inviteCode;
                return result;
            }
            catch (Exception ex)
            {
                // If dealer creation fails, rollback user account
                await _userManager.DeleteAsync(user);
                Console.WriteLine($"❌ Dealer creation failed, rolled back user account: {ex.Message}");
                throw;
            }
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

                var exists = await _userManager.Users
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

        private string GenerateSecurePassword(int length = 12)
        {
            const string chars = "ABCDEFGHIJKLMNOPQRSTUVWXYZabcdefghijklmnopqrstuvwxyz0123456789@#$%";
            var random = new Random();
            return new string(Enumerable.Repeat(chars, length)
                .Select(s => s[random.Next(s.Length)]).ToArray());
        }

        private async Task SendDealerWelcomeEmail(Dealer dealer, string password)
        {
            try
            {
                var subject = "Welcome to Billing Management System - Your Login Credentials";
                
                var htmlBody = $@"
                    <!DOCTYPE html>
                    <html>
                    <head>
                        <style>
                            .container {{ max-width: 600px; margin: 0 auto; font-family: Arial, sans-serif; }}
                            .header {{ background-color: #007bff; color: white; padding: 20px; text-align: center; }}
                            .content {{ padding: 20px; background-color: #f9f9f9; }}
                            .credentials {{ background-color: #e9ecef; padding: 15px; border-radius: 5px; margin: 20px 0; }}
                            .footer {{ background-color: #6c757d; color: white; padding: 10px; text-align: center; }}
                        </style>
                    </head>
                    <body>
                        <div class='container'>
                            <div class='header'>
                                <h1>Welcome to Billing Management System</h1>
                            </div>
                            <div class='content'>
                                <h2>Dear {dealer.DealerCompanyName},</h2>
                                <p>Congratulations! Your dealer account has been successfully created in our Billing Management System.</p>
                                
                                <div class='credentials'>
                                    <h3>Your Login Credentials</h3>
                                    <p><strong>Phone Number (Login ID):</strong> {dealer.PhoneNumber}</p>
                                    <p><strong>Password:</strong> {password}</p>
                                    <p><strong>Dealer ID:</strong> {dealer.DealerId}</p>
                                </div>

                                <p><strong>Important Security Notice:</strong></p>
                                <ul>
                                    <li>Please change your password after your first login</li>
                                    <li>Never share your credentials with unauthorized persons</li>
                                    <li>Contact support if you suspect any unauthorized access</li>
                                </ul>

                                <p>You can now log in to your dealer portal and start managing your business operations.</p>
                                <p>If you have any questions or need assistance, please contact our support team.</p>

                                <p>Best regards,<br>
                                Billing Management System Team</p>
                            </div>
                            <div class='footer'>
                                <p>© 2026 Billing Management System. All rights reserved.</p>
                            </div>
                        </div>
                    </body>
                    </html>";

                var emailSent = await _emailSender.SendEmailAsync(dealer.Email, subject, htmlBody);
                
                if (emailSent)
                {
                    Console.WriteLine($"✅ Welcome email sent successfully to {dealer.Email}");
                }
                else
                {
                    Console.WriteLine($"⚠️ Failed to send welcome email to {dealer.Email}");
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"❌ Error sending welcome email to {dealer.Email}: {ex.Message}");
                // Don't throw exception here - dealer creation should still succeed even if email fails
            }
        }

        public async Task<DealerDto> UpdateAsync(int id, UpdateDealerDto dto)
        {
            var dealer = await _repository.GetByIdAsync(id);
            if (dealer == null)
            {
                throw new KeyNotFoundException($"Dealer with ID {id} not found.");
            }

            dealer.DealerCompanyName = dto.DealerCompanyName;
            dealer.DealerAddress = dto.DealerAddress;
            dealer.Email = dto.Email;
            dealer.PhoneNumber = dto.PhoneNumber;
            dealer.Region = dto.Region;
            dealer.LicenseNumber = dto.LicenseNumber;
            dealer.Status = dto.Status;
            dealer.DistributorId = dto.DistributorId;

            await _repository.UpdateAsync(dealer);
            return await MapToDtoAsync(dealer);
        }

        public async Task DeleteAsync(int id)
        {
            var dealer = await _repository.GetByIdAsync(id);
            if (dealer == null)
            {
                throw new KeyNotFoundException($"Dealer with ID {id} not found.");
            }

            await _repository.DeleteAsync(id);
        }

        private async Task<DealerDto> MapToDtoAsync(Dealer dealer)
        {
            var user = await _userManager.FindByEmailAsync(dealer.Email);
            return new DealerDto
            {
                Id = dealer.Id,
                DealerId = dealer.DealerId,
                DealerCompanyName = dealer.DealerCompanyName,
                DealerAddress = dealer.DealerAddress,
                Email = dealer.Email,
                PhoneNumber = dealer.PhoneNumber,
                Region = dealer.Region,
                LicenseNumber = dealer.LicenseNumber,
                Status = dealer.Status,
                BillexLicenses = dealer.BillexLicenses,
                InviteCode = user?.InviteCode,
                DistributorId = dealer.DistributorId,
                CreatedAt = dealer.CreatedAt,
                UpdatedAt = dealer.UpdatedAt
            };
        }

        private static DealerDto MapToDtoSync(Dealer dealer)
        {
            return new DealerDto
            {
                Id = dealer.Id,
                DealerId = dealer.DealerId,
                DealerCompanyName = dealer.DealerCompanyName,
                DealerAddress = dealer.DealerAddress,
                Email = dealer.Email,
                PhoneNumber = dealer.PhoneNumber,
                Region = dealer.Region,
                LicenseNumber = dealer.LicenseNumber,
                Status = dealer.Status,
                BillexLicenses = dealer.BillexLicenses,
                DistributorId = dealer.DistributorId,
                CreatedAt = dealer.CreatedAt,
                UpdatedAt = dealer.UpdatedAt
            };
        }
    }
}