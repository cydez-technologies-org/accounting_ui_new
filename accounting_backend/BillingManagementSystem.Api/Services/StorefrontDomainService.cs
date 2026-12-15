using System.Data.Common;
using System.Text;
using System.Text.RegularExpressions;
using BillingManagementSystem.Application.Dtos.OnlineStore;
using BillingManagementSystem.Domain.Helpers;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Caching.Memory;

namespace BillingManagementSystem.Api.Services
{
    /// <summary>
    /// Website addresses of online storefronts: which host belongs to which store and branch.
    ///
    /// Hosts are stored in full and matched exactly (never split on the hyphen: store names contain hyphens).
    /// The set of known hosts and each resolved shop are cached in memory for a few minutes and dropped
    /// when an address or the store's online settings change.
    ///
    /// Configuration (optional, appsettings): Storefront:BaseDomain (default "interface360.in"),
    /// Storefront:ReservedSubdomains (extra names to block, added to the built-in list).
    /// </summary>
    public partial class StorefrontDomainService(ApplicationDbContext db, IMemoryCache cache, IConfiguration config, ILogger<StorefrontDomainService> logger)
    {
        private const string HostsCacheKey = "storefront:hosts";
        private static readonly TimeSpan CacheDuration = TimeSpan.FromMinutes(5);

        private static readonly HashSet<string> BuiltInReserved = new(StringComparer.OrdinalIgnoreCase)
        {
            "www", "web", "api", "admin", "app", "apps", "shops", "shop", "store", "stores",
            "mail", "email", "smtp", "imap", "pop", "ftp", "ns1", "ns2", "mx",
            "cdn", "static", "assets", "uploads", "files", "media", "images",
            "dev", "uat", "test", "staging", "demo", "sandbox", "beta",
            "support", "help", "status", "docs", "blog", "login", "account", "accounts",
            "billing", "pay", "payment", "payments", "superadmin", "interface360",
        };

        public string BaseDomain =>
            NormalizeHost(config["Storefront:BaseDomain"]) is { Length: > 0 } d ? d : "interface360.in";

        // ════════════════════════════════════════════
        //  HOST LOOKUP (public storefront, middleware)
        // ════════════════════════════════════════════

        /// <summary>Lowercase, no port, no trailing dot. Returns "" for empty input.</summary>
        public static string NormalizeHost(string? host)
        {
            if (string.IsNullOrWhiteSpace(host)) return string.Empty;
            var h = host.Trim().ToLowerInvariant();
            // Strip a port, but leave IPv6 literals ("[::1]") alone.
            var colon = h.LastIndexOf(':');
            if (colon > 0 && !h.EndsWith(']') && h.IndexOf(':') == colon) h = h[..colon];
            return h.TrimEnd('.');
        }

        /// <summary>True when the host is a verified storefront address.</summary>
        public async Task<bool> IsStorefrontHostAsync(string? host)
        {
            var h = NormalizeHost(host);
            return h.Length > 0 && (await GetHostsAsync()).Contains(h);
        }

        /// <summary>
        /// The shop for a storefront host, or null when the host is unknown, unverified,
        /// or its store or branch is not taking online orders.
        /// </summary>
        public async Task<ResolvedShopDto?> ResolveAsync(string? host)
        {
            var h = NormalizeHost(host);
            // Checking the known-host set first keeps the per-host cache bounded to real addresses.
            if (h.Length == 0 || !(await GetHostsAsync()).Contains(h)) return null;

            var key = ShopCacheKey(h);
            if (cache.TryGetValue(key, out CachedShop? cached) && cached != null) return cached.Shop;

            var shop = await LoadShopAsync(h);
            cache.Set(key, new CachedShop(shop), CacheDuration);
            return shop;
        }

        /// <summary>Drop cached lookups for every address of a store, e.g. after its online settings change.</summary>
        public async Task InvalidateStoreAsync(int storeId)
        {
            var hosts = await db.StorefrontDomains.AsNoTracking()
                .Where(d => d.StoreId == storeId)
                .Select(d => d.Host)
                .ToListAsync();
            Invalidate(hosts);
        }

        private void Invalidate(IEnumerable<string> hosts)
        {
            cache.Remove(HostsCacheKey);
            foreach (var h in hosts) cache.Remove(ShopCacheKey(h));
        }

