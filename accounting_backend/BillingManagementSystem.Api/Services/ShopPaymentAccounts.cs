using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Api.Services
{
    /// <summary>
    /// Which Razorpay account takes a branch's online payments: the branch's own account if it
    /// has one, otherwise the store's default account. The "Accept online payment" switch in
    /// online store settings is checked separately by the callers.
    /// </summary>
    public class ShopPaymentAccounts(ApplicationDbContext context, PaymentSecretProtector protector)
    {
        /// <summary>
        /// The account that takes this branch's payments, whether or not its keys can be read.
        /// A branch with its own account never falls back to the store default, even when its
        /// own keys can't be read: the money must not silently go to a different account.
        /// </summary>
        public async Task<PaymentGatewayAccount?> EffectiveAccountAsync(int branchId, CancellationToken ct = default)
        {
            var storeId = await context.Branches.AsNoTracking()
                .Where(b => b.Id == branchId)
                .Select(b => b.StoreId)
                .FirstOrDefaultAsync(ct);
            if (storeId == null) return null;

            var accounts = await context.PaymentGatewayAccounts.AsNoTracking()
                .Where(a => a.StoreId == storeId && a.IsActive && (a.BranchId == branchId || a.BranchId == null))
                .ToListAsync(ct);
            return accounts.FirstOrDefault(a => a.BranchId == branchId)
                ?? accounts.FirstOrDefault(a => a.BranchId == null);
        }

        /// <summary>The branch's effective account, or null when there is none or its keys can't be read.</summary>
        public async Task<PaymentGatewayAccount?> UsableAccountAsync(int branchId, CancellationToken ct = default)
        {
            if (!protector.IsConfigured) return null;
            var account = await EffectiveAccountAsync(branchId, ct);
            return account != null && protector.Unprotect(account.KeySecretEncrypted) != null ? account : null;
        }

        public async Task<bool> CanTakeOnlinePaymentAsync(int branchId, CancellationToken ct = default) =>
            await UsableAccountAsync(branchId, ct) != null;
    }
}
