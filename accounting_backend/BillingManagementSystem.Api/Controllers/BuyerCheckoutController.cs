using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Api.Hubs;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Buyer")]
    public class BuyerCheckoutController(
        ApplicationDbContext context,
        IHubContext<OrderHub> orderHub,
        ITenantService tenantService) : ControllerBase
    {
        private string? GetBuyerUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirst("sub")?.Value;

        /// <summary>
        /// Place a COD order from the buyer's cart
        /// </summary>
        [HttpPost]
        public async Task<IActionResult> Checkout([FromBody] BuyerCheckoutRequestDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            // 1. Load cart
            var cart = await context.OnlineCarts
                .Include(c => c.Items!)
                    .ThenInclude(ci => ci.OnlineCatalogItem!)
                        .ThenInclude(oc => oc.Item)
                .Include(c => c.Items!)
                    .ThenInclude(ci => ci.OnlineCatalogItemVariant!)
                        .ThenInclude(v => v.ItemVariant)
                .FirstOrDefaultAsync(c => c.BuyerUserId == buyerUserId && c.BranchId == dto.BranchId);

            if (cart == null || cart.Items == null || !cart.Items.Any())
                return BadRequest(new { Message = "Your cart is empty." });

            // 2. Validate delivery address belongs to this buyer
            var address = await context.BuyerDeliveryAddresses
                .FirstOrDefaultAsync(a => a.Id == dto.DeliveryAddressId && a.BuyerUserId == buyerUserId);

            if (address == null)
                return NotFound(new { Message = "Delivery address not found." });

            // 3. Validate stock for each cart item
            var outOfStockItems = GetOutOfStockItems(cart.Items);

            if (outOfStockItems.Any())
                return BadRequest(new
                {
                    Message = "Some items are out of stock or have insufficient stock.",
                    OutOfStockItems = outOfStockItems
                });

            // 4. Find a delivery area that covers the buyer's address (Haversine check)
            var activeAreas = await context.Set<DeliveryArea>()
                .Where(d => d.BranchId == dto.BranchId && d.IsActive)
                .ToListAsync();

            DeliveryArea? deliveryArea = null;

            if (address.Latitude.HasValue && address.Longitude.HasValue)
            {
                // Find the cheapest area whose radius covers the buyer's location
                deliveryArea = activeAreas
                    .Where(d => d.Latitude.HasValue && d.Longitude.HasValue &&
                                HaversineKm(address.Latitude.Value, address.Longitude.Value,
                                            d.Latitude.Value, d.Longitude.Value) <= d.RadiusKm)
                    .OrderBy(d => d.DeliveryCharge)
                    .FirstOrDefault();

                if (deliveryArea == null)
                    return BadRequest(new { Message = "Delivery is not available to your address. You are outside our delivery area." });
            }
            else
            {
                // No GPS on address — fall back to lowest-charge area (no radius check)
                deliveryArea = activeAreas.OrderBy(d => d.DeliveryCharge).FirstOrDefault();
            }

            var deliveryFee = deliveryArea?.DeliveryCharge ?? 0m;
            var handlingFee = deliveryArea?.HandlingFee ?? 0m;

            // 5. Build order items
            var orderItems = cart.Items.Select(BuildOrderItem).ToList();
            decimal subTotal = orderItems.Sum(i => i.LineTotal);

            // 6. Create order record
            var now = DateTimeHelper.Now(tenantService.GetCountryCode());
            var orderNumber = $"ORD-{dto.BranchId}-{now:yyyyMMddHHmmssfff}";

            var totalAmount = subTotal + deliveryFee + handlingFee;

            var order = new BuyerOrder
            {
                OrderNumber = orderNumber,
                BuyerUserId = buyerUserId,
                StoreId = cart.StoreId,
                BranchId = dto.BranchId,
                PaymentMethod = "COD",
                Status = BuyerOrderStatus.Pending,
                SubTotal = subTotal,
                DeliveryFee = deliveryFee,
                HandlingFee = handlingFee,
                TotalAmount = totalAmount,
                // Snapshot address at time of order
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
                DeliveryInstructions = address.DeliveryInstructions,
                DeliveryNote = dto.DeliveryNote,
                PlacedAt = now,
                UpdatedAt = now,
                Items = orderItems
            };

            context.BuyerOrders.Add(order);

            // 7. Clear cart items
            context.OnlineCartItems.RemoveRange(cart.Items);

            await context.SaveChangesAsync();

            // Notify admin via SignalR
            await orderHub.Clients
                .Group($"branch-{dto.BranchId}")
                .SendAsync("NewOrder", new
                {
                    orderId = order.Id,
                    orderNumber = order.OrderNumber,
                    buyerName = order.ReceiverName,
                    buyerPhone = order.ReceiverPhone,
                    totalAmount = order.TotalAmount,
                    itemCount = orderItems.Count,
                    placedAt = order.PlacedAt
                });

            // 9. Build full address string for response
            var addressParts = new[] { address.HouseFlatFloor, address.BuildingStreet, address.AreaLocality, address.City, address.State, address.Pincode }
                .Where(p => !string.IsNullOrWhiteSpace(p));
            var fullAddress = string.Join(", ", addressParts);

            return Ok(new BuyerOrderResponseDto
            {
                Id = order.Id,
                OrderNumber = order.OrderNumber,
                PaymentMethod = order.PaymentMethod,
                Status = order.Status.ToString(),
                SubTotal = order.SubTotal,
                DeliveryFee = order.DeliveryFee,
                HandlingFee = order.HandlingFee,
                TotalAmount = order.TotalAmount,
                ReceiverName = order.ReceiverName,
                ReceiverPhone = order.ReceiverPhone,
                DeliveryAddress = fullAddress,
                DeliveryInstructions = order.DeliveryInstructions,
                DeliveryNote = order.DeliveryNote,
                PlacedAt = order.PlacedAt,
                Items = orderItems.Select(i => new BuyerOrderItemDto
                {
                    OnlineCatalogItemId = i.OnlineCatalogItemId,
                    OnlineCatalogItemVariantId = i.OnlineCatalogItemVariantId,
                    ItemName = i.ItemName,
                    VariantLabel = i.VariantLabel,
                    UnitLabel = i.UnitLabel,
                    UnitPrice = i.UnitPrice,
                    Quantity = i.Quantity,
                    LineTotal = i.LineTotal,
                    TaxPercent = i.TaxPercent,
                    TaxInclusive = i.TaxInclusive
                }).ToList()
            });
        }

        /// <summary>
        /// Get order history for the logged-in buyer
        /// </summary>
        [HttpGet("orders")]
        public async Task<IActionResult> GetOrders()
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var orders = await context.BuyerOrders
                .Where(o => o.BuyerUserId == buyerUserId)
                .OrderByDescending(o => o.PlacedAt)
                .Select(o => new BuyerOrderSummaryDto
                {
                    Id = o.Id,
                    OrderNumber = o.OrderNumber,
                    Status = o.Status.ToString(),
                    TotalAmount = o.TotalAmount,
                    ItemCount = o.Items.Count,
                    PlacedAt = o.PlacedAt,
                    StoreName = context.Stores.Where(s => s.Id == o.StoreId).Select(s => s.StoreName).FirstOrDefault(),
                    BranchName = context.Branches.Where(b => b.Id == o.BranchId).Select(b => b.BranchName).FirstOrDefault(),
                    StorePhoneNumber = context.OnlineStoreSettings.Where(s => s.StoreId == o.StoreId && s.BranchId == o.BranchId).Select(s => s.ContactPhoneNumber).FirstOrDefault()
                })
                .ToListAsync();

            return Ok(orders);
        }

        /// <summary>
        /// Get full detail of a single order
        /// </summary>
        [HttpGet("orders/{id}")]
        public async Task<IActionResult> GetOrder(int id)
        {
            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var order = await context.BuyerOrders
                .Include(o => o.Items)
                .FirstOrDefaultAsync(o => o.Id == id && o.BuyerUserId == buyerUserId);

            if (order == null)
                return NotFound(new { Message = "Order not found." });

            var addressParts = new[] { order.HouseFlatFloor, order.BuildingStreet, order.AreaLocality, order.City, order.State, order.Pincode }
                .Where(p => !string.IsNullOrWhiteSpace(p));

            var storeName = await context.Stores.Where(s => s.Id == order.StoreId).Select(s => s.StoreName).FirstOrDefaultAsync();
            var branchName = await context.Branches.Where(b => b.Id == order.BranchId).Select(b => b.BranchName).FirstOrDefaultAsync();
            var storePhone = await context.OnlineStoreSettings.Where(s => s.StoreId == order.StoreId && s.BranchId == order.BranchId).Select(s => s.ContactPhoneNumber).FirstOrDefaultAsync();

            return Ok(new BuyerOrderResponseDto
            {
                Id = order.Id,
                OrderNumber = order.OrderNumber,
                PaymentMethod = order.PaymentMethod,
                Status = order.Status.ToString(),
                SubTotal = order.SubTotal,
                DeliveryFee = order.DeliveryFee,
                HandlingFee = order.HandlingFee,
                TotalAmount = order.TotalAmount,
                TaxAmount = order.TaxAmount,
                TaxIncludedAmount = order.TaxIncludedAmount,
                Fulfilment = order.Fulfilment,
                DeliveryMethod = order.DeliveryMethod,
                DeliveryTimeText = order.DeliveryTimeText,
                StoreName = storeName,
                BranchName = branchName,
                StorePhoneNumber = storePhone,
                ReceiverName = order.ReceiverName,
                ReceiverPhone = order.ReceiverPhone,
                DeliveryAddress = string.Join(", ", addressParts),
                DeliveryInstructions = order.DeliveryInstructions,
                DeliveryNote = order.DeliveryNote,
                PlacedAt = order.PlacedAt,
                Items = order.Items.Select(i => new BuyerOrderItemDto
                {
                    OnlineCatalogItemId = i.OnlineCatalogItemId,
                    OnlineCatalogItemVariantId = i.OnlineCatalogItemVariantId,
                    ItemName = i.ItemName,
                    VariantLabel = i.VariantLabel,
                    UnitLabel = i.UnitLabel,
                    UnitPrice = i.UnitPrice,
                    Quantity = i.Quantity,
                    LineTotal = i.LineTotal,
                    TaxPercent = i.TaxPercent,
                    TaxInclusive = i.TaxInclusive
                }).ToList()
            });
        }

        // ── Private helpers ──────────────────────────────────────────────────

        private static string? ResolveUnitLabel(OnlineCatalogItem catalogItem)
        {
            if (!string.IsNullOrWhiteSpace(catalogItem.UnitLabel))
                return catalogItem.UnitLabel;
            if (!string.IsNullOrWhiteSpace(catalogItem.Item?.Unit))
                return catalogItem.Item.Unit;
            return catalogItem.Item?.BaseUnit;
        }

        private static List<string> GetOutOfStockItems(IEnumerable<OnlineCartItem> cartItems)
        {
            var result = new List<string>();
            foreach (var ci in cartItems)
            {
                bool isFeature = ci.OnlineCatalogItemVariantId.HasValue
                    && ci.OnlineCatalogItem?.Item?.HasVariants == true
                    && ci.OnlineCatalogItem?.Item?.VariantType == BillingManagementSystem.Domain.Enums.VariantType.Feature;
                var multiplier = !isFeature && ci.OnlineCatalogItemVariantId.HasValue
                    ? ci.OnlineCatalogItemVariant?.ItemVariant?.Multiplier ?? 1
                    : 1m;
                var availableQty = isFeature
                    ? Math.Max(0, ci.OnlineCatalogItemVariant?.ItemVariant?.Stock ?? 0)
                    : multiplier > 0
                        ? (decimal)Math.Max(0, Math.Floor((double)(ci.OnlineCatalogItem?.Item?.Stock ?? 0) / (double)multiplier))
                        : Math.Max(0, ci.OnlineCatalogItem?.Item?.Stock ?? 0);

                if (availableQty < ci.Quantity)
                {
                    var name = ci.OnlineCatalogItem?.OnlineName
                        ?? ci.OnlineCatalogItem?.Item?.ItemName
                        ?? "Unknown item";
                    result.Add(name);
                }
            }
            return result;
        }

        private static BuyerOrderItem BuildOrderItem(OnlineCartItem ci)
        {
            var catalogItem = ci.OnlineCatalogItem!;
            var variant = ci.OnlineCatalogItemVariant;

            decimal unitPrice;
            string? variantLabel = null;
            string? unitLabel;

            if (variant != null && ci.OnlineCatalogItemVariantId.HasValue)
            {
                unitPrice = variant.OnlinePrice ?? catalogItem.OnlinePrice ?? catalogItem.Item?.SalesRate ?? 0;
                variantLabel = variant.ItemVariant?.Name;
                unitLabel = variant.UnitLabel;
            }
            else
            {
                unitPrice = catalogItem.OnlinePrice ?? catalogItem.Item?.SalesRate ?? 0;
                unitLabel = ResolveUnitLabel(catalogItem);
            }

            return new BuyerOrderItem
            {
                OnlineCatalogItemId = ci.OnlineCatalogItemId,
                OnlineCatalogItemVariantId = ci.OnlineCatalogItemVariantId,
                ItemName = catalogItem.OnlineName ?? catalogItem.Item?.ItemName ?? string.Empty,
                VariantLabel = variantLabel,
                UnitLabel = unitLabel,
                UnitPrice = unitPrice,
                Quantity = ci.Quantity,
                LineTotal = unitPrice * ci.Quantity
            };
        }

        /// <summary>
        /// Returns the great-circle distance in kilometers between two GPS coordinates.
        /// </summary>
        private static double HaversineKm(double lat1, double lon1, double lat2, double lon2)
        {
            const double R = 6371.0; // Earth radius in km
            var dLat = ToRad(lat2 - lat1);
            var dLon = ToRad(lon2 - lon1);
            var a = Math.Sin(dLat / 2) * Math.Sin(dLat / 2)
                  + Math.Cos(ToRad(lat1)) * Math.Cos(ToRad(lat2))
                  * Math.Sin(dLon / 2) * Math.Sin(dLon / 2);
            return R * 2 * Math.Atan2(Math.Sqrt(a), Math.Sqrt(1 - a));
        }

        private static double ToRad(double deg) => deg * Math.PI / 180.0;
    }
}
