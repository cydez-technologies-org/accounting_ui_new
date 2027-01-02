using BillingManagementSystem.Api.Services;
using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using System.Security.Claims;

namespace BillingManagementSystem.Api.Controllers
{
    /// <summary>
    /// Checkout for the storefront website. The website keeps the cart in the browser, so each call
    /// sends the cart lines; the server prices them from the catalog, checks stock, GST, the minimum
    /// order and the delivery rule, and never trusts prices from the browser.
    /// (The older BuyerCheckoutController works from the server-side cart.)
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Buyer")]
    public class StorefrontCheckoutController(
        ApplicationDbContext context,
        ShopPaymentAccounts payments,
        StorefrontPaymentService storefrontPayments) : ControllerBase
    {
        private string? GetBuyerUserId() =>
            User.FindFirstValue(ClaimTypes.NameIdentifier) ?? User.FindFirst("sub")?.Value;

        /// <summary>
        /// Review step: the order as it would be placed right now (lines, GST, delivery charge, total)
        /// and anything that stops it (out of stock, below the minimum order, address not covered…).
        /// Saves nothing. 404 when the branch's online store is off.
        /// </summary>
        [HttpPost("quote")]
        public async Task<IActionResult> Quote([FromBody] StorefrontQuoteRequestDto dto)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var (quote, error) = await BuildQuoteAsync(dto, buyerUserId);
            return error ?? Ok(quote);
        }

        /// <summary>
        /// Place order: checks everything again and starts the payment on the shop's Razorpay account.
        /// The order is created only when the payment is confirmed. 409 with the new quote when something
        /// changed since the shopper's screen was loaded; nothing is charged then.
        /// </summary>
        [HttpPost("pay")]
        public async Task<IActionResult> Pay([FromBody] StorefrontPayRequestDto dto, CancellationToken ct)
        {
            if (!ModelState.IsValid)
                return BadRequest(ModelState);

            var buyerUserId = GetBuyerUserId();
            if (string.IsNullOrWhiteSpace(buyerUserId))
                return Unauthorized(new { Message = "Buyer context not found in token." });

            var (quote, error) = await BuildQuoteAsync(dto, buyerUserId);
            if (error != null) return error;
            if (!quote!.IsValid)
                return Conflict(new { Message = "Something in your order changed. Please check it and try again.", Quote = quote });
            if (quote.TotalAmount != dto.ExpectedTotal)
                return Conflict(new { Message = $"The total is now ₹{quote.TotalAmount:0.##}. Please check your order and try again.", Quote = quote });
            if (!quote.AcceptOnlinePayment)
                return Conflict(new { Message = "This shop can't take online payments right now.", Quote = quote });
            if (quote.TotalAmount < 1)
                return BadRequest(new { Message = "The order must be at least ₹1 to pay online." });

            var account = await payments.UsableAccountAsync(dto.BranchId, ct);
            var branch = await context.Branches.AsNoTracking().Where(b => b.Id == dto.BranchId)
                .Select(b => new { b.StoreId, StoreName = context.Stores.Where(s => s.Id == b.StoreId).Select(s => s.StoreName).FirstOrDefault() })
                .FirstOrDefaultAsync(ct);
            var buyer = await context.Users.AsNoTracking().Where(u => u.Id == buyerUserId)
                .Select(u => new { u.FullName, u.PhoneNumber })
                .FirstOrDefaultAsync(ct);
            if (account == null || branch?.StoreId == null || buyer == null)
                return Conflict(new { Message = "This shop can't take online payments right now.", Quote = quote });

            var order = ToOrder(quote, dto, buyerUserId, branch.StoreId.Value, buyer.FullName, buyer.PhoneNumber);
            var payment = await storefrontPayments.StartAsync(order, account, ct);
            if (payment == null)
                return StatusCode(502, new { Message = "Couldn't start the payment. You have not been charged. Please try again in a minute." });

            return Ok(new StorefrontPayStartDto
            {
                Reference = payment.Reference,
                AlreadyPaid = payment.Status == StorefrontPaymentStatus.Paid,
                KeyId = account.KeyId,
                RazorpayOrderId = payment.RazorpayOrderId,
                AmountPaise = StorefrontPaymentService.Paise(payment.Amount),
                ShopName = branch.StoreName ?? string.Empty,
                CustomerName = buyer.FullName,
                CustomerPhone = buyer.PhoneNumber,
            });
        }

