using BillingManagementSystem.Application.Dtos.Plan;
using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;
using System.Text.Json;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class PlanController : ControllerBase
    {
        private readonly PlanService _planService;
        private readonly UserModuleService _userModuleService;
        private readonly IWebHostEnvironment _env;
        private readonly ApplicationDbContext _db;

        public PlanController(PlanService planService, UserModuleService userModuleService, IWebHostEnvironment env, ApplicationDbContext db)
        {
            _planService = planService;
            _userModuleService = userModuleService;
            _env = env;
            _db = db;
        }

        /// <summary>
        /// Get all plans (filtered by distributor if user is a distributor)
        /// </summary>
        [HttpGet]
        public async Task<ActionResult<IEnumerable<PlanDto>>> GetAll()
        {
            var role = GetUserRole();
            
            if (role == "Distributor")
            {
                var distributorId = GetDistributorId();
                if (distributorId == null)
                    return BadRequest(new { message = "Distributor ID not found in token" });
                
                var plans = await _planService.GetPlansByDistributorIdAsync(distributorId.Value);
                return Ok(plans);
            }
            
            // SuperAdmin and Administrator can see all plans
            var allPlans = await _planService.GetAllPlansAsync();
            return Ok(allPlans);
        }

        /// <summary>
        /// Get plans filtered by the current user's assigned modules.
        /// kitchen_order_ticket module → KOT plans, Retail module → Retail plans.
        /// Response also includes support contact (dealer if referred, otherwise distributor).
        /// </summary>
        [HttpGet("user-module")]
        public async Task<IActionResult> GetByUserModule()
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var storeIdClaim = User.FindFirst("StoreId")?.Value;

            if (string.IsNullOrEmpty(userId))
                return BadRequest(new { message = "User ID not found in token" });

            if (!int.TryParse(storeIdClaim, out var storeId))
                return BadRequest(new { message = "Store ID not found in token" });

            var userModules = await _userModuleService.GetUserModulesAsync(userId, storeId);

            var productTypes = userModules
                .Where(m => m.IsActive)
                .Select(m => MapModuleToProductType(m.ModuleName))
                .Where(pt => pt != null)
                .Distinct()
                .ToList();

            if (!productTypes.Any())
                return Ok(new { plans = new List<PlanDto>(), supportPhone = "7593935000", supportEmail = "360byinterface@gmail.com" });

            var role = GetUserRole();
            var distributorId = role == "Distributor" ? GetDistributorId() : null;

            var allPlans = new List<PlanDto>();
            foreach (var productType in productTypes)
            {
                IEnumerable<PlanDto> plans;
                if (distributorId.HasValue)
                    plans = await _planService.GetPlansByProductTypeAndDistributorIdAsync(productType!, distributorId.Value);
                else
                    plans = await _planService.GetPlansByProductTypeAsync(productType!);

                allPlans.AddRange(plans);
            }

            // Resolve support contact: dealer (if user was referred by dealer) → distributor fallback
            string? supportPhone = null;
            string? supportEmail = null;

            var assignment = await _db.DealerUserAssignments
                .AsNoTracking()
                .Include(a => a.Dealer)
                .FirstOrDefaultAsync(a => a.UserId == userId);

            if (assignment?.Dealer != null)
            {
                // Use dealer's contact directly
                supportPhone = assignment.Dealer.PhoneNumber;
                supportEmail = assignment.Dealer.Email;

                // If dealer has no contact info, fall back to their distributor
                if (string.IsNullOrWhiteSpace(supportPhone) && string.IsNullOrWhiteSpace(supportEmail)
                    && assignment.Dealer.DistributorId.HasValue)
                {
                    var dist = await _db.Distributors
                        .AsNoTracking()
                        .FirstOrDefaultAsync(d => d.Id == assignment.Dealer.DistributorId.Value);
                    supportPhone = dist?.PhoneNumber;
                    supportEmail = dist?.Email;
                }
            }
            else
            {
                // No dealer assignment — look up distributor whose UserId matches (user is a distributor)
                var distributor = await _db.Distributors
                    .AsNoTracking()
                    .FirstOrDefaultAsync(d => d.UserId == userId);
                supportPhone = distributor?.PhoneNumber;
                supportEmail = distributor?.Email;
            }

            // Final fallback: hardcoded support contact
            if (string.IsNullOrWhiteSpace(supportPhone)) supportPhone = "7593935000";
            if (string.IsNullOrWhiteSpace(supportEmail)) supportEmail = "360byinterface@gmail.com";

            return Ok(new { plans = allPlans, supportPhone, supportEmail });
        }

        /// <summary>
        /// Get plan by ID (filtered by distributor if user is a distributor)
        /// </summary>
        [HttpGet("{id}")]
        public async Task<ActionResult<PlanDto>> GetById(int id)
        {
            var role = GetUserRole();
            
            if (role == "Distributor")
            {
                var distributorId = GetDistributorId();
                if (distributorId == null)
                    return BadRequest(new { message = "Distributor ID not found in token" });
                
                var plan = await _planService.GetPlanByIdAndDistributorIdAsync(id, distributorId.Value);
                if (plan == null) 
                    return NotFound(new { message = $"Plan with ID {id} not found" });
                
                return Ok(plan);
            }
            
            // SuperAdmin and Administrator can see any plan
            var planDto = await _planService.GetPlanByIdAsync(id);
            if (planDto == null) 
                return NotFound(new { message = $"Plan with ID {id} not found" });

            return Ok(planDto);
        }

        /// <summary>
        /// Search plans by query (filtered by distributor if user is a distributor)
        /// </summary>
        [HttpGet("search")]
        public async Task<ActionResult<IEnumerable<PlanDto>>> Search([FromQuery] string query)
        {
            var role = GetUserRole();
            
            if (role == "Distributor")
            {
                var distributorId = GetDistributorId();
                if (distributorId == null)
                    return BadRequest(new { message = "Distributor ID not found in token" });
                
                var plans = await _planService.SearchPlansByDistributorIdAsync(query, distributorId.Value);
                return Ok(plans);
            }
            
            // SuperAdmin and Administrator can search all plans
            var allPlans = await _planService.SearchPlansAsync(query);
            return Ok(allPlans);
        }

        /// <summary>
        /// Create a new plan
        /// </summary>
        [HttpPost]
        public async Task<ActionResult<PlanDto>> Create([FromForm] string planName, [FromForm] string description, 
            [FromForm] decimal saleRate, [FromForm] decimal discountRate, [FromForm] int durationInDays,
            [FromForm] string? productType, [FromForm] string? planType,
            [FromForm] List<IFormFile>? images, [FromForm] List<string>? existingImages)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var role = GetUserRole();
            int? distributorId = null;
            
            if (role == "Distributor")
            {
                distributorId = GetDistributorId();
                if (distributorId == null)
                    return BadRequest(new { message = "Distributor ID not found in token" });
            }

            var imageUrls = await SaveUploadedFiles(images);
            
            var dto = new CreatePlanDto
            {
                PlanName = planName,
                Description = description,
                SaleRate = saleRate,
                DiscountRate = discountRate,
                DurationInDays = durationInDays,
                ProductType = productType ?? "Product",
                PlanType = planType ?? "Online",
                Images = imageUrls
            };

            var created = await _planService.CreatePlanAsync(dto, userId, distributorId);

            return CreatedAtAction(nameof(GetById), new { id = created.Id }, created);
        }

        /// <summary>
        /// Update an existing plan (distributors can only update their own plans)
        /// </summary>
        [HttpPut("{id}")]
        public async Task<ActionResult<PlanDto>> Update(int id, [FromForm] string planName, [FromForm] string description, 
            [FromForm] decimal saleRate, [FromForm] decimal discountRate, [FromForm] int durationInDays,
            [FromForm] string? productType, [FromForm] string? planType,
            [FromForm] List<IFormFile>? images, [FromForm] List<string>? existingImages)
        {
            var userId = User.FindFirst(ClaimTypes.NameIdentifier)?.Value;
            var role = GetUserRole();
            int? distributorId = null;
            
            if (role == "Distributor")
            {
                distributorId = GetDistributorId();
                if (distributorId == null)
                    return BadRequest(new { message = "Distributor ID not found in token" });
            }

            // Combine existing image URLs + newly uploaded files
            var imageUrls = new List<string>();
            if (existingImages != null)
                imageUrls.AddRange(existingImages);
            
            var newImageUrls = await SaveUploadedFiles(images);
            imageUrls.AddRange(newImageUrls);

            var dto = new UpdatePlanDto
            {
                PlanName = planName,
                Description = description,
                SaleRate = saleRate,
                DiscountRate = discountRate,
                DurationInDays = durationInDays,
                ProductType = productType ?? "Product",
                PlanType = planType ?? "Online",
                Images = imageUrls
            };
            
            var updated = await _planService.UpdatePlanAsync(id, dto, userId, distributorId);
            
            if (updated == null)
                return NotFound(new { message = $"Plan with ID {id} not found" });

            return Ok(updated);
        }

        /// <summary>
        /// Delete a plan (distributors can only delete their own plans)
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var role = GetUserRole();
            int? distributorId = null;
            
            if (role == "Distributor")
            {
                distributorId = GetDistributorId();
                if (distributorId == null)
                    return BadRequest(new { message = "Distributor ID not found in token" });
            }
            
            var deleted = await _planService.DeletePlanAsync(id, distributorId);
            if (!deleted)
                return NotFound(new { message = $"Plan with ID {id} not found" });

            return NoContent();
        }

        /// <summary>
        /// Get customer support contact (phone and email).
        /// Walks up the referral chain (max 10 levels) to find a Dealer.
        /// Dealer can be resolved by DealerUserAssignment mapping or dealer email match.
        /// If no dealer is found in chain, returns default support contact.
        /// </summary>
        [HttpGet("support-contact")]
        public async Task<IActionResult> GetSupportContact()
        {
            const string defaultPhone = "7593935000";
            const string defaultEmail = "360byinterface@gmail.com";
            const int maxDepth = 10;

            var userId = User.FindFirstValue(ClaimTypes.NameIdentifier);
            if (string.IsNullOrEmpty(userId))
                return Ok(new { supportPhone = defaultPhone, supportEmail = defaultEmail });

            // Traverse current user -> referrer -> referrer's referrer ...
            string currentUserId = userId;
            var visited = new HashSet<string>(StringComparer.Ordinal);

            for (int depth = 0; depth < maxDepth; depth++)
            {
                if (!visited.Add(currentUserId))
                    break; // Protect against accidental cycles in referral data

                var user = await _db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Id == currentUserId);

                if (user?.ReferredByUserId == null)
                    break;

                var referrerId = user.ReferredByUserId;

                // 1) Preferred resolution: referrer has a direct dealer mapping
                var dealerByAssignment = await _db.DealerUserAssignments
                    .AsNoTracking()
                    .Include(a => a.Dealer)
                    .FirstOrDefaultAsync(a => a.UserId == referrerId);

                if (dealerByAssignment?.Dealer != null)
                {
                    return Ok(new
                    {
                        supportPhone = dealerByAssignment.Dealer.PhoneNumber,
                        supportEmail = dealerByAssignment.Dealer.Email
                    });
                }

                // 2) Fallback resolution: referrer is a dealer account (matched by email)
                var referrerUser = await _db.Users
                    .AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Id == referrerId);

                if (!string.IsNullOrWhiteSpace(referrerUser?.Email))
                {
                    var dealerByEmail = await _db.Dealers
                        .AsNoTracking()
                        .FirstOrDefaultAsync(d => d.Email == referrerUser.Email);

                    if (dealerByEmail != null)
                    {
                        return Ok(new
                        {
                            supportPhone = dealerByEmail.PhoneNumber,
                            supportEmail = dealerByEmail.Email
                        });
                    }
                }

                currentUserId = referrerId;
            }

            return Ok(new { supportPhone = defaultPhone, supportEmail = defaultEmail });
        }
        
        private string? GetUserRole()
        {
            return User.FindFirst(ClaimTypes.Role)?.Value;
        }
        
        private int? GetDistributorId()
        {
            var distributorIdClaim = User.FindFirst("DistributorId")?.Value;
            return int.TryParse(distributorIdClaim, out var distributorId) ? distributorId : null;
        }

        private static string? MapModuleToProductType(string moduleName)
        {
            return moduleName?.ToLower() switch
            {
                "kitchen_order_ticket" => "KOT",
                "retail" => "Retail",
                _ => null
            };
        }

        private async Task<List<string>> SaveUploadedFiles(List<IFormFile>? files)
        {
            var urls = new List<string>();
            if (files == null || !files.Any()) return urls;

            var uploadsFolder = Path.Combine(_env.WebRootPath, "uploads", "plans");
            if (!Directory.Exists(uploadsFolder))
                Directory.CreateDirectory(uploadsFolder);

            foreach (var file in files)
            {
                if (file.Length > 0)
                {
                    var uniqueName = $"{Guid.NewGuid()}_{file.FileName}";
                    var filePath = Path.Combine(uploadsFolder, uniqueName);

                    using (var stream = new FileStream(filePath, FileMode.Create))
                    {
                        await file.CopyToAsync(stream);
                    }

                    urls.Add($"/uploads/plans/{uniqueName}");
                }
            }

            return urls;
        }
    }
}