        private async Task<HashSet<string>> GetHostsAsync()
        {
            if (cache.TryGetValue(HostsCacheKey, out HashSet<string>? cached) && cached != null) return cached;

            HashSet<string> hosts;
            var duration = CacheDuration;
            try
            {
                var list = await db.StorefrontDomains.AsNoTracking()
                    .Where(d => d.IsVerified)
                    .Select(d => d.Host)
                    .ToListAsync();
                hosts = new HashSet<string>(list, StringComparer.Ordinal);
            }
            catch (Exception ex) when (ex is DbException or InvalidOperationException)
            {
                // Most likely the StorefrontDomains migration has not been applied on this server yet.
                // The middleware calls this on every request, so fail soft: no storefront hosts, retry in a minute.
                logger.LogWarning(ex, "Could not load storefront hosts; treating as none. Has the StorefrontDomains migration been applied?");
                hosts = new HashSet<string>();
                duration = TimeSpan.FromMinutes(1);
            }

            cache.Set(HostsCacheKey, hosts, duration);
            return hosts;
        }

        private async Task<ResolvedShopDto?> LoadShopAsync(string host)
        {
            var domain = await db.StorefrontDomains.AsNoTracking()
                .FirstOrDefaultAsync(d => d.Host == host && d.IsVerified);
            if (domain == null) return null;

            var store = await db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == domain.StoreId);
            if (store == null) return null;

            // The store must have the Online Store module switched on.
            var moduleOn = await db.AppModuleSettings.AsNoTracking()
                .AnyAsync(m => m.StoreId == store.Id && m.OnlineStoreModule);
            if (!moduleOn) return null;

            var enabledSettings = await db.OnlineStoreSettings.AsNoTracking()
                .Where(s => s.StoreId == store.Id && s.IsOnlineStoreEnabled)
                .ToListAsync();
            var settingsByBranch = enabledSettings
                .GroupBy(s => s.BranchId)
                .ToDictionary(g => g.Key, g => g.First());

            var branches = await db.Branches.AsNoTracking()
                .Where(b => b.StoreId == store.Id)
                .ToDictionaryAsync(b => b.Id);

            // Branch sites listed on the branch picker: online, and with a platform subdomain to link to.
            var suffix = "." + BaseDomain;
            var branchHosts = await db.StorefrontDomains.AsNoTracking()
                .Where(d => d.StoreId == store.Id && d.BranchId != null && d.IsVerified
                            && d.DomainType == StorefrontDomainTypes.Subdomain)
                .ToListAsync();
            var branchList = branchHosts
                .Where(d => settingsByBranch.ContainsKey(d.BranchId!.Value)
                            && branches.ContainsKey(d.BranchId!.Value)
                            && d.Host.EndsWith(suffix, StringComparison.Ordinal))
                .Select(d => ToShopBranch(branches[d.BranchId!.Value], d.Host[..^suffix.Length]))
                .OrderBy(b => b.BranchName)
                .ToList();

            var result = new ResolvedShopDto
            {
                StoreId = store.Id,
                StoreName = store.StoreName,
                LogoUrl = PublicImageUrl(store.Logo),
                ContactPhone = NullIfBlank(store.Phone),
                Branches = branchList,
            };

            if (domain.BranchId == null) return result; // store address: branch picker

            // Branch address: the branch must exist, belong to the store and be online.
            if (!branches.TryGetValue(domain.BranchId.Value, out var branch)) return null;
            if (!settingsByBranch.TryGetValue(branch.Id, out var settings)) return null;

            var ownSubdomain = branchList.FirstOrDefault(b => b.BranchId == branch.Id)?.Subdomain
                               ?? (host.EndsWith(suffix, StringComparison.Ordinal) ? host[..^suffix.Length] : host);
            result.Branch = ToShopBranch(branch, ownSubdomain);
            result.Description = NullIfBlank(settings.StoreDescription);
            result.BannerImageUrl = PublicImageUrl(settings.BannerImageUrl);
            result.ContactPhone = NullIfBlank(settings.ContactPhoneNumber) ?? result.ContactPhone;
            return result;
        }

        private static ShopBranchDto ToShopBranch(Branch branch, string subdomain) => new()
        {
            BranchId = branch.Id,
            BranchName = string.IsNullOrWhiteSpace(branch.BranchName) ? $"Branch {branch.Id}" : branch.BranchName.Trim(),
            City = NullIfBlank(branch.City),
            Subdomain = subdomain,
        };

        /// <summary>Only paths and http(s) URLs are passed to the public site.</summary>
        private static string? PublicImageUrl(string? value)
        {
            if (string.IsNullOrWhiteSpace(value)) return null;
            var v = value.Trim();
            return v.StartsWith('/') || v.StartsWith("http://", StringComparison.OrdinalIgnoreCase)
                                      || v.StartsWith("https://", StringComparison.OrdinalIgnoreCase)
                ? v
                : null;
        }