        /// <summary>
        /// Where a payment stands. While it isn't paid, each call asks Razorpay, so the website can call
        /// this right after the payment window closes and keep asking until it is Paid.
        /// </summary>
        [HttpGet("pay/{reference}")]
        public async Task<IActionResult> PayStatus(string reference, CancellationToken ct)
        {
            var buyerUserId = GetBuyerUserId();
            var payment = await context.StorefrontPayments
                .FirstOrDefaultAsync(p => p.Reference == reference && p.BuyerUserId == buyerUserId, ct);
            if (payment == null)
                return NotFound(new { Message = "Order not found." });

            await storefrontPayments.ConfirmAsync(payment, ct);

            return Ok(new StorefrontPayStatusDto
            {
                Reference = payment.Reference,
                Status = payment.Status,
                Amount = payment.Amount,
                RazorpayPaymentId = payment.RazorpayPaymentId,
                Order = payment.BuyerOrderId == null ? null : await OrderAsync(payment.BuyerOrderId.Value, ct),
            });
        }

        /// <summary>The order to create when paid. Number and times are set then, so the same cart gives the same order.</summary>
        private static BuyerOrder ToOrder(StorefrontQuoteDto quote, StorefrontPayRequestDto dto, string buyerUserId, int storeId, string? buyerName, string? buyerPhone)
        {
            var a = quote.Address;
            return new BuyerOrder
            {
                BuyerUserId = buyerUserId,
                StoreId = storeId,
                BranchId = dto.BranchId,
                PaymentMethod = StorefrontPaymentService.OnlineMethod,
                Status = BuyerOrderStatus.Pending,
                SubTotal = quote.SubTotal,
                DeliveryFee = quote.DeliveryFee,
                HandlingFee = quote.HandlingFee,
                TaxAmount = quote.TaxAmount,
                TaxIncludedAmount = quote.TaxIncludedAmount,
                TotalAmount = quote.TotalAmount,
                Fulfilment = quote.Fulfilment,
                DeliveryAreaId = quote.DeliveryAreaId,
                DeliveryMethod = quote.DeliveryMethod,
                DeliveryTimeText = quote.DeliveryTimeText,
                ReceiverName = a?.ReceiverName ?? buyerName ?? string.Empty,
                ReceiverPhone = a?.ReceiverPhone ?? buyerPhone ?? string.Empty,
                HouseFlatFloor = a?.HouseFlatFloor ?? string.Empty,
                BuildingStreet = a?.BuildingStreet,
                AreaLocality = a?.AreaLocality ?? string.Empty,
                City = a?.City,
                State = a?.State,
                Pincode = a?.Pincode,
                Latitude = a?.Latitude,
                Longitude = a?.Longitude,
                DeliveryInstructions = a?.DeliveryInstructions,
                DeliveryNote = string.IsNullOrWhiteSpace(dto.Note) ? null : dto.Note.Trim(),
                Items = quote.Lines.Select(l => new BuyerOrderItem
                {
                    OnlineCatalogItemId = l.CatalogItemId,
                    OnlineCatalogItemVariantId = l.VariantId,
                    ItemName = Cut(l.Name, 200)!,
                    VariantLabel = Cut(l.VariantLabel, 100),
                    UnitLabel = Cut(l.UnitLabel, 50),
                    UnitPrice = l.UnitPrice,
                    Quantity = l.Quantity,
                    LineTotal = l.LineTotal,
                    TaxPercent = l.TaxPercent,
                    TaxInclusive = l.TaxInclusive,
                }).ToList(),
            };
        }

        /// <summary>Fits a catalog text in the order's column: a paid order must never fail to save.</summary>
        private static string? Cut(string? text, int max) => text?.Length > max ? text[..max] : text;

