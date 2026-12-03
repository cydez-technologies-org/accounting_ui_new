using BillingManagementSystem.Application.Dtos.TaxConfiguration;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    [Authorize]
    [ApiController]
    [Route("api/[controller]")]
    public class TaxConfigurationController(ApplicationDbContext context) : ControllerBase
    {
        // GET /api/TaxConfiguration/me
        [HttpGet("me")]
        public async Task<ActionResult<CountryTaxSettingDto>> GetMine()
        {
            string? countryCode = null;
            var storeIdClaim = User.FindFirst("StoreId")?.Value;
            if (int.TryParse(storeIdClaim, out var storeId))
            {
                var store = await context.Stores.FindAsync(storeId);
                if (store != null && !string.IsNullOrWhiteSpace(store.Country))
                    countryCode = store.Country;
            }

            var query = context.CountryTaxSettings.Include(c => c.TaxRates).AsQueryable();

            var setting = countryCode != null
                ? await query.FirstOrDefaultAsync(c => c.CountryCode == countryCode.ToUpper())
                : null;

            setting ??= await query.FirstOrDefaultAsync(c => c.CountryCode == "IN");
            if (setting == null) return NotFound(new { error = "No tax configuration found." });

            return Ok(MapToDto(setting));
        }

        // GET /api/TaxConfiguration/timezone/me
        [HttpGet("timezone/me")]
        public async Task<ActionResult<TimezoneDto>> GetMyTimezone()
        {
            string? countryCode = null;
            var storeIdClaim = User.FindFirst("StoreId")?.Value;
            if (int.TryParse(storeIdClaim, out var storeId))
            {
                var store = await context.Stores.FindAsync(storeId);
                if (store != null && !string.IsNullOrWhiteSpace(store.Country))
                    countryCode = store.Country;
            }

            countryCode ??= "IN";
            var code = countryCode.ToUpper();

            var countryName = await context.CountryTaxSettings
                .Where(c => c.CountryCode == code)
                .Select(c => c.CountryName)
                .FirstOrDefaultAsync() ?? code;

            var (timeZone, timeFormat) = GetTimezoneInfo(code);
            var offset = Domain.Helpers.DateTimeHelper.GetOffsetForCountry(code);

            return Ok(new TimezoneDto
            {
                CountryName = countryName,
                CountryCode = code,
                TimeZone = timeZone,
                UtcOffset = (offset < TimeSpan.Zero ? "-" : "+") + offset.ToString("hh\\:mm"),
                TimeFormat = timeFormat
            });
        }

        // IANA timezone id and preferred clock format per country.
        private static (string TimeZone, string TimeFormat) GetTimezoneInfo(string? countryCode) =>
            (countryCode?.ToUpperInvariant()) switch
            {
                "IN" => ("Asia/Kolkata", "12h"),
                "AE" => ("Asia/Dubai", "12h"),
                "OM" => ("Asia/Muscat", "12h"),
                "SA" => ("Asia/Riyadh", "12h"),
                "QA" => ("Asia/Qatar", "12h"),
                "KW" => ("Asia/Kuwait", "12h"),
                "BH" => ("Asia/Bahrain", "12h"),
                "GB" => ("Europe/London", "24h"),
                _    => ("Asia/Kolkata", "12h"),
            };


        // GET /api/TaxConfiguration
        [HttpGet]
        public async Task<ActionResult<IEnumerable<CountryTaxSettingDto>>> GetAll()
        {
            var settings = await context.CountryTaxSettings
                .Include(c => c.TaxRates)
                .OrderBy(c => c.CountryName)
                .ToListAsync();

            return Ok(settings.Select(MapToDto));
        }

        // GET /api/TaxConfiguration/5
        [HttpGet("{id}")]
        public async Task<ActionResult<CountryTaxSettingDto>> GetById(int id)
        {
            var setting = await context.CountryTaxSettings
                .Include(c => c.TaxRates)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (setting == null) return NotFound();
            return Ok(MapToDto(setting));
        }

        // GET /api/TaxConfiguration/by-country/IN
        [HttpGet("by-country/{countryCode}")]
        public async Task<ActionResult<CountryTaxSettingDto>> GetByCountryCode(string countryCode)
        {
            var setting = await context.CountryTaxSettings
                .Include(c => c.TaxRates)
                .FirstOrDefaultAsync(c => c.CountryCode == countryCode.ToUpper());

            if (setting == null) return NotFound();
            return Ok(MapToDto(setting));
        }

        // POST /api/TaxConfiguration
        [Authorize(Roles = "SuperAdmin")]
        [HttpPost]
        public async Task<ActionResult<CountryTaxSettingDto>> Create(CreateCountryTaxSettingDto dto)
        {
            var exists = await context.CountryTaxSettings
                .AnyAsync(c => c.CountryCode == dto.CountryCode.ToUpper());
            if (exists)
                return BadRequest(new { error = $"Country with code '{dto.CountryCode}' already exists." });

            var entity = new CountryTaxSetting
            {
                CountryName = dto.CountryName,
                CountryCode = dto.CountryCode.ToUpper(),
                DialCode = dto.DialCode,
                TaxName = dto.TaxName,
                Currency = dto.Currency.ToUpper(),
                CurrencySymbol = dto.CurrencySymbol,
                TaxRates = dto.TaxRates.Select(r => new CountryTaxRate { Rate = r }).ToList()
            };

            context.CountryTaxSettings.Add(entity);
            await context.SaveChangesAsync();

            return CreatedAtAction(nameof(GetById), new { id = entity.Id }, MapToDto(entity));
        }

        // PUT /api/TaxConfiguration/5
        [Authorize(Roles = "SuperAdmin")]
        [HttpPut("{id}")]
        public async Task<ActionResult> Update(int id, UpdateCountryTaxSettingDto dto)
        {
            var entity = await context.CountryTaxSettings
                .Include(c => c.TaxRates)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (entity == null) return NotFound();

            var duplicate = await context.CountryTaxSettings
                .AnyAsync(c => c.CountryCode == dto.CountryCode.ToUpper() && c.Id != id);
            if (duplicate)
                return BadRequest(new { error = $"Another country with code '{dto.CountryCode}' already exists." });

            var oldCountryCode = entity.CountryCode;

            entity.CountryName = dto.CountryName;
            entity.CountryCode = dto.CountryCode.ToUpper();
            entity.DialCode = dto.DialCode;
            entity.TaxName = dto.TaxName;
            entity.Currency = dto.Currency.ToUpper();
            entity.CurrencySymbol = dto.CurrencySymbol;

            // Replace tax rates
            context.CountryTaxRates.RemoveRange(entity.TaxRates);
            entity.TaxRates = dto.TaxRates.Select(r => new CountryTaxRate { Rate = r }).ToList();

            // Sync all stores using this country
            var stores = await context.Stores
                .Where(s => s.Country == oldCountryCode || s.Country == entity.CountryCode)
                .ToListAsync();
            foreach (var store in stores)
            {
                store.Country = entity.CountryCode;
                store.TaxRegime = entity.TaxName;
                store.CurrencyCode = entity.Currency;
                store.CurrencySymbol = entity.CurrencySymbol;
            }

            await context.SaveChangesAsync();
            return Ok(MapToDto(entity));
        }

        // DELETE /api/TaxConfiguration/5
        [Authorize(Roles = "SuperAdmin")]
        [HttpDelete("{id}")]
        public async Task<ActionResult> Delete(int id)
        {
            var entity = await context.CountryTaxSettings
                .Include(c => c.TaxRates)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (entity == null) return NotFound();

            context.CountryTaxRates.RemoveRange(entity.TaxRates);
            context.CountryTaxSettings.Remove(entity);
            await context.SaveChangesAsync();

            return Ok(new { message = $"Tax configuration for '{entity.CountryName}' deleted successfully." });
        }

        // POST /api/TaxConfiguration/5/rates
        [Authorize(Roles = "SuperAdmin")]
        [HttpPost("{id}/rates")]
        public async Task<ActionResult> AddRate(int id, [FromBody] decimal rate)
        {
            var entity = await context.CountryTaxSettings
                .Include(c => c.TaxRates)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (entity == null) return NotFound();

            if (entity.TaxRates.Any(r => r.Rate == rate))
                return BadRequest(new { error = $"Tax rate {rate}% already exists for this country." });

            entity.TaxRates.Add(new CountryTaxRate { Rate = rate });
            await context.SaveChangesAsync();

            return Ok(MapToDto(entity));
        }

        // DELETE /api/TaxConfiguration/5/rates/12
        [Authorize(Roles = "SuperAdmin")]
        [HttpDelete("{id}/rates/{rateId}")]
        public async Task<ActionResult> RemoveRate(int id, int rateId)
        {
            var entity = await context.CountryTaxSettings
                .Include(c => c.TaxRates)
                .FirstOrDefaultAsync(c => c.Id == id);

            if (entity == null) return NotFound();

            var rate = entity.TaxRates.FirstOrDefault(r => r.Id == rateId);
            if (rate == null) return NotFound(new { error = "Tax rate not found." });

            context.CountryTaxRates.Remove(rate);
            await context.SaveChangesAsync();

            return Ok(MapToDto(entity));
        }

        private static CountryTaxSettingDto MapToDto(CountryTaxSetting entity) => new()
        {
            Id = entity.Id,
            Name = entity.CountryName,
            Code = entity.CountryCode,
            DialCode = entity.DialCode,
            TaxName = entity.TaxName,
            Currency = entity.Currency,
            CurrencySymbol = entity.CurrencySymbol,
            TaxRates = entity.TaxRates.Select(r => r.Rate).OrderBy(r => r).ToList()
        };
    }
}
