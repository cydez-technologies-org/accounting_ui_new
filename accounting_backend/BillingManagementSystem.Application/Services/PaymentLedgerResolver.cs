using BillingManagementSystem.Domain.Enums;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    internal static class PaymentLedgerResolver
    {
        internal static async Task<Ledger> GetOrCreateAsync(
            ApplicationDbContext db, string paymentMethod, int? storeId, Branch branch, string? countryCode)
        {
            var (baseTitle, groupName) = paymentMethod.ToLowerInvariant() switch
            {
                "cash" => ("Cash", "Cash-in-hand"),
                "bank" => ("Bank Account", "Bank Accounts"),
                "upi" => ("UPI", "Bank Accounts"),
                _ => (paymentMethod, "Cash-in-hand")
            };

            var branchTitle = $"{baseTitle} - {branch.BranchName}";
            var ledger = await db.Ledgers
                .FirstOrDefaultAsync(l => l.StoreId == storeId && l.BranchId == branch.Id
                    && (l.Title == branchTitle || l.Title == baseTitle));
            if (ledger != null)
                return ledger;

            var normalizedGroupName = groupName.ToLowerInvariant();
            var group = await db.AccountGroups
                .FirstOrDefaultAsync(g => (g.StoreId == storeId || g.StoreId == null)
                    && g.GroupName.ToLower() == normalizedGroupName);
            if (group == null)
            {
                group = new AccountGroup
                {
                    StoreId = storeId,
                    GroupCode = groupName.Replace(" ", "-").ToUpperInvariant(),
                    GroupName = groupName,
                    BaseGroupId = 1,
                    Category = AccountGroupCategory.Asset,
                    CreatedDate = DateTimeHelper.Now(countryCode)
                };
                db.AccountGroups.Add(group);
            }

            var maxLedgerId = await db.Ledgers
                .Where(l => l.StoreId == storeId)
                .MaxAsync(l => (int?)l.Id) ?? 0;

            ledger = new Ledger
            {
                StoreId = storeId,
                BranchId = branch.Id,
                LedgerCode = $"L{(maxLedgerId + 1):D4}",
                Title = branchTitle,
                AccountGroup = group
            };
            db.Ledgers.Add(ledger);
            await db.SaveChangesAsync();
            return ledger;
        }
    }
}