        private async Task<BuyerOrderResponseDto?> OrderAsync(int id, CancellationToken ct)
        {
            var o = await context.BuyerOrders.AsNoTracking().Include(x => x.Items).FirstOrDefaultAsync(x => x.Id == id, ct);
            if (o == null) return null;
            return new BuyerOrderResponseDto
            {
                Id = o.Id,
                OrderNumber = o.OrderNumber,
                PaymentMethod = o.PaymentMethod,
                Status = o.Status.ToString(),
                SubTotal = o.SubTotal,
                DeliveryFee = o.DeliveryFee,
                HandlingFee = o.HandlingFee,
                TotalAmount = o.TotalAmount,
                TaxAmount = o.TaxAmount,
                TaxIncludedAmount = o.TaxIncludedAmount,
                Fulfilment = o.Fulfilment,
                DeliveryMethod = o.DeliveryMethod,
                DeliveryTimeText = o.DeliveryTimeText,
                ReceiverName = o.ReceiverName,
                ReceiverPhone = o.ReceiverPhone,
                DeliveryAddress = string.Join(", ", new[] { o.HouseFlatFloor, o.BuildingStreet, o.AreaLocality, o.City, o.State, o.Pincode }
                    .Where(p => !string.IsNullOrWhiteSpace(p))),
                DeliveryInstructions = o.DeliveryInstructions,
                DeliveryNote = o.DeliveryNote,
                PlacedAt = o.PlacedAt,
                Items = o.Items.Select(i => new BuyerOrderItemDto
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
                    TaxInclusive = i.TaxInclusive,
                }).ToList(),
            };
        }

        private async Task<(StorefrontQuoteDto? Quote, IActionResult? Error)> BuildQuoteAsync(StorefrontQuoteRequestDto dto, string buyerUserId)
        {
            var settings = await context.OnlineStoreSettings
                .FirstOrDefaultAsync(s => s.BranchId == dto.BranchId && s.IsOnlineStoreEnabled);
            if (settings == null)
                return (null, NotFound(new { Message = "This branch is not taking online orders." }));

            var fulfilment = string.Equals(dto.Fulfilment, BuyerOrderFulfilment.Pickup, StringComparison.OrdinalIgnoreCase)
                ? BuyerOrderFulfilment.Pickup
                : string.Equals(dto.Fulfilment, BuyerOrderFulfilment.Delivery, StringComparison.OrdinalIgnoreCase)
                    ? BuyerOrderFulfilment.Delivery
                    : null;
            if (fulfilment == null)
                return (null, BadRequest(new { Message = "Choose delivery or pickup." }));

            var quote = new StorefrontQuoteDto
            {
                Fulfilment = fulfilment,
                MinimumOrderAmount = settings.MinimumOrderAmount,
                AcceptCOD = settings.AcceptCOD,
                // The switch alone isn't enough: the branch also needs a connected Razorpay account.
                AcceptOnlinePayment = settings.AcceptOnlinePayment && await payments.CanTakeOnlinePaymentAsync(dto.BranchId),
            };

            await PriceLinesAsync(dto, quote);
            // With a line to fix, the subtotal leaves it out; "add ₹X more" would point the shopper the wrong way.
            var linesOk = quote.Lines.All(l => l.Problem == null);

            if (linesOk && quote.SubTotal < settings.MinimumOrderAmount)
                quote.Problems.Add($"The minimum order is ₹{settings.MinimumOrderAmount:0.##}. Add ₹{settings.MinimumOrderAmount - quote.SubTotal:0.##} more.");

            if (fulfilment == BuyerOrderFulfilment.Pickup)
                await AddPickupAsync(dto.BranchId, settings, quote);
            else
                await AddDeliveryAsync(dto, buyerUserId, quote, linesOk);

            quote.TotalAmount = quote.SubTotal + quote.TaxAmount + quote.DeliveryFee + quote.HandlingFee;
            quote.IsValid = linesOk && quote.Problems.Count == 0;
            return (quote, null);
        }

        /// <summary>Most of one item + option a shopper can order at once (the per-line limit of the request).</summary>
        private const int MaxQuantity = 999;

        /// <summary>
        /// Prices each line from the catalog of this branch, checks it can be ordered, and adds up the
        /// totals of the lines without a problem.
        /// </summary>
        private async Task PriceLinesAsync(StorefrontQuoteRequestDto dto, StorefrontQuoteDto quote)
        {
            // Same item + variant twice: add the quantities.
            var lines = dto.Lines
                .GroupBy(l => new { l.CatalogItemId, l.VariantId })
                .Select(g => new { g.Key.CatalogItemId, g.Key.VariantId, Quantity = g.Sum(x => x.Quantity) })
                .ToList();

            var ids = lines.Select(l => l.CatalogItemId).Distinct().ToList();
            var items = await context.OnlineCatalogItems
                .Where(c => ids.Contains(c.Id) && c.BranchId == dto.BranchId)
                .Include(c => c.Item)
                .Include(c => c.Images)
                .Include(c => c.Variants!)
                    .ThenInclude(v => v.ItemVariant)
                .AsNoTracking()
                .ToDictionaryAsync(c => c.Id);

            // Base units each line takes from the item's shared stock (Qty variants: quantity × multiplier).
            var sharedUse = new List<(StorefrontQuoteLineDto Line, OnlineCatalogItem Item, decimal BaseUnits)>();

            foreach (var l in lines)
            {
                var line = new StorefrontQuoteLineDto { CatalogItemId = l.CatalogItemId, VariantId = l.VariantId, Quantity = l.Quantity };
                quote.Lines.Add(line);

                // Off in the online catalog, or switched off in the POS item screen.
                if (!items.TryGetValue(l.CatalogItemId, out var c) || !c.IsAvailable || c.Item == null || !c.Item.IsActive)
                {
                    line.Name = c?.OnlineName ?? c?.Item?.ItemName ?? "Item no longer available";
                    SetProblem(line, QuoteProblem.Unavailable, "This item is no longer sold online. Please remove it.");
                    continue;
                }

                line.Name = c.OnlineName ?? c.Item.ItemName ?? string.Empty;
                line.ImageUrl = c.Images?.OrderBy(i => i.DisplayOrder).Select(i => i.ImageUrl).FirstOrDefault()
                    ?? (string.IsNullOrWhiteSpace(c.Item.ImageUrl) ? null : c.Item.ImageUrl);
                line.TaxInclusive = StorefrontPricing.TaxInclusive(c);

                var live = StorefrontPricing.LiveVariants(c).ToList();
                decimal multiplier = 1;
                if (l.VariantId.HasValue)
                {
                    var v = live.FirstOrDefault(x => x.Id == l.VariantId.Value);
                    if (v == null)
                    {
                        SetProblem(line, QuoteProblem.Unavailable, "This option is no longer available. Please remove it.");
                        continue;
                    }
                    line.VariantLabel = v.ItemVariant?.Name;
                    line.UnitLabel = v.UnitLabel;
                    line.UnitPrice = StorefrontPricing.Price(v);
                    line.Mrp = StorefrontPricing.Mrp(v);
                    line.Stock = StorefrontPricing.Stock(c, v);
                    line.TaxPercent = StorefrontPricing.TaxPercent(c, v);
                    multiplier = v.ItemVariant?.Multiplier > 0 ? v.ItemVariant.Multiplier : 1;
                }
                else
                {
                    if (live.Count > 0)
                    {
                        SetProblem(line, QuoteProblem.ChooseOption, "Please choose an option (size, colour…) for this item.");
                        continue;
                    }
                    line.UnitLabel = StorefrontPricing.UnitLabel(c);
                    line.UnitPrice = StorefrontPricing.Price(c);
                    line.Mrp = StorefrontPricing.Mrp(c);
                    line.Stock = StorefrontPricing.Stock(c);
                    line.TaxPercent = StorefrontPricing.TaxPercent(c);
                }

                line.LineTotal = line.UnitPrice * line.Quantity;

                if (line.UnitPrice <= 0)
                    SetProblem(line, QuoteProblem.NoPrice, "This item has no price yet. Please remove it or call the shop.");
                else if (line.Stock <= 0)
                    SetProblem(line, QuoteProblem.OutOfStock, "Out of stock now. Please remove it.");
                else if (line.Quantity > line.Stock)
                    SetProblem(line, QuoteProblem.LowStock, $"Only {line.Stock:0.##} left. Please lower the quantity.");
                else if (line.Quantity > MaxQuantity)
                    SetProblem(line, QuoteProblem.TooMany, $"You can order up to {MaxQuantity} of this at a time. Please lower the quantity.");

                // Feature variants have their own stock; everything else shares Item.Stock.
                if (line.Problem == null && !StorefrontPricing.HasOwnStock(c, l.VariantId))
                    sharedUse.Add((line, c, line.Quantity * multiplier));
            }

            // Several sizes of one item (1 kg, 500 g…) each fit on their own but can need more than the shop has together.
            foreach (var g in sharedUse.GroupBy(x => x.Item.Id))
            {
                var stock = Math.Max(0, g.First().Item.Item?.Stock ?? 0);
                if (g.Count() < 2 || g.Sum(x => x.BaseUnits) <= stock) continue;
                foreach (var x in g)
                    SetProblem(x.Line, QuoteProblem.LowStock, "The shop doesn't have enough of this item for all the options in your cart together. Please lower a quantity.");
            }

            decimal mrpTotal = 0, subTotal = 0, taxAdded = 0, taxIncluded = 0;
            foreach (var line in quote.Lines.Where(x => x.Problem == null))
            {
                subTotal += line.LineTotal;
                mrpTotal += (line.Mrp is decimal m && m > line.UnitPrice ? m : line.UnitPrice) * line.Quantity;
                var rate = line.TaxPercent / 100m;
                if (rate <= 0) continue;
                if (line.TaxInclusive) taxIncluded += line.LineTotal - line.LineTotal / (1 + rate);
                else taxAdded += line.LineTotal * rate;
            }

            quote.ItemCount = quote.Lines.Where(x => x.Problem == null).Sum(x => x.Quantity);
            quote.SubTotal = Math.Round(subTotal, 2);
            quote.MrpTotal = Math.Round(mrpTotal, 2);
            quote.Savings = Math.Round(mrpTotal - subTotal, 2);
            quote.TaxAmount = Math.Round(taxAdded, 2);
            quote.TaxIncludedAmount = Math.Round(taxIncluded, 2);
        }

        private static void SetProblem(StorefrontQuoteLineDto line, string code, string message)
        {
            line.ProblemCode = code;
            line.Problem = message;
        }

        /// <summary>StorefrontQuoteLineDto.ProblemCode values.</summary>
        private static class QuoteProblem
        {
            public const string Unavailable = "Unavailable";
            public const string ChooseOption = "ChooseOption";
            public const string NoPrice = "NoPrice";
            public const string OutOfStock = "OutOfStock";
            public const string LowStock = "LowStock";
            public const string TooMany = "TooMany";
        }

        private async Task AddPickupAsync(int branchId, OnlineStoreSettings settings, StorefrontQuoteDto quote)
        {
            if (!settings.AllowStorePickup)
            {
                quote.Problems.Add("This shop doesn't offer store pickup. Please choose delivery.");
                return;
            }
            var branch = await context.Branches.Where(b => b.Id == branchId)
                .Select(b => new { b.BranchName, b.Address, b.City, b.State, b.Pincode })
                .FirstOrDefaultAsync();
            quote.Pickup = new StorefrontPickupDto
            {
                BranchName = branch?.BranchName,
                Address = string.Join(", ", new[] { branch?.Address, branch?.City, branch?.State, branch?.Pincode }
                    .Where(p => !string.IsNullOrWhiteSpace(p))),
                ReadyText = DeliveryRules.PickupReadyText(settings.PickupReadyMinutes),
            };
            quote.DeliveryTimeText = quote.Pickup.ReadyText;
        }

        private async Task AddDeliveryAsync(StorefrontQuoteRequestDto dto, string buyerUserId, StorefrontQuoteDto quote, bool linesOk)
        {
            if (dto.AddressId == null)
            {
                quote.Problems.Add("Choose a delivery address.");
                return;
            }
            var a = await context.BuyerDeliveryAddresses.AsNoTracking()
                .FirstOrDefaultAsync(x => x.Id == dto.AddressId && x.BuyerUserId == buyerUserId);
            if (a == null)
            {
                quote.Problems.Add("That address was not found. Please choose another.");
                return;
            }
            quote.Address = new BuyerDeliveryAddressDto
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
                IsDefault = a.IsDefault,
            };

            var covering = (await context.DeliveryAreas.AsNoTracking()
                    .Where(r => r.BranchId == dto.BranchId && r.IsActive)
                    .ToListAsync())
                .Where(r => DeliveryRules.Covers(r, a.State, a.Latitude, a.Longitude))
                .ToList();

            DeliveryArea? rule;
            if (dto.DeliveryAreaId.HasValue)
            {
                rule = covering.FirstOrDefault(r => r.Id == dto.DeliveryAreaId.Value);
                if (rule == null)
                {
                    quote.Problems.Add("The delivery option you chose isn't available for this address any more. Please go back and choose again.");
                    return;
                }
            }
            else
            {
                rule = covering
                    .Where(r => quote.SubTotal >= r.MinimumOrderAmount)
                    .OrderBy(r => r.DeliveryCharge + (r.HandlingFee ?? 0))
                    .FirstOrDefault();
                if (rule == null)
                {
                    quote.Problems.Add("The shop doesn't deliver to this address. Please choose another address or store pickup.");
                    return;
                }
            }

            if (linesOk && quote.SubTotal < rule.MinimumOrderAmount)
                quote.Problems.Add($"This delivery option needs an order of ₹{rule.MinimumOrderAmount:0.##} or more.");

            quote.DeliveryAreaId = rule.Id;
            quote.DeliveryMethod = rule.DeliveryMethod;
            quote.DeliveryTimeText = DeliveryRules.TimeText(rule);
            quote.DeliveryFee = rule.DeliveryCharge;
            quote.HandlingFee = rule.HandlingFee ?? 0;
        }
    }
}
