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
    public class CustomerAssetsController : ControllerBase
    {
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public CustomerAssetsController(ApplicationDbContext context, ITenantService tenantService)
        {
            _context = context;
            _tenantService = tenantService;
        }

        // GET: api/CustomerAssets?page=1&pageSize=20&search=&status=Active|Expired  (grouped by customer)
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

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var baseQuery = _context.CustomerAssets
                .Where(a => a.StoreId == storeId);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                var matchingItemIds = await _context.Items
                    .Where(i => i.ItemName.Contains(term))
                    .Select(i => i.Id)
                    .ToListAsync();
                var matchingCrmIds = await _context.CrmProducts
                    .Where(p => p.StoreId == storeId && p.ProductName.Contains(term))
                    .Select(p => p.Id)
                    .ToListAsync();

                baseQuery = baseQuery.Where(a =>
                    (a.Customer != null && a.Customer.Name.Contains(term)) ||
                    (a.UniqueKey != null && a.UniqueKey.Contains(term)) ||
                    (a.ProductType != "product" && matchingItemIds.Contains(a.ProductId)) ||
                    (a.ProductType == "product" && matchingCrmIds.Contains(a.ProductId)));
            }

            if (!string.IsNullOrWhiteSpace(status))
            {
                if (status.Trim().Equals("Expired", StringComparison.OrdinalIgnoreCase))
                    baseQuery = baseQuery.Where(a => a.AmcExpiryDate != null && a.AmcExpiryDate < now);
                else if (status.Trim().Equals("Active", StringComparison.OrdinalIgnoreCase))
                    baseQuery = baseQuery.Where(a => a.AmcExpiryDate == null || a.AmcExpiryDate >= now);
            }

            var customerQuery = baseQuery.Select(a => a.CustomerId).Distinct();

            var totalCount = await customerQuery.CountAsync();

            var pagedCustomerIds = await customerQuery
                .OrderByDescending(id => id)
                .Skip((page - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            var assets = await baseQuery
                .Include(a => a.Customer)
                .Where(a => pagedCustomerIds.Contains(a.CustomerId))
                .ToListAsync();

            var nameMap = await BuildProductNameMapAsync(assets);

            var grouped = assets
                .GroupBy(a => new { a.CustomerId, CustomerName = a.Customer != null ? a.Customer.Name : null })
                .OrderByDescending(g => g.Key.CustomerId)
                .Select(g => new
                {
                    customerId = g.Key.CustomerId,
                    customerName = g.Key.CustomerName,
                    assets = g.OrderByDescending(a => a.Id).Select(a => ToAssetItem(a, now, ResolveName(nameMap, a))).ToList()
                })
                .ToList();

            return Ok(new
            {
                data = grouped,
                page,
                pageSize,
                totalCount,
                totalPages = (int)Math.Ceiling((double)totalCount / pageSize)
            });
        }

        // GET: api/CustomerAssets/5
        [HttpGet("{id:int}")]
        public async Task<ActionResult> GetById(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var asset = await _context.CustomerAssets
                .Include(a => a.Customer)
                .FirstOrDefaultAsync(a => a.StoreId == storeId && a.Id == id);

            if (asset == null)
                return NotFound(new { message = "Customer asset not found" });

            var nameMap = await BuildProductNameMapAsync(new[] { asset });
            return Ok(ToResponse(asset, ResolveName(nameMap, asset)));
        }

        // GET: api/CustomerAssets/customer/5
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

            var entities = await _context.CustomerAssets
                .Include(a => a.Customer)
                .Where(a => a.StoreId == storeId && a.CustomerId == customerId)
                .OrderByDescending(a => a.Id)
                .ToListAsync();

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var nameMap = await BuildProductNameMapAsync(entities);

            return Ok(new
            {
                customerId = customer.Id,
                customerName = customer.Name,
                assets = entities.Select(a => ToAssetItem(a, now, ResolveName(nameMap, a))).ToList()
            });
        }

        // GET: api/CustomerAssets/customerPreviouspurchaseitems?customerId=39  (items the customer previously purchased)
        [HttpGet("customerPreviouspurchaseitems")]
        public async Task<ActionResult> GetCustomerPreviousPurchaseItems([FromQuery] int customerId)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == customerId && c.StoreId == storeId);
            if (customer == null)
                return NotFound(new { message = "Customer not found" });

            var items = await _context.SalesItems
                .Where(si => si.SalesHeader.StoreId == storeId
                          && si.SalesHeader.CustomerId == customerId
                          && (si.SalesHeader.Status == Domain.Enums.InvoiceStatus.Active
                           || si.SalesHeader.Status == Domain.Enums.InvoiceStatus.PartiallyReturned))
                .OrderByDescending(si => si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt)
                .Select(si => new
                {
                    itemName = si.Item != null ? si.Item.ItemName ?? "" : si.CustomItemName ?? "",
                    variantName = si.VariantName,
                    purchaseDate = si.SalesHeader.BillDates ?? si.SalesHeader.InvoiceDate ?? si.SalesHeader.CreatedAt
                })
                .ToListAsync();

            var result = items.Select(i => new
            {
                itemName = string.IsNullOrWhiteSpace(i.variantName) ? i.itemName : $"{i.itemName} - {i.variantName}",
                purchaseDate = i.purchaseDate
            }).ToList();

            return Ok(new
            {
                customerId = customer.Id,
                customerName = customer.Name,
                totalItems = result.Count,
                items = result
            });
        }

        // GET: api/CustomerAssets/amc-expiry-report?fromDate=&toDate=  (expired + near-expiry AMCs in range)
        [HttpGet("amc-expiry-report")]
        public async Task<ActionResult> GetAmcExpiryReport(
            [FromQuery] DateTime? fromDate,
            [FromQuery] DateTime? toDate)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());
            var start = (fromDate ?? now.Date).Date;
            var end = (toDate ?? now.Date).Date.AddDays(1).AddTicks(-1);

            var assets = await _context.CustomerAssets
                .Include(a => a.Customer)
                .Where(a => a.StoreId == storeId
                         && a.AmcExpiryDate != null
                         && a.AmcExpiryDate >= start
                         && a.AmcExpiryDate <= end)
                .OrderBy(a => a.AmcExpiryDate)
                .ToListAsync();

            var nameMap = await BuildProductNameMapAsync(assets);

            var data = assets.Select(a => new
            {
                customerId = a.CustomerId,
                customerName = a.Customer != null ? a.Customer.Name : null,
                customerPhone = a.Customer != null ? a.Customer.MobileNumber : null,
                productName = ResolveName(nameMap, a),
                amcExpiryDate = a.AmcExpiryDate,
                amcAmount = a.AmcAmount,
                status = a.AmcExpiryDate < now ? "Expired" : "Near Expiry"
            }).ToList();

            return Ok(new
            {
                fromDate = start,
                toDate = end,
                totalCount = data.Count,
                expiredCount = data.Count(d => d.status == "Expired"),
                nearExpiryCount = data.Count(d => d.status == "Near Expiry"),
                data
            });
        }

        // GET: api/CustomerAssets/customers  (distinct customers that have assets)
        [HttpGet("customers")]
        public async Task<ActionResult> GetCustomers([FromQuery] string? search = null)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var query = _context.CustomerAssets
                .Where(a => a.StoreId == storeId && a.Customer != null);

            if (!string.IsNullOrWhiteSpace(search))
            {
                var term = search.Trim();
                query = query.Where(a =>
                    a.Customer!.Name.Contains(term) ||
                    (a.Customer.MobileNumber != null && a.Customer.MobileNumber.Contains(term)));
            }

            var customers = await query
                .Select(a => new
                {
                    customerId = a.CustomerId,
                    customerName = a.Customer!.Name,
                    customerNumber = a.Customer.MobileNumber
                })
                .Distinct()
                .OrderBy(c => c.customerName)
                .ToListAsync();

            return Ok(customers);
        }

        // POST: api/CustomerAssets  (add one or more products for a customer)
        [HttpPost]
        public async Task<ActionResult> Create([FromBody] CreateCustomerAssetsDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            if (dto.Assets == null || dto.Assets.Count == 0)
                return BadRequest(new { message = "At least one asset is required" });

            var customer = await _context.Customers
                .FirstOrDefaultAsync(c => c.Id == dto.CustomerId && c.StoreId == storeId);
            if (customer == null)
                return NotFound(new { message = "Customer not found" });

            var itemProductIds = dto.Assets.Where(a => !IsCrmProduct(a.ProductType)).Select(a => a.ProductId).Distinct().ToList();
            var crmProductIds = dto.Assets.Where(a => IsCrmProduct(a.ProductType)).Select(a => a.ProductId).Distinct().ToList();

            if (itemProductIds.Count > 0)
            {
                var validItemIds = await _context.Items
                    .Where(i => itemProductIds.Contains(i.Id))
                    .Select(i => i.Id)
                    .ToListAsync();
                var missingItem = itemProductIds.FirstOrDefault(p => !validItemIds.Contains(p));
                if (missingItem != 0)
                    return BadRequest(new { message = $"Item with id {missingItem} not found" });
            }

            if (crmProductIds.Count > 0)
            {
                var validCrmIds = await _context.CrmProducts
                    .Where(p => p.StoreId == storeId && crmProductIds.Contains(p.Id))
                    .Select(p => p.Id)
                    .ToListAsync();
                var missingCrm = crmProductIds.FirstOrDefault(p => !validCrmIds.Contains(p));
                if (missingCrm != 0)
                    return BadRequest(new { message = $"CRM product with id {missingCrm} not found" });
            }

            // Reject duplicate unique keys (within the request and against existing rows in the store)
            var incomingKeys = dto.Assets
                .Where(a => !string.IsNullOrWhiteSpace(a.UniqueKey))
                .Select(a => a.UniqueKey!.Trim())
                .ToList();

            var dupInRequest = incomingKeys
                .GroupBy(k => k, StringComparer.OrdinalIgnoreCase)
                .FirstOrDefault(g => g.Count() > 1);
            if (dupInRequest != null)
                return Conflict(new { message = $"Duplicate unique key '{dupInRequest.Key}' in request" });

            if (incomingKeys.Count > 0)
            {
                var existingKey = await _context.CustomerAssets
                    .Where(a => a.StoreId == storeId && a.UniqueKey != null && incomingKeys.Contains(a.UniqueKey))
                    .Select(a => a.UniqueKey)
                    .FirstOrDefaultAsync();
                if (existingKey != null)
                    return Conflict(new { message = $"Unique key '{existingKey}' already exists" });
            }

            var branchId = _tenantService.GetCurrentBranchId();
            var now = DateTimeHelper.Now(_tenantService.GetCountryCode());

            var newAssets = dto.Assets.Select(a => new CustomerAsset
            {
                StoreId = storeId.Value,
                BranchId = branchId,
                CustomerId = dto.CustomerId,
                ProductId = a.ProductId,
                ProductType = IsCrmProduct(a.ProductType) ? "product" : "item",
                AcquisitionDate = a.AcquisitionDate,
                LastAmcPaidDate = a.LastAmcPaidDate,
                AmcDuration = a.AmcDuration,
                AmcExpiryDate = a.AmcExpiryDate,
                AmcAmount = a.AmcAmount,
                UniqueKey = string.IsNullOrWhiteSpace(a.UniqueKey) ? null : a.UniqueKey.Trim(),
                Remarks = a.Remarks,
                CreatedAt = now,
                UpdatedAt = now
            }).ToList();

            _context.CustomerAssets.AddRange(newAssets);
            await _context.SaveChangesAsync();

            var ids = newAssets.Select(a => a.Id).ToList();
            var created = await _context.CustomerAssets
                .Include(a => a.Customer)
                .Where(a => ids.Contains(a.Id))
                .OrderBy(a => a.Id)
                .ToListAsync();

            var createdNameMap = await BuildProductNameMapAsync(created);

            return Ok(new { message = "Customer assets created successfully", data = created.Select(a => ToResponse(a, ResolveName(createdNameMap, a))).ToList() });
        }

        // PUT: api/CustomerAssets/5
        [HttpPut("{id:int}")]
        public async Task<ActionResult> Update(int id, [FromBody] UpdateCustomerAssetDto dto)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var asset = await _context.CustomerAssets
                .FirstOrDefaultAsync(a => a.StoreId == storeId && a.Id == id);
            if (asset == null)
                return NotFound(new { message = "Customer asset not found" });

            var productType = IsCrmProduct(dto.ProductType) ? "product" : "item";
            bool productExists = productType == "product"
                ? await _context.CrmProducts.AnyAsync(p => p.StoreId == storeId && p.Id == dto.ProductId)
                : await _context.Items.AnyAsync(i => i.Id == dto.ProductId);
            if (!productExists)
                return BadRequest(new { message = $"Product with id {dto.ProductId} not found" });

            var uniqueKey = string.IsNullOrWhiteSpace(dto.UniqueKey) ? null : dto.UniqueKey.Trim();
            if (uniqueKey != null)
            {
                var duplicate = await _context.CustomerAssets.AnyAsync(a =>
                    a.StoreId == storeId && a.Id != id && a.UniqueKey == uniqueKey);
                if (duplicate)
                    return Conflict(new { message = $"Unique key '{uniqueKey}' already exists" });
            }

            asset.ProductId = dto.ProductId;
            asset.ProductType = productType;
            asset.AcquisitionDate = dto.AcquisitionDate;
            asset.LastAmcPaidDate = dto.LastAmcPaidDate;
            asset.AmcDuration = dto.AmcDuration;
            asset.AmcExpiryDate = dto.AmcExpiryDate;
            asset.AmcAmount = dto.AmcAmount;
            asset.UniqueKey = uniqueKey;
            asset.Remarks = dto.Remarks;
            asset.UpdatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());

            await _context.SaveChangesAsync();

            var updated = await _context.CustomerAssets
                .Include(a => a.Customer)
                .FirstOrDefaultAsync(a => a.Id == id);

            if (updated == null)
                return Ok(new { message = "Customer asset updated successfully", data = (CustomerAssetResponseDto?)null });

            var updatedNameMap = await BuildProductNameMapAsync(new[] { updated });
            return Ok(new { message = "Customer asset updated successfully", data = ToResponse(updated, ResolveName(updatedNameMap, updated)) });
        }

        // DELETE: api/CustomerAssets/5
        [HttpDelete("{id:int}")]
        public async Task<ActionResult> Delete(int id)
        {
            var storeId = _tenantService.GetCurrentStoreId();
            if (storeId == null)
                return BadRequest("Store context is required");

            var asset = await _context.CustomerAssets
                .FirstOrDefaultAsync(a => a.StoreId == storeId && a.Id == id);
            if (asset == null)
                return NotFound(new { message = "Customer asset not found" });

            _context.CustomerAssets.Remove(asset);
            await _context.SaveChangesAsync();

            return Ok(new { message = "Customer asset deleted successfully" });
        }

        private static CustomerAssetResponseDto ToResponse(CustomerAsset a, string? productName) => new()
        {
            Id = a.Id,
            CustomerId = a.CustomerId,
            CustomerName = a.Customer != null ? a.Customer.Name : null,
            ProductId = a.ProductId,
            ProductType = a.ProductType,
            ProductName = productName,
            AcquisitionDate = a.AcquisitionDate,
            LastAmcPaidDate = a.LastAmcPaidDate,
            AmcDuration = a.AmcDuration,
            AmcExpiryDate = a.AmcExpiryDate,
            AmcAmount = a.AmcAmount,
            UniqueKey = a.UniqueKey,
            Remarks = a.Remarks
        };

        // Nested per-product shape used in grouped/by-customer responses (carries asset id for edit/delete)
        private static object ToAssetItem(CustomerAsset a, DateTime now, string? productName) => new
        {
            id = a.Id,
            productId = a.ProductId,
            productType = a.ProductType,
            productName = productName,
            acquisitionDate = a.AcquisitionDate,
            lastAmcPaidDate = a.LastAmcPaidDate,
            amcDuration = a.AmcDuration,
            amcExpiryDate = a.AmcExpiryDate,
            amcAmount = a.AmcAmount,
            uniqueKey = a.UniqueKey,
            remarks = a.Remarks,
            status = a.AmcExpiryDate != null && a.AmcExpiryDate < now ? "Expired" : "Active"
        };

        private static bool IsCrmProduct(string? productType) =>
            string.Equals(productType, "product", StringComparison.OrdinalIgnoreCase);

        // Resolves product display names from the correct source table (Items or CrmProducts).
        private async Task<Dictionary<string, string?>> BuildProductNameMapAsync(IEnumerable<CustomerAsset> assets)
        {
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

        private static string? ResolveName(Dictionary<string, string?> map, CustomerAsset a)
        {
            var key = $"{(IsCrmProduct(a.ProductType) ? "product" : "item")}:{a.ProductId}";
            return map.TryGetValue(key, out var name) ? name : null;
        }
    }

    public class CreateCustomerAssetsDto
    {
        public int CustomerId { get; set; }
        public List<CustomerAssetItemDto> Assets { get; set; } = new();
    }

    public class CustomerAssetItemDto
    {
        public int ProductId { get; set; }
        public string? ProductType { get; set; }
        public DateTime? AcquisitionDate { get; set; }
        public DateTime? LastAmcPaidDate { get; set; }
        public int AmcDuration { get; set; }
        public DateTime? AmcExpiryDate { get; set; }
        public decimal AmcAmount { get; set; }
        public string? UniqueKey { get; set; }
        public string? Remarks { get; set; }
    }

    public class UpdateCustomerAssetDto
    {
        public int ProductId { get; set; }
        public string? ProductType { get; set; }
        public DateTime? AcquisitionDate { get; set; }
        public DateTime? LastAmcPaidDate { get; set; }
        public int AmcDuration { get; set; }
        public DateTime? AmcExpiryDate { get; set; }
        public decimal AmcAmount { get; set; }
        public string? UniqueKey { get; set; }
        public string? Remarks { get; set; }
    }

    public class CustomerAssetResponseDto
    {
        public int Id { get; set; }
        public int CustomerId { get; set; }
        public string? CustomerName { get; set; }
        public int ProductId { get; set; }
        public string ProductType { get; set; } = "item";
        public string? ProductName { get; set; }
        public DateTime? AcquisitionDate { get; set; }
        public DateTime? LastAmcPaidDate { get; set; }
        public int AmcDuration { get; set; }
        public DateTime? AmcExpiryDate { get; set; }
        public decimal AmcAmount { get; set; }
        public string? UniqueKey { get; set; }
        public string? Remarks { get; set; }
    }
}
