using System.Security.Cryptography;
using System.Text.Json;
using BillingManagementSystem.Api.Hubs;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Services
{
    /// <summary>
    /// Online payment for website orders: starts a payment on the shop's Razorpay account and turns it
    /// into an order once Razorpay itself says the full amount was received. What the browser reports is
    /// never enough. Confirming twice (page, status check and background check at once) makes one order.
    /// </summary>
    public class StorefrontPaymentService(
        ApplicationDbContext context,
        PaymentSecretProtector protector,
        ShopRazorpayClient razorpay,
        IHubContext<OrderHub> orderHub,
        ILogger<StorefrontPaymentService> logger)
    {
        /// <summary>BuyerOrder.PaymentMethod of orders paid here.</summary>
        public const string OnlineMethod = "Online";

        /// <summary>UPI payments can be confirmed late, so unpaid attempts are checked for this long.</summary>
        private static readonly TimeSpan CheckFor = TimeSpan.FromDays(3);

        /// <summary>The same order tried again within this time continues the same payment, so it can't be paid twice.</summary>
        private static readonly TimeSpan ReuseFor = TimeSpan.FromMinutes(30);

        public static long Paise(decimal amount) => (long)Math.Round(amount * 100m, MidpointRounding.AwayFromZero);

        /// <summary>
        /// Starts (or continues) the payment for this order. Null when Razorpay can't be reached or refuses.
        /// The result can already be Paid: the shopper paid, lost the page and tried again.
        /// </summary>
        public async Task<StorefrontPayment?> StartAsync(BuyerOrder order, PaymentGatewayAccount account, CancellationToken ct)
        {
            var secret = protector.Unprotect(account.KeySecretEncrypted);
            if (secret == null) return null;

            var json = JsonSerializer.Serialize(order);
            var now = DateTimeHelper.IndianNow;
            var since = now - ReuseFor;
            var open = (await context.StorefrontPayments
                    .Where(p => p.BuyerUserId == order.BuyerUserId && p.BranchId == order.BranchId
                        && p.GatewayAccountId == account.Id && p.Status == StorefrontPaymentStatus.Created && p.CreatedAt >= since)
                    .OrderByDescending(p => p.Id)
                    .ToListAsync(ct))
                .FirstOrDefault(p => p.OrderJson == json);
            if (open != null)
            {
                await ConfirmAsync(open, ct);
                return open;
            }

            var reference = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant();
            var razorpayOrderId = await razorpay.CreateOrderAsync(account.KeyId, secret, Paise(order.TotalAmount), reference, ct);
            if (razorpayOrderId == null) return null;

            var payment = new StorefrontPayment
            {
                Reference = reference,
                BuyerUserId = order.BuyerUserId,
                StoreId = order.StoreId,
                BranchId = order.BranchId,
                GatewayAccountId = account.Id,
                RazorpayOrderId = razorpayOrderId,
                Amount = order.TotalAmount,
                OrderJson = json,
                CreatedAt = now,
                NextCheckAt = now.AddMinutes(2),
            };
            context.StorefrontPayments.Add(payment);
            await context.SaveChangesAsync(ct);
            return payment;
        }

        /// <summary>
        /// Asks Razorpay whether the payment was received and, if so, creates the order.
        /// Returns true when it is paid. Safe to call any number of times.
        /// </summary>
        public async Task<bool> ConfirmAsync(StorefrontPayment payment, CancellationToken ct)
        {
            if (payment.Status == StorefrontPaymentStatus.Paid) return true;

            var account = await context.PaymentGatewayAccounts.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == payment.GatewayAccountId, ct);
            var secret = account == null ? null : protector.Unprotect(account.KeySecretEncrypted);
            if (account == null || secret == null)
            {
                logger.LogError("Storefront payment {Reference}: the keys it was started with can't be read", payment.Reference);
                return false;
            }

            var amount = Paise(payment.Amount);
            var received = (await razorpay.OrderPaymentsAsync(account.KeyId, secret, payment.RazorpayOrderId, ct))?
                .Where(p => p.Amount == amount && p.Currency == "INR")
                .ToList();
            if (received == null) return false;

            var captured = received.FirstOrDefault(p => p.Status == "captured");
            if (captured == null)
            {
                // Accounts set to manual capture: money is only blocked until it is captured.
                var authorized = received.FirstOrDefault(p => p.Status == "authorized");
                if (authorized == null || !await razorpay.CaptureAsync(account.KeyId, secret, authorized.Id, amount, ct)) return false;
                captured = authorized;
            }

            // The money is in: finish even if the shopper's browser has gone.
            await CreateOrderAsync(payment, captured.Id);
            return true;
        }

        private async Task CreateOrderAsync(StorefrontPayment payment, string razorpayPaymentId)
        {
            var now = DateTimeHelper.IndianNow;
            BuyerOrder? order = null;
            await using (var tx = await context.Database.BeginTransactionAsync())
            {
                // Only one caller gets past this; the others wait for its commit and then match no row.
                var claimed = await context.StorefrontPayments
                    .Where(p => p.Id == payment.Id && p.Status != StorefrontPaymentStatus.Paid)
                    .ExecuteUpdateAsync(s => s
                        .SetProperty(p => p.Status, StorefrontPaymentStatus.Paid)
                        .SetProperty(p => p.RazorpayPaymentId, razorpayPaymentId)
                        .SetProperty(p => p.PaidAt, now));
                if (claimed == 1)
                {
                    order = JsonSerializer.Deserialize<BuyerOrder>(payment.OrderJson)!;
                    order.OrderNumber = $"ORD-{payment.BranchId}-{now:yyyyMMdd}-{payment.Id}";
                    order.PlacedAt = now;
                    order.UpdatedAt = now;
                    context.BuyerOrders.Add(order);
                    await context.SaveChangesAsync();
                    await context.StorefrontPayments.Where(p => p.Id == payment.Id)
                        .ExecuteUpdateAsync(s => s.SetProperty(p => p.BuyerOrderId, order.Id));
                }
                await tx.CommitAsync();
            }
            await context.Entry(payment).ReloadAsync();
            if (order == null) return;

            logger.LogInformation("Storefront payment {Reference} received, order {OrderNumber} created", payment.Reference, order.OrderNumber);
            try
            {
                await orderHub.Clients.Group($"branch-{order.BranchId}").SendAsync("NewOrder", new
                {
                    orderId = order.Id,
                    orderNumber = order.OrderNumber,
                    buyerName = order.ReceiverName,
                    buyerPhone = order.ReceiverPhone,
                    totalAmount = order.TotalAmount,
                    itemCount = order.Items.Count,
                    placedAt = order.PlacedAt
                });
            }
            catch (Exception e)
            {
                // The order is saved and shows in the shop's list; only the live alert failed.
                logger.LogWarning(e, "New order alert failed for {OrderNumber}", order.OrderNumber);
            }
        }

        /// <summary>
        /// Checks payments nobody is waiting for any more (page closed, connection lost, late UPI),
        /// often at first and then less and less.
        /// </summary>
        public async Task CheckDueAsync(CancellationToken ct)
        {
            var now = DateTimeHelper.IndianNow;
            var due = await context.StorefrontPayments
                .Where(p => p.Status == StorefrontPaymentStatus.Created && p.NextCheckAt <= now)
                .OrderBy(p => p.NextCheckAt)
                .Take(50)
                .ToListAsync(ct);
            foreach (var payment in due)
            {
                try
                {
                    if (await ConfirmAsync(payment, ct)) continue;
                    var age = now - payment.CreatedAt;
                    var wait = TimeSpan.FromMinutes(Math.Max(2, age.TotalMinutes / 2));
                    var status = age > CheckFor ? StorefrontPaymentStatus.Expired : StorefrontPaymentStatus.Created;
                    // Only while still unpaid: the shopper's page may have confirmed it meanwhile.
                    await context.StorefrontPayments
                        .Where(p => p.Id == payment.Id && p.Status == StorefrontPaymentStatus.Created)
                        .ExecuteUpdateAsync(s => s
                            .SetProperty(p => p.NextCheckAt, now + wait)
                            .SetProperty(p => p.Status, status), ct);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    logger.LogError(e, "Checking storefront payment {Reference} failed", payment.Reference);
                    context.ChangeTracker.Clear();
                }
            }
        }
    }

    /// <summary>Runs <see cref="StorefrontPaymentService.CheckDueAsync"/> every minute.</summary>
    public class StorefrontPaymentBackgroundService(IServiceProvider services, ILogger<StorefrontPaymentBackgroundService> logger) : BackgroundService
    {
        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            using var timer = new PeriodicTimer(TimeSpan.FromMinutes(1));
            try
            {
                while (await timer.WaitForNextTickAsync(stoppingToken))
                {
                    try
                    {
                        using var scope = services.CreateScope();
                        await scope.ServiceProvider.GetRequiredService<StorefrontPaymentService>().CheckDueAsync(stoppingToken);
                    }
                    catch (Exception e) when (e is not OperationCanceledException)
                    {
                        logger.LogError(e, "Storefront payment check failed");
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Server is stopping.
            }
        }
    }
}
