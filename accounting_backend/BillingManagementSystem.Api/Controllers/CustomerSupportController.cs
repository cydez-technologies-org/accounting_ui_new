using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize]
    public class CustomerSupportController : ControllerBase
    {
        private static readonly string[] AllowedStatuses = { "Open", "Processing", "Closed" };

        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public CustomerSupportController(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        // GET: api/CustomerSupport?page=1&pageSize=20&search=&status=Open|Processing|Closed
        [HttpGet]
        public async Task<ActionResult> GetAll(
            [FromQuery] int page = 1,
            [FromQuery] int pageSize = 20,
            [FromQuery] string? search = null,
            [FromQuery] string? status = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            if (page < 1) page = 1;
            if (pageSize < 1) pageSize = 20;
            if (pageSize > 100) pageSize = 100;

            var query = _context.CustomerSupports.Where(s => s.StoreId == storeId);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(s =>
                    s.ComplaintCode.Contains(term) ||
                    s.Issue.Contains(term) ||
                    (s.AlternativeNumber != null && s.AlternativeNumber.Contains(term)) ||
                    (s.Customer != null && s.Customer.Name.Contains(term)) ||
                    (s.Customer != null && s.Customer.MobileNumber != null && s.Customer.MobileNumber.Contains(term)));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                var normalized = NormalizeStatus(status);
                if (normalized == null)
                    return BadRequest(new { message = "Status must be one of: Open, Processing, Closed" });
                query = query.Where(s => s.Status == normalized);
            }

            var totalCount = await query.CountAsync();

            var tickets = await query
                .Include(s => s.Customer)
                .Include(s => s.Assets)
                    .ThenInclude(a => a.CustomerAsset)
                .OrderByDescending(s => s.Id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var listNameMap = await BuildAssetNameMapAsync(tickets);

            return Ok(new
            {
                data = tickets.Select(t => ToResponse(t, listNameMap)).ToList(),
                page,
                pageSize,
                totalCount,
                totalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            });
        }

        // GET: api/CustomerSupport/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult> GetById(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var ticket = await _context.CustomerSupports
                .Include(s => s.Customer)
                .Include(s => s.Assets)
                    .ThenInclude(a => a.CustomerAsset)
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.Id == id);

            if (ticket == null)
                return NotFound(new { message = "Support ticket not found" });

            var byIdNameMap = await BuildAssetNameMapAsync(new[] { ticket });
            return Ok(ToResponse(ticket, byIdNameMap));
        }

        // GET: api/CustomerSupport/customer/5
        [HttpGet("customer/{customerId:int}")]
        public async Task<ActionResult> GetByCustomer(int customerId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == customerId && c.StoreId == storeId);
            if (customer == null)
                return NotFound(new { message = "Customer not found" });

            var tickets = await _context.CustomerSupports
                .Include(s => s.Customer)
                .Include(s => s.Assets)
                    .ThenInclude(a => a.CustomerAsset)
                .Where(s => s.StoreId == storeId && s.CustomerId == customerId)
                .OrderByDescending(s => s.Id)
                .ToListAsync();

            var byCustomerNameMap = await BuildAssetNameMapAsync(tickets);

            return Ok(new
            {
                customerId = customer.Id,
                customerName = customer.Name,
                tickets = tickets.Select(t => ToResponse(t, byCustomerNameMap)).ToList()
            });
        }

        // POST: api/CustomerSupport
        [HttpPost]
        public async Task<ActionResult> Create([FromBody] CreateCustomerSupportDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            if (string.IsNullOrWhiteSpace(dto.Issue))
                return BadRequest(new { message = "Issue is required" });

            var status = NormalizeStatus(dto.Status) ?? "Open";

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == dto.CustomerId && c.StoreId == storeId);
            if (customer == null)
                return NotFound(new { message = "Customer not found" });

            var assetIds = (dto.AssetIds ?? new List<int>()).Distinct().ToList();
            if (assetIds.Count > 0)
            {
                var validAssetIds = await _context.CustomerAssets
                    .Where(a => a.StoreId == storeId && a.CustomerId == dto.CustomerId && assetIds.Contains(a.Id))
                    .Select(a => a.Id)
                    .ToListAsync();
                var missingAsset = assetIds.FirstOrDefault(a => !validAssetIds.Contains(a));
                if (missingAsset != 0)
                    return BadRequest(new { message = $"Asset with id {missingAsset} not found for this customer" });
            }

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var ticket = new CustomerSupport
            {
                StoreId = storeId.Value,
                BranchId = _tenantService.GetCurrentBranchId(),
                CustomerId = dto.CustomerId,
                ComplaintCode = await GenerateComplaintCodeAsync(storeId.Value),
                Issue = dto.Issue.Trim(),
                Solution = string.IsNullOrWhiteSpace(dto.Solution) ? null : dto.Solution.Trim(),
                Status = status,
                ServiceMode = string.IsNullOrWhiteSpace(dto.ServiceMode) ? null : dto.ServiceMode.Trim(),
                AlternativeNumber = string.IsNullOrWhiteSpace(dto.AlternativeNumber) ? null : dto.AlternativeNumber.Trim(),
                Payment = dto.Payment,
                PaymentMethod = string.IsNullOrWhiteSpace(dto.PaymentMethod) ? null : dto.PaymentMethod.Trim(),
                CreatedAt = now,
                UpdatedAt = now,
                Assets = assetIds.Select(a => new CustomerSupportAsset { CustomerAssetId = a }).ToList()
            };

            _context.CustomerSupports.Add(ticket);
            await _context.SaveChangesAsync();

            var created = await _context.CustomerSupports
                .Include(s => s.Customer)
                .Include(s => s.Assets)
                    .ThenInclude(a => a.CustomerAsset)
                .FirstAsync(s => s.Id == ticket.Id);

            var createdNameMap = await BuildAssetNameMapAsync(new[] { created });
            return Ok(new { message = "Support ticket created successfully", data = ToResponse(created, createdNameMap) });
        }

        // PUT: api/CustomerSupport/5
        [HttpPut("{id:int}")]
        public async Task<ActionResult> Update(int id, [FromBody] UpdateCustomerSupportDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            if (string.IsNullOrWhiteSpace(dto.Issue))
                return BadRequest(new { message = "Issue is required" });

            var status = NormalizeStatus(dto.Status);
            if (status == null)
                return BadRequest(new { message = "Status must be one of: Open, Processing, Closed" });

            var ticket = await _context.CustomerSupports
                .Include(s => s.Assets)
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.Id == id);
            if (ticket == null)
                return NotFound(new { message = "Support ticket not found" });

            var assetIds = (dto.AssetIds ?? new List<int>()).Distinct().ToList();
            if (assetIds.Count > 0)
            {
                var validAssetIds = await _context.CustomerAssets
                    .Where(a => a.StoreId == storeId && a.CustomerId == ticket.CustomerId && assetIds.Contains(a.Id))
                    .Select(a => a.Id)
                    .ToListAsync();
                var missingAsset = assetIds.FirstOrDefault(a => !validAssetIds.Contains(a));
                if (missingAsset != 0)
                    return BadRequest(new { message = $"Asset with id {missingAsset} not found for this customer" });
            }

            ticket.Issue = dto.Issue.Trim();
            ticket.Solution = string.IsNullOrWhiteSpace(dto.Solution) ? null : dto.Solution.Trim();
            ticket.Status = status;
            ticket.ServiceMode = string.IsNullOrWhiteSpace(dto.ServiceMode) ? null : dto.ServiceMode.Trim();
            ticket.AlternativeNumber = string.IsNullOrWhiteSpace(dto.AlternativeNumber) ? null : dto.AlternativeNumber.Trim();
            ticket.Payment = dto.Payment;
            ticket.PaymentMethod = string.IsNullOrWhiteSpace(dto.PaymentMethod) ? null : dto.PaymentMethod.Trim();
            ticket.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var existingAssetIds = ticket.Assets.Select(a => a.CustomerAssetId).ToList();
            var toRemove = ticket.Assets.Where(a => !assetIds.Contains(a.CustomerAssetId)).ToList();
            foreach (var link in toRemove)
                _context.CustomerSupportAssets.Remove(link);
            foreach (var assetId in assetIds.Where(a => !existingAssetIds.Contains(a)))
                ticket.Assets.Add(new CustomerSupportAsset { CustomerSupportId = ticket.Id, CustomerAssetId = assetId });

            await _context.SaveChangesAsync();

            var updated = await _context.CustomerSupports
                .Include(s => s.Customer)
                .Include(s => s.Assets)
                    .ThenInclude(a => a.CustomerAsset)
                .FirstAsync(s => s.Id == id);

            var updatedNameMap = await BuildAssetNameMapAsync(new[] { updated });
            return Ok(new { message = "Support ticket updated successfully", data = ToResponse(updated, updatedNameMap) });
        }

        // DELETE: api/CustomerSupport/5
        [HttpDelete("{id:int}")]
        public async Task<ActionResult> Delete(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var ticket = await _context.CustomerSupports
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.Id == id);
            if (ticket == null)
                return NotFound(new { message = "Support ticket not found" });

            _context.CustomerSupports.Remove(ticket);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Support ticket deleted successfully" });
        }

        // PATCH: api/CustomerSupport/5/status
        [HttpPatch("{id:int}/status")]
        public async Task<ActionResult> UpdateStatus(int id, [FromBody] UpdateCustomerSupportStatusDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var status = NormalizeStatus(dto.Status);
            if (status == null)
                return BadRequest(new { message = "Status must be one of: Open, Processing, Closed" });

            var ticket = await _context.CustomerSupports
                .FirstOrDefaultAsync(s => s.StoreId == storeId && s.Id == id);
            if (ticket == null)
                return NotFound(new { message = "Support ticket not found" });

            ticket.Status = status;
            ticket.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
            await _context.SaveChangesAsync();

            var updated = await _context.CustomerSupports
                .Include(s => s.Customer)
                .Include(s => s.Assets)
                    .ThenInclude(a => a.CustomerAsset)
                .FirstAsync(s => s.Id == id);

            var statusNameMap = await BuildAssetNameMapAsync(new[] { updated });
            return Ok(new { message = "Support ticket status updated successfully", data = ToResponse(updated, statusNameMap) });
        }

        private static string? NormalizeStatus(string? status)
        {
            if (string.IsNullOrWhiteSpace(status))
                return null;
            return AllowedStatuses.FirstOrDefault(s => s.Equals(status.Trim(), StringComparison.OrdinalIgnoreCase));
        }

        private async Task<string> GenerateComplaintCodeAsync(int storeId)
        {
            const string prefix = "COMP-";
            var codes = await _context.CustomerSupports
                .Where(s => s.StoreId == storeId && s.ComplaintCode.StartsWith(prefix))
                .Select(s => s.ComplaintCode)
                .ToListAsync();

            var max = 0;
            foreach (var code in codes)
            {
                if (int.TryParse(code.Substring(prefix.Length), out var num) && num > max)
                    max = num;
            }
            return $"{prefix}{(max + 1).ToString().PadLeft(2, '0')}";
        }

        private static CustomerSupportResponseDto ToResponse(CustomerSupport s, IReadOnlyDictionary<string, string?> nameMap) => new()
        {
            Id = s.Id,
            CustomerId = s.CustomerId,
            CustomerName = s.Customer != null ? s.Customer.Name : null,
            CustomerMobile = s.Customer != null ? s.Customer.MobileNumber : null,
            ComplaintCode = s.ComplaintCode,
            Issue = s.Issue,
            Solution = s.Solution,
            Status = s.Status,
            ServiceMode = s.ServiceMode,
            AlternativeNumber = s.AlternativeNumber,
            Payment = s.Payment,
            PaymentMethod = s.PaymentMethod,
            CreatedAt = s.CreatedAt,
            UpdatedAt = s.UpdatedAt,
            Assets = s.Assets
                .Where(a => a.CustomerAsset != null)
                .Select(a => new CustomerSupportAssetDto
                {
                    Id = a.CustomerAsset!.Id,
                    ProductId = a.CustomerAsset.ProductId,
                    ProductName = ResolveAssetName(nameMap, a.CustomerAsset),
                    UniqueKey = a.CustomerAsset.UniqueKey
                })
                .ToList()
        };

        private static bool IsCrmProduct(string? productType) =>
            string.Equals(productType, "product", StringComparison.OrdinalIgnoreCase);

        private static string? ResolveAssetName(IReadOnlyDictionary<string, string?> map, CustomerAsset ca)
        {
            var key = $"{(IsCrmProduct(ca.ProductType) ? "product" : "item")}:{ca.ProductId}";
            return map.TryGetValue(key, out var name) ? name : null;
        }

        // Resolves linked-asset product names from the correct source table (Items or CrmProducts).
        private async Task<Dictionary<string, string?>> BuildAssetNameMapAsync(IEnumerable<CustomerSupport> tickets)
        {
            var assets = tickets
                .SelectMany(t => t.Assets)
                .Where(a => a.CustomerAsset != null)
                .Select(a => a.CustomerAsset!)
                .ToList();

            var map = new Dictionary<string, string?>();

            var itemIds = assets.Where(a => !IsCrmProduct(a.ProductType)).Select(a => a.ProductId).Distinct().ToList();
            var productIds = assets.Where(a => IsCrmProduct(a.ProductType)).Select(a => a.ProductId).Distinct().ToList();

            if (itemIds.Count > 0)
            {
                var items = await _context.Items
                    .Where(i => itemIds.Contains(i.Id))
                    .Select(i => new { i.Id, i.ItemName })
                    .ToListAsync();
                foreach (var i in items) map[$"item:{i.Id}"] = i.ItemName;
            }

            if (productIds.Count > 0)
            {
                var products = await _context.CrmProducts
                    .Where(p => productIds.Contains(p.Id))
                    .Select(p => new { p.Id, p.ProductName })
                    .ToListAsync();
                foreach (var p in products) map[$"product:{p.Id}"] = p.ProductName;
            }

            return map;
        }
    }

    public class CreateCustomerSupportDto
    {
        public int CustomerId { get; set; }
        public string Issue { get; set; } = string.Empty;
        public string? Solution { get; set; }
        public string? Status { get; set; }
        public string? ServiceMode { get; set; }
        public string? AlternativeNumber { get; set; }
        public decimal? Payment { get; set; }
        public string? PaymentMethod { get; set; }
        public List<int>? AssetIds { get; set; }
    }

    public class UpdateCustomerSupportDto
    {
        public string Issue { get; set; } = string.Empty;
        public string? Solution { get; set; }
        public string? Status { get; set; }
        public string? ServiceMode { get; set; }
        public string? AlternativeNumber { get; set; }
        public decimal? Payment { get; set; }
        public string? PaymentMethod { get; set; }
        public List<int>? AssetIds { get; set; }
    }

    public class UpdateCustomerSupportStatusDto
    {
        public string? Status { get; set; }
    }

    public class CustomerSupportResponseDto
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public string? CustomerMobile { get; set; }
        public string ComplaintCode { get; set; } = string.Empty;
        public string Issue { get; set; } = string.Empty;
        public string? Solution { get; set; }
        public string Status { get; set; } = "Open";
        public string? ServiceMode { get; set; }
        public string? AlternativeNumber { get; set; }
        public decimal? Payment { get; set; }
        public string? PaymentMethod { get; set; }
        public DateTime CreatedAt { get; set; }
        public DateTime UpdatedAt { get; set; }
        public List<CustomerSupportAssetDto> Assets { get; set; } = new();
    }

    public class CustomerSupportAssetDto
    {
        public int Id { get; set; }
        public int ProductId { get; set; }
        public string? ProductName { get; set; }
        public string? UniqueKey { get; set; }
    }
}
