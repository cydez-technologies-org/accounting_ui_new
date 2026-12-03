using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Buyer")]
    public class BuyerAddressController(ApplicationDbContext context, ITenantService tenantService) : ControllerBase
    {
        private string? GetBuyerUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirst("sub")?.Value;

        /// <summary>
        /// Get all saved addresses for the logged-in buyer
        /// </summary>
        [HttpGet]
        public async Task<IActionResult> GetAddresses()
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var addresses = await context.BuyerDeliveryAddresses
                .Where(a => a.BuyerUserId == buyerUserId)
                .OrderByDescending(a => a.IsDefault)
                .ThenByDescending(a => a.CreatedAt)
                .Select(a => new BuyerDeliveryAddressDto
                {
                    Id = a.Id,
                    ReceiverName = a.ReceiverName,
                    ReceiverPhone = a.ReceiverPhone,
                    HouseFlatFloor = a.HouseFlatFloor,
                    BuildingStreet = a.BuildingStreet,
                    AreaLocality = a.AreaLocality,
                    City = a.City,
                    State = a.State,
                    Pincode = a.Pincode,
                    Latitude = a.Latitude,
                    Longitude = a.Longitude,
                    SaveAs = a.SaveAs,
                    DeliveryInstructions = a.DeliveryInstructions,
                    IsDefault = a.IsDefault
                })
                .ToListAsync();

            return Ok(addresses);
        }

        /// <summary>
        /// Get a single address by ID
        /// </summary>
        [HttpGet("{id}")]
        public async Task<IActionResult> GetAddress(int id)
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var a = await context.BuyerDeliveryAddresses
                .FirstOrDefaultAsync(a => a.Id == id && a.BuyerUserId == buyerUserId);

            if (a == null)
                return NotFound(new { Message = "Address not found." });

            return Ok(new BuyerDeliveryAddressDto
            {
                Id = a.Id,
                ReceiverName = a.ReceiverName,
                ReceiverPhone = a.ReceiverPhone,
                HouseFlatFloor = a.HouseFlatFloor,
                BuildingStreet = a.BuildingStreet,
                AreaLocality = a.AreaLocality,
                City = a.City,
                State = a.State,
                Pincode = a.Pincode,
                Latitude = a.Latitude,
                Longitude = a.Longitude,
                SaveAs = a.SaveAs,
                DeliveryInstructions = a.DeliveryInstructions,
                IsDefault = a.IsDefault
            });
        }

        /// <summary>
        /// Add a new delivery address
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> CreateAddress([FromBody] CreateBuyerDeliveryAddressDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var now = DateTimeHelper.Now(tenantService.GetCountryCode());

            // If new address is default, unset other defaults
            if (dto.IsDefault)
            {
                var existingDefaults = await context.BuyerDeliveryAddresses
                    .Where(a => a.BuyerUserId == buyerUserId && a.IsDefault)
                    .ToListAsync();
                existingDefaults.ForEach(a => a.IsDefault = false);
            }

            var address = new BuyerDeliveryAddress
            {
                BuyerUserId = buyerUserId,
                ReceiverName = dto.ReceiverName,
                ReceiverPhone = dto.ReceiverPhone,
                HouseFlatFloor = dto.HouseFlatFloor,
                BuildingStreet = dto.BuildingStreet,
                AreaLocality = dto.AreaLocality,
                City = dto.City,
                State = dto.State,
                Pincode = dto.Pincode,
                Latitude = dto.Latitude,
                Longitude = dto.Longitude,
                SaveAs = dto.SaveAs,
                DeliveryInstructions = dto.DeliveryInstructions,
                IsDefault = dto.IsDefault,
                CreatedAt = now,
                UpdatedAt = now
            };

            context.BuyerDeliveryAddresses.Add(address);
            await context.SaveChangesAsync();

            return Ok(new BuyerDeliveryAddressDto
            {
                Id = address.Id,
                ReceiverName = address.ReceiverName,
                ReceiverPhone = address.ReceiverPhone,
                HouseFlatFloor = address.HouseFlatFloor,
                BuildingStreet = address.BuildingStreet,
                AreaLocality = address.AreaLocality,
                City = address.City,
                State = address.State,
                Pincode = address.Pincode,
                Latitude = address.Latitude,
                Longitude = address.Longitude,
                SaveAs = address.SaveAs,
                DeliveryInstructions = address.DeliveryInstructions,
                IsDefault = address.IsDefault
            });
        }

        /// <summary>
        /// Update an existing address
        /// </summary>
        [HttpPut("{id}")]
        public async Task<IActionResult> UpdateAddress(int id, [FromBody] UpdateBuyerDeliveryAddressDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var address = await context.BuyerDeliveryAddresses
                .FirstOrDefaultAsync(a => a.Id == id && a.BuyerUserId == buyerUserId);

            if (address == null)
                return NotFound(new { Message = "Address not found." });

            // If setting as default, unset others
            if (dto.IsDefault && !address.IsDefault)
            {
                var existingDefaults = await context.BuyerDeliveryAddresses
                    .Where(a => a.BuyerUserId == buyerUserId && a.IsDefault && a.Id != id)
                    .ToListAsync();
                existingDefaults.ForEach(a => a.IsDefault = false);
            }

            address.ReceiverName = dto.ReceiverName;
            address.ReceiverPhone = dto.ReceiverPhone;
            address.HouseFlatFloor = dto.HouseFlatFloor;
            address.BuildingStreet = dto.BuildingStreet;
            address.AreaLocality = dto.AreaLocality;
            address.City = dto.City;
            address.State = dto.State;
            address.Pincode = dto.Pincode;
            address.Latitude = dto.Latitude;
            address.Longitude = dto.Longitude;
            address.SaveAs = dto.SaveAs;
            address.DeliveryInstructions = dto.DeliveryInstructions;
            address.IsDefault = dto.IsDefault;
            address.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await context.SaveChangesAsync();
            return Ok(new { Message = "Address updated successfully." });
        }

        /// <summary>
        /// Set an address as default
        /// </summary>
        [HttpPut("{id}/set-default")]
        public async Task<IActionResult> SetDefault(int id)
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var address = await context.BuyerDeliveryAddresses
                .FirstOrDefaultAsync(a => a.Id == id && a.BuyerUserId == buyerUserId);

            if (address == null)
                return NotFound(new { Message = "Address not found." });

            // Unset all other defaults
            var existingDefaults = await context.BuyerDeliveryAddresses
                .Where(a => a.BuyerUserId == buyerUserId && a.IsDefault && a.Id != id)
                .ToListAsync();
            existingDefaults.ForEach(a => a.IsDefault = false);

            address.IsDefault = true;
            address.UpdatedAt = DateTimeHelper.Now(tenantService.GetCountryCode());

            await context.SaveChangesAsync();
            return Ok(new { Message = "Default address set successfully." });
        }

        /// <summary>
        /// Delete an address
        /// </summary>
        [HttpDelete("{id}")]
        public async Task<IActionResult> DeleteAddress(int id)
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var address = await context.BuyerDeliveryAddresses
                .FirstOrDefaultAsync(a => a.Id == id && a.BuyerUserId == buyerUserId);

            if (address == null)
                return NotFound(new { Message = "Address not found." });

            context.BuyerDeliveryAddresses.Remove(address);
            await context.SaveChangesAsync();
            return Ok(new { Message = "Address deleted successfully." });
        }
    }
}
