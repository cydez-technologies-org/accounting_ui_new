using System.Security.Claims;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using BillingManagementSystem.Api.Services;
using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Controllers
{
    /// <summary>
    /// A shop connects its own Razorpay account here, so website orders are paid straight to it.
    ///
    /// - api/StorePayments/store: the store's default account, used by every branch without its own.
    /// - api/StorePayments/{branchId}: a branch's own account, which replaces the default for that branch.
    /// - api/StorePayments: overview of the default and of which account each branch uses.
    ///
    /// Only the shop's administrators can see or change it.
    /// </summary>
    [ApiController]
    [Route("api/[controller]")]
    [Authorize(Roles = "Administrator")]
    public partial class StorePaymentsController(
        ApplicationDbContext context,
        PaymentSecretProtector protector,
        ShopRazorpayClient razorpay,
        IConfiguration config) : ControllerBase
    {
        /// <summary>
        /// The webhook endpoint (/api/RazorpayWebhook/{token}) isn't built yet. Until it is, the
        /// webhook address, secret and events are not shown, so shops don't add a webhook that
        /// fails and gets switched off by Razorpay. Tokens and secrets are still created and kept.
        /// </summary>
        private static readonly bool WebhookEndpointLive = false;

        /// <summary>Razorpay webhook events the shop ticks when adding the webhook.</summary>
        public static readonly string[] WebhookEvents =
            ["payment.captured", "payment.failed", "order.paid", "refund.processed", "refund.failed"];

        private const string ServerNotReadyMessage =
            "Online payments can't be set up on this server yet. Please contact support.";

        private const string ConcurrentSaveMessage =
            "The payment settings were just changed from another device. Please try again.";

        [GeneratedRegex("^rzp_(test|live)_[A-Za-z0-9]{6,40}$")]
        private static partial Regex KeyIdPattern();

        private int? GetStoreId() =>
            int.TryParse(User.FindFirst("StoreId")?.Value, out var id) ? id : null;

        // ════════════════════════════════════════════
        //  OVERVIEW
        // ════════════════════════════════════════════

        /// <summary>The store default, and for every branch which account takes its payments.</summary>
        [HttpGet]
        public async Task<IActionResult> Overview()
        {
            var storeId = GetStoreId();
            if (storeId == null) return Unauthorized(new { Message = "Store not found in token." });

            var accounts = await context.PaymentGatewayAccounts.AsNoTracking()
                .Where(a => a.StoreId == storeId && a.IsActive)
                .ToListAsync();
            var storeDefault = accounts.FirstOrDefault(a => a.BranchId == null);
            var branches = await context.Branches.AsNoTracking()
                .Where(b => b.StoreId == storeId)
                .OrderBy(b => b.BranchName)
                .Select(b => new { b.Id, b.BranchName })
                .ToListAsync();
            var acceptOnline = (await context.OnlineStoreSettings.AsNoTracking()
                    .Where(s => s.StoreId == storeId)
                    .Select(s => new { s.BranchId, s.AcceptOnlinePayment })
                    .ToListAsync())
                .GroupBy(s => s.BranchId)
                .ToDictionary(g => g.Key, g => g.First().AcceptOnlinePayment);

            return Ok(new PaymentOverviewDto
            {
                StoreDefault = await BuildSettingsAsync(storeId.Value, null),
                Branches = branches.Select(b =>
                {
                    var own = accounts.FirstOrDefault(a => a.BranchId == b.Id);
                    var effective = own ?? storeDefault;
                    var accept = acceptOnline.GetValueOrDefault(b.Id);
                    return new BranchPaymentSummaryDto
                    {
                        BranchId = b.Id,
                        BranchName = b.BranchName,
                        Source = own != null ? PaymentAccountSource.Branch
                            : storeDefault != null ? PaymentAccountSource.StoreDefault
                            : PaymentAccountSource.None,
                        KeyId = effective?.KeyId,
                        Mode = effective == null ? null : effective.IsLiveMode ? "Live" : "Test",
                        AcceptOnlinePayment = accept,
                        OnlinePaymentReady = accept && effective != null && Readable(effective.KeySecretEncrypted),
                    };
                }).ToList(),
            });
        }

        // ════════════════════════════════════════════
        //  STORE DEFAULT ACCOUNT
        // ════════════════════════════════════════════

        [HttpGet("store")]
        public Task<IActionResult> GetStoreDefault() => GetAsync(null);

        [HttpPut("store")]
        public Task<IActionResult> ConnectStoreDefault([FromBody] ConnectRazorpayDto dto, CancellationToken ct) =>
            ConnectAsync(null, dto, ct);

        [HttpPost("store/check")]
        public Task<IActionResult> CheckStoreDefault(CancellationToken ct) => CheckAsync(null, ct);

        [HttpPost("store/webhook/regenerate")]
        public Task<IActionResult> RegenerateStoreDefaultWebhook(CancellationToken ct) => RegenerateWebhookAsync(null, ct);

        /// <summary>Branches without their own account can no longer take online payments after this.</summary>
        [HttpDelete("store")]
        public Task<IActionResult> DisconnectStoreDefault(CancellationToken ct) => DisconnectAsync(null, ct);

        // ════════════════════════════════════════════
        //  BRANCH'S OWN ACCOUNT
        // ════════════════════════════════════════════

        [HttpGet("{branchId:int}")]
        public Task<IActionResult> GetBranch(int branchId) => GetAsync(branchId);

        [HttpPut("{branchId:int}")]
        public Task<IActionResult> ConnectBranch(int branchId, [FromBody] ConnectRazorpayDto dto, CancellationToken ct) =>
            ConnectAsync(branchId, dto, ct);

        [HttpPost("{branchId:int}/check")]
        public Task<IActionResult> CheckBranch(int branchId, CancellationToken ct) => CheckAsync(branchId, ct);

        [HttpPost("{branchId:int}/webhook/regenerate")]
        public Task<IActionResult> RegenerateBranchWebhook(int branchId, CancellationToken ct) => RegenerateWebhookAsync(branchId, ct);

        /// <summary>The branch goes back to the store's default account, if there is one.</summary>
        [HttpDelete("{branchId:int}")]
        public Task<IActionResult> DisconnectBranch(int branchId, CancellationToken ct) => DisconnectAsync(branchId, ct);

        // ════════════════════════════════════════════
        //  SHARED: branchId null = store default
        // ════════════════════════════════════════════

        private async Task<IActionResult> GetAsync(int? branchId)
        {
            var (storeId, error) = await ScopeAsync(branchId);
            if (error != null) return error;
            return Ok(await BuildSettingsAsync(storeId, branchId));
        }

        /// <summary>Connect or update the keys. Razorpay is asked to accept them first.</summary>
        private async Task<IActionResult> ConnectAsync(int? branchId, ConnectRazorpayDto dto, CancellationToken ct)
        {
            var (storeId, error) = await ScopeAsync(branchId);
            if (error != null) return error;
            if (!protector.IsConfigured) return StatusCode(503, new { Message = ServerNotReadyMessage });

            var keyId = dto.KeyId.Trim();
            var keySecret = dto.KeySecret.Trim();
            if (!KeyIdPattern().IsMatch(keyId))
                return BadRequest(new { Message = "The Key ID should look like rzp_live_XXXXXXXXXXXXXX (or rzp_test_… for testing)." });
            if (keySecret.Length < 10 || keySecret.Any(char.IsWhiteSpace))
                return BadRequest(new { Message = "The Key Secret doesn't look right. Copy it again from Razorpay." });

            switch (await razorpay.CheckKeysAsync(keyId, keySecret, ct))
            {
                case ShopRazorpayClient.KeyCheck.Rejected:
                    return BadRequest(new
                    {
                        Message = "Razorpay didn't accept these keys. Copy the Key ID and Key Secret again from " +
                                  "Razorpay Dashboard → Account & Settings → API Keys."
                    });
                case ShopRazorpayClient.KeyCheck.Unreachable:
                    return StatusCode(502, new { Message = "Couldn't reach Razorpay to check the keys. Please try again in a minute." });
            }

            var now = DateTimeHelper.IndianNow;
            string? newWebhookSecret = null;
            try
            {
                await using var tx = await context.Database.BeginTransactionAsync(ct);
                var current = await context.PaymentGatewayAccounts
                    .FirstOrDefaultAsync(a => a.StoreId == storeId && a.BranchId == branchId && a.IsActive, ct);

                if (current != null && current.KeyId == keyId)
                {
                    // Same account, new or same secret (e.g. the shop regenerated its keys): keep the webhook.
                    current.KeySecretEncrypted = protector.Protect(keySecret);
                    current.KeySecretLast4 = keySecret[^4..];
                    current.VerifiedAt = now;
                    current.UpdatedAt = now;
                    current.UpdatedByUserId = UserId();
                    // The server's encryption key changed: the old webhook secret is unreadable, so make a new one.
                    if (!Readable(current.WebhookSecretEncrypted))
                        newWebhookSecret = await NewWebhookForAccountAsync(storeId, keyId, current, ct);
                }
                else
                {
                    // Retire the old account first: only one active account per store default / branch.
                    if (current != null)
                    {
                        current.IsActive = false;
                        current.DisconnectedAt = now;
                        current.UpdatedAt = now;
                        await context.SaveChangesAsync(ct);
                    }

                    var account = new PaymentGatewayAccount
                    {
                        StoreId = storeId,
                        BranchId = branchId,
                        Provider = PaymentGatewayProvider.Razorpay,
                        KeyId = keyId,
                        KeySecretEncrypted = protector.Protect(keySecret),
                        KeySecretLast4 = keySecret[^4..],
                        IsLiveMode = keyId.StartsWith("rzp_live_"),
                        IsActive = true,
                        VerifiedAt = now,
                        UpdatedByUserId = UserId(),
                        CreatedAt = now,
                        UpdatedAt = now,
                    };

                    var shared = await ReadableWebhookAsync(storeId, keyId, ct);
                    if (shared != null)
                    {
                        account.WebhookToken = shared.Value.Token;
                        account.WebhookSecretEncrypted = shared.Value.SecretEncrypted;
                    }
                    else
                    {
                        newWebhookSecret = await NewWebhookForAccountAsync(storeId, keyId, account, ct);
                    }
                    context.PaymentGatewayAccounts.Add(account);
                }

                await context.SaveChangesAsync(ct);
                await tx.CommitAsync(ct);
            }
            catch (DbUpdateException)
            {
                // Two saves at once: the second breaks the one-active-account index.
                return Conflict(new { Message = ConcurrentSaveMessage });
            }

            return Ok(await BuildSettingsAsync(storeId, branchId, newWebhookSecret));
        }

        /// <summary>Ask Razorpay again whether the saved keys still work (e.g. after the shop regenerated them).</summary>
        private async Task<IActionResult> CheckAsync(int? branchId, CancellationToken ct)
        {
            var (storeId, error) = await ScopeAsync(branchId);
            if (error != null) return error;
            if (!protector.IsConfigured) return StatusCode(503, new { Message = ServerNotReadyMessage });

            var account = await context.PaymentGatewayAccounts
                .FirstOrDefaultAsync(a => a.StoreId == storeId && a.BranchId == branchId && a.IsActive, ct);
            if (account == null) return NotFound(new { Message = NotConnectedMessage(branchId) });

            var secret = protector.Unprotect(account.KeySecretEncrypted);
            if (secret == null)
                return Conflict(new { Message = "The saved keys can't be read any more. Please enter your Razorpay keys again." });

            switch (await razorpay.CheckKeysAsync(account.KeyId, secret, ct))
            {
                case ShopRazorpayClient.KeyCheck.Rejected:
                    return BadRequest(new
                    {
                        Message = "Razorpay no longer accepts the saved keys. They may have been regenerated: " +
                                  "enter the new Key ID and Key Secret."
                    });
                case ShopRazorpayClient.KeyCheck.Unreachable:
                    return StatusCode(502, new { Message = "Couldn't reach Razorpay. Please try again in a minute." });
            }

            account.VerifiedAt = DateTimeHelper.IndianNow;
            await context.SaveChangesAsync(ct);
            return Ok(await BuildSettingsAsync(storeId, branchId));
        }

        /// <summary>
        /// New webhook secret (and address) for the Razorpay account. The secret is shown only in
        /// this response; afterwards the app shows that one is set, never the secret itself.
        /// The store default and branches using the same account get the new webhook too.
        /// </summary>
        private async Task<IActionResult> RegenerateWebhookAsync(int? branchId, CancellationToken ct)
        {
            var (storeId, error) = await ScopeAsync(branchId);
            if (error != null) return error;
            if (!WebhookEndpointLive)
                return Conflict(new { Message = "Webhook setup isn't available yet." });
            if (!protector.IsConfigured) return StatusCode(503, new { Message = ServerNotReadyMessage });

            var account = await context.PaymentGatewayAccounts
                .FirstOrDefaultAsync(a => a.StoreId == storeId && a.BranchId == branchId && a.IsActive, ct);
            if (account == null) return NotFound(new { Message = NotConnectedMessage(branchId) });

            var secret = await NewWebhookForAccountAsync(storeId, account.KeyId, account, ct);
            account.UpdatedAt = DateTimeHelper.IndianNow;
            account.UpdatedByUserId = UserId();
            try
            {
                await context.SaveChangesAsync(ct);
            }
            catch (DbUpdateException)
            {
                return Conflict(new { Message = ConcurrentSaveMessage });
            }
            return Ok(await BuildSettingsAsync(storeId, branchId, secret));
        }

        /// <summary>
        /// Disconnect. The account row is kept, so payments already started can still be
        /// confirmed and refunded.
        /// </summary>
        private async Task<IActionResult> DisconnectAsync(int? branchId, CancellationToken ct)
        {
            var (storeId, error) = await ScopeAsync(branchId);
            if (error != null) return error;

            var account = await context.PaymentGatewayAccounts
                .FirstOrDefaultAsync(a => a.StoreId == storeId && a.BranchId == branchId && a.IsActive, ct);
            if (account != null)
            {
                var now = DateTimeHelper.IndianNow;
                account.IsActive = false;
                account.DisconnectedAt = now;
                account.UpdatedAt = now;
                account.UpdatedByUserId = UserId();
                try
                {
                    await context.SaveChangesAsync(ct);
                }
                catch (DbUpdateConcurrencyException)
                {
                    // Already disconnected or replaced from another device: the settings below show the result.
                }
            }
            return Ok(await BuildSettingsAsync(storeId, branchId));
        }

        /// <summary>
        /// Settings of the store default (branchId null) or of a branch. For a branch, also shows
        /// whether it falls back to the store default and whether customers can pay online there.
        /// </summary>
        /// <param name="newWebhookSecret">Only when this request created the webhook secret: the one time it is shown.</param>
        private async Task<PaymentSettingsDto> BuildSettingsAsync(int storeId, int? branchId, string? newWebhookSecret = null)
        {
            var accounts = await context.PaymentGatewayAccounts.AsNoTracking()
                .Where(a => a.StoreId == storeId && a.IsActive && (a.BranchId == null || a.BranchId == branchId))
                .ToListAsync();
            var account = accounts.FirstOrDefault(a => a.BranchId == branchId);
            var storeDefault = accounts.FirstOrDefault(a => a.BranchId == null);
            var effective = branchId == null ? account : account ?? storeDefault;

            var dto = new PaymentSettingsDto
            {
                Scope = branchId == null ? PaymentAccountSource.StoreDefault : PaymentAccountSource.Branch,
                BranchId = branchId,
                ServerReady = protector.IsConfigured,
            };

            if (!protector.IsConfigured)
                dto.Warnings.Add(ServerNotReadyMessage);

            var acceptOnline = true;
            if (branchId != null)
            {
                acceptOnline = await context.OnlineStoreSettings.AsNoTracking()
                    .Where(s => s.BranchId == branchId)
                    .Select(s => (bool?)s.AcceptOnlinePayment)
                    .FirstOrDefaultAsync() ?? false;
                dto.AcceptOnlinePayment = acceptOnline;

                if (account == null && storeDefault != null)
                {
                    dto.UsesStoreDefault = true;
                    dto.StoreDefaultKeyId = storeDefault.KeyId;
                    dto.StoreDefaultMode = storeDefault.IsLiveMode ? "Live" : "Test";
                }
            }

            if (account != null)
            {
                dto.Connected = true;
                dto.KeyId = account.KeyId;
                dto.KeySecretMasked = "••••" + account.KeySecretLast4;
                dto.Mode = account.IsLiveMode ? "Live" : "Test";
                dto.VerifiedAt = account.VerifiedAt;
            }

            var effectiveReadable = effective != null && Readable(effective.KeySecretEncrypted);
            dto.OnlinePaymentReady = effectiveReadable && acceptOnline;

            if (effective == null)
            {
                dto.Warnings.Add(branchId == null
                    ? "No default account yet. Branches without their own account can't take online payments."
                    : "No Razorpay account: connect one for this branch, or set the store's default account.");
            }
            else
            {
                var whose = effective == storeDefault && branchId != null ? "store's default account" : "saved keys";
                if (protector.IsConfigured && !effectiveReadable)
                    dto.Warnings.Add(effective == storeDefault && branchId != null
                        ? "The store's default account keys can't be read any more. Please enter them again."
                        : "The saved keys can't be read any more. Please enter your Razorpay keys again.");
                if (!effective.IsLiveMode)
                    dto.Warnings.Add($"Test mode ({whose}): no real money is collected. Connect live keys before taking real orders.");
            }

            if (branchId != null && !acceptOnline)
                dto.Warnings.Add("\"Accept online payment\" is off in online store settings, so customers can't pay online yet.");

            // The webhook is set up on the account the shop is looking at, not on the fallback.
            if (WebhookEndpointLive && account != null)
            {
                dto.WebhookEvents = WebhookEvents.ToList();
                dto.WebhookUrl = WebhookUrl(account.WebhookToken);
                dto.WebhookSecret = newWebhookSecret;
                dto.WebhookSecretSet = Readable(account.WebhookSecretEncrypted);
                dto.LastWebhookAt = account.LastWebhookAt;

                if (dto.WebhookUrl == null)
                    dto.Warnings.Add("The webhook address isn't configured on this server yet. Please contact support.");
                else if (account.LastWebhookAt == null)
                    dto.Warnings.Add("Add the webhook in Razorpay (address, secret and events below), so payments are confirmed " +
                                     "even when a customer closes the page right after paying.");
            }

            return dto;
        }

        /// <summary>
        /// The webhook belongs to the Razorpay account, not the branch: the store default and
        /// branches that use (or used) the same Key ID share it, so the shop adds the webhook in
        /// Razorpay only once. Returns the first one this server can still read.
        /// </summary>
        private async Task<(string Token, string SecretEncrypted)?> ReadableWebhookAsync(int storeId, string keyId, CancellationToken ct)
        {
            var rows = await context.PaymentGatewayAccounts.AsNoTracking()
                .Where(a => a.StoreId == storeId && a.KeyId == keyId)
                .OrderByDescending(a => a.IsActive).ThenByDescending(a => a.Id)
                .Select(a => new { a.WebhookToken, a.WebhookSecretEncrypted })
                .ToListAsync(ct);
            var readable = rows.FirstOrDefault(r => Readable(r.WebhookSecretEncrypted));
            return readable == null ? null : (readable.WebhookToken, readable.WebhookSecretEncrypted);
        }

        /// <summary>
        /// Makes a new webhook token and secret for a Razorpay account and gives it to every row of
        /// this store with that Key ID (store default, branches, and older rows kept for past
        /// payments), so the account keeps exactly one webhook. Returns the new secret, to show once.
        /// </summary>
        private async Task<string> NewWebhookForAccountAsync(int storeId, string keyId, PaymentGatewayAccount target, CancellationToken ct)
        {
            var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            var secret = Convert.ToBase64String(RandomNumberGenerator.GetBytes(24))
                .Replace("+", "").Replace("/", "").Replace("=", "");
            var secretEncrypted = protector.Protect(secret);

            var siblings = await context.PaymentGatewayAccounts
                .Where(a => a.StoreId == storeId && a.KeyId == keyId)
                .ToListAsync(ct);
            foreach (var row in siblings.Append(target).Distinct())
            {
                row.WebhookToken = token;
                row.WebhookSecretEncrypted = secretEncrypted;
            }
            return secret;
        }

        /// <summary>
        /// Public webhook address, from Payments:PublicApiUrl (e.g. https://api.interface360.in).
        /// Never built from the request's Host: behind the proxy that can be an internal address,
        /// and clients can set it to anything. Null when the setting is missing.
        /// </summary>
        private string? WebhookUrl(string token)
        {
            var baseUrl = config["Payments:PublicApiUrl"];
            if (string.IsNullOrWhiteSpace(baseUrl) || !Uri.TryCreate(baseUrl, UriKind.Absolute, out _))
                return null;
            return $"{baseUrl.TrimEnd('/')}/api/RazorpayWebhook/{token}";
        }

        /// <summary>Store from the token; for a branch, also checks that the branch belongs to it.</summary>
        private async Task<(int StoreId, IActionResult? Error)> ScopeAsync(int? branchId)
        {
            var storeId = GetStoreId();
            if (storeId == null) return (0, Unauthorized(new { Message = "Store not found in token." }));
            if (branchId != null && !await context.Branches.AnyAsync(b => b.Id == branchId && b.StoreId == storeId))
                return (0, NotFound(new { Message = "Branch not found." }));
            return (storeId.Value, null);
        }

        private static string NotConnectedMessage(int? branchId) => branchId == null
            ? "No default Razorpay account is connected for this store."
            : "This branch has no Razorpay account of its own.";

        private bool Readable(string encrypted) => protector.IsConfigured && protector.Unprotect(encrypted) != null;

        private string? UserId() => User.FindFirstValue(ClaimTypes.NameIdentifier);
    }
}
