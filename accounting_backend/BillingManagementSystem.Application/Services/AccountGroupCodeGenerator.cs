using System.Linq;
using System.Threading.Tasks;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

namespace BillingManagementSystem.Application.Services
{
    /// <summary>
    /// Generates the next "GRPnnn" account group code for a store.
    /// Uses the highest numeric GRP code in the store rather than the most recently
    /// inserted group, because stores also hold groups with non-numeric codes
    /// (GRPEMP, SUPPLIER, VENDOR, DIRECT-INCOME, ...) and seeded codes that are
    /// not in insertion order (GRP004, GRP003, GRP011, GRP012).
    /// </summary>
    public static class AccountGroupCodeGenerator
    {
        public static async Task<string> GetNextCodeAsync(ApplicationDbContext db, int? storeId)
        {
            var codes = await db.AccountGroups
                .Where(g => g.StoreId == storeId && g.GroupCode.StartsWith("GRP"))
                .Select(g => g.GroupCode)
                .ToListAsync();

            var max = codes
                .Select(c => int.TryParse(c.Substring(3), out var n) ? n : 0)
                .DefaultIfEmpty(0)
                .Max();

            return $"GRP{max + 1:D3}";
        }
    }
}