        private static string? NullIfBlank(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();

        private static string ShopCacheKey(string host) => $"storefront:shop:{host}";

        private sealed record CachedShop(ResolvedShopDto? Shop);

        // ════════════════════════════════════════════
        //  ADMIN: WEBSITE ADDRESSES
        // ════════════════════════════════════════════

        /// <summary>The store's address and each branch's address, with suggestions where none is set.</summary>
        public async Task<StorefrontAddressesDto?> GetAddressesAsync(int storeId)
        {
            var store = await db.Stores.AsNoTracking().FirstOrDefaultAsync(s => s.Id == storeId);
            if (store == null) return null;

            var branches = await db.Branches.AsNoTracking()
                .Where(b => b.StoreId == storeId)
                .OrderBy(b => b.BranchName)
                .ToListAsync();
            var subdomains = await db.StorefrontDomains.AsNoTracking()
                .Where(d => d.StoreId == storeId && d.DomainType == StorefrontDomainTypes.Subdomain)
                .ToListAsync();
            var enabledBranchIds = (await db.OnlineStoreSettings.AsNoTracking()
                    .Where(s => s.StoreId == storeId && s.IsOnlineStoreEnabled)
                    .Select(s => s.BranchId)
                    .ToListAsync())
                .ToHashSet();

            StorefrontAddressDto Build(int? branchId, string name, string suggestion, bool? enabled)
            {
                var row = subdomains.FirstOrDefault(d => d.BranchId == branchId);
                return new StorefrontAddressDto
                {
                    BranchId = branchId,
                    Name = name,
                    Host = row?.Host,
                    Subdomain = row == null ? null : LabelOf(row.Host),
                    Suggestion = suggestion,
                    IsOnlineStoreEnabled = enabled,
                };
            }

            return new StorefrontAddressesDto
            {
                BaseDomain = BaseDomain,
                Store = Build(null, store.StoreName, SuggestStoreLabel(store), null),
                Branches = branches
                    .Select(b => Build(b.Id, b.BranchName ?? $"Branch {b.Id}", SuggestBranchLabel(store, b), enabledBranchIds.Contains(b.Id)))
                    .ToList(),
            };
        }

        /// <summary>Whether a label can be used for this store or branch (its own current label counts as available).</summary>
        public async Task<SubdomainAvailabilityDto> CheckAvailabilityAsync(string? subdomain, int storeId, int? branchId)
        {
            var label = (subdomain ?? string.Empty).Trim().ToLowerInvariant();
            var error = ValidateLabel(label) ?? await FindConflictAsync(label, storeId, branchId);
            return new SubdomainAvailabilityDto { Subdomain = label, IsAvailable = error == null, Message = error };
        }

        /// <summary>
        /// Sets (or changes) the platform subdomain of the store (branchId null) or of one of its branches.
        /// Returns an error message, or null on success. The caller must check that the branch belongs to the store.
        /// </summary>
        public async Task<(string? Error, string? Host)> SetSubdomainAsync(int storeId, int? branchId, string? subdomain)
        {
            var label = (subdomain ?? string.Empty).Trim().ToLowerInvariant();
            var error = ValidateLabel(label) ?? await FindConflictAsync(label, storeId, branchId);
            if (error != null) return (error, null);

            var host = $"{label}.{BaseDomain}";
            var row = await db.StorefrontDomains.FirstOrDefaultAsync(d =>
                d.StoreId == storeId && d.BranchId == branchId && d.DomainType == StorefrontDomainTypes.Subdomain);
            var oldHost = row?.Host;

            if (row == null)
            {
                row = new StorefrontDomain
                {
                    StoreId = storeId,
                    BranchId = branchId,
                    DomainType = StorefrontDomainTypes.Subdomain,
                };
                db.StorefrontDomains.Add(row);
            }
            row.Host = host;
            row.IsVerified = true; // platform subdomains need no DNS verification
            row.UpdatedAt = DateTimeHelper.IndianNow;

            try
            {
                await db.SaveChangesAsync();
            }
            catch (DbUpdateException)
            {
                // Another request took the same host between the check and the save (unique index).
                db.Entry(row).State = EntityState.Detached;
                return ("This address is already taken.", null);
            }

            Invalidate(oldHost == null ? new[] { host } : new[] { host, oldHost });
            return (null, host);
        }

        /// <summary>Removes the platform subdomain of the store or branch. Returns false when none was set.</summary>
        public async Task<bool> RemoveSubdomainAsync(int storeId, int? branchId)
        {
            var row = await db.StorefrontDomains.FirstOrDefaultAsync(d =>
                d.StoreId == storeId && d.BranchId == branchId && d.DomainType == StorefrontDomainTypes.Subdomain);
            if (row == null) return false;

            db.StorefrontDomains.Remove(row);
            await db.SaveChangesAsync();
            Invalidate(new[] { row.Host });
            return true;
        }

        /// <summary>Format and reserved-name rules for a subdomain label. Returns an error message or null.</summary>
        private string? ValidateLabel(string label)
        {
            if (label.Length < 3 || label.Length > 63)
                return "Use 3 to 63 characters.";
            if (!LabelRegex().IsMatch(label))
                return "Use only lowercase letters, numbers and hyphens, starting and ending with a letter or number.";
            if (label.StartsWith("xn--", StringComparison.Ordinal))
                return "This address is not allowed.";
            if (IsReserved(label))
                return "This address is reserved. Please choose another.";
            return null;
        }

        private bool IsReserved(string label)
        {
            if (BuiltInReserved.Contains(label)) return true;
            var extra = config.GetSection("Storefront:ReservedSubdomains").Get<string[]>() ?? Array.Empty<string>();
            return extra.Any(r => string.Equals(r?.Trim(), label, StringComparison.OrdinalIgnoreCase));
        }

        /// <summary>Taken by another store/branch, or clashes with a distributor or SuperAdmin domain.</summary>
        private async Task<string?> FindConflictAsync(string label, int storeId, int? branchId)
        {
            var host = $"{label}.{BaseDomain}";

            var takenByOther = await db.StorefrontDomains.AsNoTracking()
                .AnyAsync(d => d.Host == host && !(d.StoreId == storeId && d.BranchId == branchId
                                                  && d.DomainType == StorefrontDomainTypes.Subdomain));
            if (takenByOther) return "This address is already taken.";

            var superAdminDomain = NormalizeHost(config["SuperAdminDomain"]);
            var clashesWithPanel = host == superAdminDomain
                                   || await db.Distributors.AsNoTracking().AnyAsync(d => d.Domain != null && d.Domain.ToLower() == host);
            return clashesWithPanel ? "This address is reserved. Please choose another." : null;
        }

        private string LabelOf(string host)
        {
            var suffix = "." + BaseDomain;
            return host.EndsWith(suffix, StringComparison.Ordinal) ? host[..^suffix.Length] : host;
        }

        private static string SuggestStoreLabel(Store store) => Fit(Slugify(store.StoreName), $"shop-{store.Id}");

        private static string SuggestBranchLabel(Store store, Branch branch)
        {
            var storePart = Slugify(store.StoreName);
            var branchPart = Slugify(!string.IsNullOrWhiteSpace(branch.BranchCode) ? branch.BranchCode : branch.BranchName);
            if (branchPart.Length == 0) branchPart = branch.Id.ToString();
            // Keep the branch part whole and trim the store part if the label would be too long.
            var maxStore = Math.Max(1, 63 - branchPart.Length - 1);
            if (storePart.Length > maxStore) storePart = storePart[..maxStore].TrimEnd('-');
            return Fit(storePart.Length == 0 ? branchPart : $"{storePart}-{branchPart}", $"shop-{branch.Id}");
        }

        /// <summary>"Kumar's Bakery & Cakes" → "kumars-bakery-cakes".</summary>
        private static string Slugify(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return string.Empty;
            var sb = new StringBuilder(text.Length);
            foreach (var c in text.Trim().ToLowerInvariant())
            {
                if (c is >= 'a' and <= 'z' or >= '0' and <= '9') sb.Append(c);
                else if (c is '\'' or '’') continue; // "kumar's" → "kumars"
                else sb.Append('-');
            }
            return MultiHyphenRegex().Replace(sb.ToString(), "-").Trim('-');
        }

        private static string Fit(string label, string fallback)
        {
            if (label.Length > 63) label = label[..63].TrimEnd('-');
            return label.Length >= 3 ? label : fallback;
        }

        [GeneratedRegex("^[a-z0-9](?:[a-z0-9-]*[a-z0-9])?$")]
        private static partial Regex LabelRegex();

        [GeneratedRegex("-{2,}")]
        private static partial Regex MultiHyphenRegex();
    }
}
