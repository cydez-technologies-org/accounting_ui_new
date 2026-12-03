using BillingManagementSystem.Application.Dtos.Subscription;
using BillingManagementSystem.Domain.Interfaces;
using BillingManagementSystem.Domain.Models;
using BillingManagementSystem.Infrastructure;
using Microsoft.EntityFrameworkCore;

using BillingManagementSystem.Domain.Helpers;
namespace BillingManagementSystem.Application.Services
{
    public interface ISubscriptionService
    {
        Task<SubscriptionDto> ActivateSubscriptionAsync(string userId, int storeId, int planId, string razorpayOrderId, int? branchId = null, string? deviceId = null);
        Task<SubscriptionDto> StartTrialAsync(string userId, int storeId, int? branchId = null);
        Task<SubscriptionStatusDto> GetSubscriptionStatusAsync(string userId);
        Task<SubscriptionStatusDto> GetSubscriptionStatusByStoreIdAsync(int storeId);
        Task<SubscriptionStatusDto> GetSubscriptionStatusByBranchIdAsync(int branchId);
        Task<IEnumerable<SubscriptionDto>> GetSubscriptionHistoryAsync(string userId);
        Task<IEnumerable<SubscriptionDto>> GetSubscriptionHistoryByStoreIdAsync(int storeId);
        Task<IEnumerable<SubscriptionDto>> GetSubscriptionHistoryByBranchIdAsync(int branchId);
        Task<SubscriptionStatusDto> CheckSubscriptionForAnyUserAsync(string userId);
        Task ProcessExpiredSubscriptionsAsync();
    }

    public class SubscriptionService : ISubscriptionService
    {
        private readonly ISubscriptionRepository _subscriptionRepo;
        private readonly IPlanRepository _planRepo;
        private readonly ApplicationDbContext _context;
        private readonly ITenantService _tenantService;

        public SubscriptionService(
            ISubscriptionRepository subscriptionRepo,
            IPlanRepository planRepo,
            ApplicationDbContext context,
            ITenantService tenantService)
        {
            _subscriptionRepo = subscriptionRepo;
            _planRepo = planRepo;
            _context = context;
            _tenantService = tenantService;
        }

        /// <summary>
        /// Called after Razorpay payment is verified.
        /// Subscription is tied to a specific BranchId.
        /// Logic:
        ///   - If branch has no subscription, trial, or expired → activate immediately.
        ///   - If branch has an active paid subscription → queue the new one.
        ///   - Only one queued subscription allowed per branch.
        /// Idempotent: If subscription already exists for this razorpayOrderId, returns it.
        /// </summary>
        public async Task<SubscriptionDto> ActivateSubscriptionAsync(string userId, int storeId, int planId, string razorpayOrderId, int? branchId = null, string? deviceId = null)
        {
            // IDEMPOTENCY: If subscription already exists for this Razorpay order, return it
            var existingForOrder = await _context.Subscriptions
                .Include(s => s.Plan)
                .Include(s => s.User)
                .Include(s => s.Branch)
                .FirstOrDefaultAsync(s => s.RazorpayOrderId == razorpayOrderId);
            if (existingForOrder != null)
                return MapToDto(existingForOrder);

            var plan = await _planRepo.GetByIdAsync(planId);
            if (plan == null)
                throw new ArgumentException($"Plan with ID {planId} not found.");

            if (plan.DurationInDays <= 0)
                throw new InvalidOperationException($"Plan '{plan.PlanName}' (ID: {planId}) has invalid DurationInDays: {plan.DurationInDays}. Cannot activate subscription.");

            using var transaction = await _context.Database.BeginTransactionAsync();
            try
            {
                // Block if there's already a queued subscription for this branch/store
                if (branchId.HasValue)
                {
                    var existingQueued = await _subscriptionRepo.GetQueuedByBranchIdAsync(branchId.Value);
                    if (existingQueued != null)
                        throw new InvalidOperationException("This branch already has a queued subscription. Wait for it to activate before purchasing another.");
                }
                else
                {
                    var existingQueued = await _subscriptionRepo.GetQueuedByStoreIdAsync(storeId);
                    if (existingQueued != null)
                        throw new InvalidOperationException("This store already has a queued subscription. Wait for it to activate before purchasing another.");
                }

                // Get the current active/trial subscription for this branch (or store fallback)
                Subscription? currentSubscription = branchId.HasValue
                    ? await _subscriptionRepo.GetActiveByBranchIdAsync(branchId.Value)
                    : await _subscriptionRepo.GetActiveByStoreIdAsync(storeId);

                var subscription = new Subscription
                {
                    UserId = userId,
                    StoreId = storeId,
                    BranchId = branchId,
                    PlanId = planId,
                    RazorpayOrderId = razorpayOrderId,
                    DeviceId = deviceId,
                    CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
                };

                // Decide: activate immediately OR queue behind existing active subscription
                bool shouldActivateNow = currentSubscription == null
                    || currentSubscription.Status == "trial"
                    || currentSubscription.EndDate <= DateTimeHelper.Now(_tenantService.GetCountryCode());

                if (shouldActivateNow)
                {
                    // Expire the current subscription (trial or already-expired)
                    if (currentSubscription != null)
                    {
                        currentSubscription.Status = "expired";
                        currentSubscription.ExpiredAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                        _context.Subscriptions.Update(currentSubscription);
                    }

                    subscription.Status = "active";
                    subscription.StartDate = DateTimeHelper.Now(_tenantService.GetCountryCode());
                    subscription.EndDate = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(plan.DurationInDays);
                    subscription.ActivatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                }
                else
                {
                    // Active paid subscription exists → queue the new plan
                    subscription.Status = "queued";
                    subscription.StartDate = currentSubscription.EndDate;
                    subscription.EndDate = currentSubscription.EndDate.AddDays(plan.DurationInDays);
                }

                _context.Subscriptions.Add(subscription);
                await _context.SaveChangesAsync();
                await transaction.CommitAsync();

                // Reload with navigation properties for complete DTO
                var saved = await _context.Subscriptions
                    .Include(s => s.Plan)
                    .Include(s => s.User)
                    .Include(s => s.Branch)
                    .FirstAsync(s => s.Id == subscription.Id);

                return MapToDto(saved);
            }
            catch
            {
                await transaction.RollbackAsync();
                throw;
            }
        }

        /// <summary>
        /// Start a free 7-day trial for a newly registered branch.
        /// Each branch gets its own independent trial.
        /// </summary>
        public async Task<SubscriptionDto> StartTrialAsync(string userId, int storeId, int? branchId = null)
        {
            if (branchId.HasValue)
            {
                var existing = await _subscriptionRepo.GetActiveByBranchIdAsync(branchId.Value);
                if (existing != null)
                    throw new InvalidOperationException("This branch already has an active subscription.");
            }
            else
            {
                var existing = await _subscriptionRepo.GetActiveByStoreIdAsync(storeId);
                if (existing != null)
                    throw new InvalidOperationException("This store already has an active subscription.");
            }

            var subscription = new Subscription
            {
                UserId = userId,
                StoreId = storeId,
                BranchId = branchId,
                PlanId = null,
                Status = "trial",
                StartDate = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                EndDate = DateTimeHelper.Now(_tenantService.GetCountryCode()).AddDays(7),
                ActivatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode()),
                CreatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode())
            };

            await _subscriptionRepo.AddAsync(subscription);
            return MapToDto(subscription);
        }

        /// <summary>
        /// Get current subscription status for a user (legacy – looks up by userId).
        /// Uses branch-level processing for each branch in the user's store.
        /// </summary>
        public async Task<SubscriptionStatusDto> GetSubscriptionStatusAsync(string userId)
        {
            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId);

            var status = new SubscriptionStatusDto();

            if (storeUser != null)
            {
                var branches = await _context.Branches
                    .Where(b => b.StoreId == storeUser.StoreId)
                    .OrderBy(b => b.Id)
                    .ToListAsync();

                foreach (var branch in branches)
                {
                    await ProcessBranchSubscriptionsAsync(branch.Id);

                    var active = await _subscriptionRepo.GetActiveByBranchIdAsync(branch.Id);
                    var queued = await _subscriptionRepo.GetQueuedByBranchIdAsync(branch.Id);
                    var daysUntilExpiry = active != null ? (int)(active.EndDate - DateTimeHelper.Now(_tenantService.GetCountryCode())).TotalDays : 0;

                    status.BranchSubscriptions.Add(new BranchSubscriptionDto
                    {
                        BranchId = branch.Id,
                        BranchName = branch.BranchName,
                        HasActiveSubscription = active != null,
                        ActiveSubscription = active != null ? MapToDto(active) : null,
                        QueuedSubscription = queued != null ? MapToDto(queued) : null,
                        IsExpiringSoon = active != null && daysUntilExpiry <= 7,
                        DaysUntilExpiry = Math.Max(daysUntilExpiry, 0)
                    });
                }
            }

            return status;
        }

        /// <summary>
        /// Get current subscription status by StoreId (legacy store-level).
        /// </summary>
        public async Task<SubscriptionStatusDto> GetSubscriptionStatusByStoreIdAsync(int storeId)
        {
            var status = new SubscriptionStatusDto();

            var branches = await _context.Branches
                .Where(b => b.StoreId == storeId)
                .OrderBy(b => b.Id)
                .ToListAsync();

            foreach (var branch in branches)
            {
                await ProcessBranchSubscriptionsAsync(branch.Id);

                var active = await _subscriptionRepo.GetActiveByBranchIdAsync(branch.Id);
                var queued = await _subscriptionRepo.GetQueuedByBranchIdAsync(branch.Id);
                var daysUntilExpiry = active != null ? (int)(active.EndDate - DateTimeHelper.Now(_tenantService.GetCountryCode())).TotalDays : 0;

                status.BranchSubscriptions.Add(new BranchSubscriptionDto
                {
                    BranchId = branch.Id,
                    BranchName = branch.BranchName,
                    HasActiveSubscription = active != null,
                    ActiveSubscription = active != null ? MapToDto(active) : null,
                    QueuedSubscription = queued != null ? MapToDto(queued) : null,
                    IsExpiringSoon = active != null && daysUntilExpiry <= 7,
                    DaysUntilExpiry = Math.Max(daysUntilExpiry, 0)
                });
            }

            return status;
        }

        /// <summary>
        /// Get current subscription status by BranchId (new branch-level).
        /// </summary>
        public async Task<SubscriptionStatusDto> GetSubscriptionStatusByBranchIdAsync(int branchId)
        {
            await ProcessBranchSubscriptionsAsync(branchId);

            var active = await _subscriptionRepo.GetActiveByBranchIdAsync(branchId);
            var queued = await _subscriptionRepo.GetQueuedByBranchIdAsync(branchId);
            var daysUntilExpiry = active != null ? (int)(active.EndDate - DateTimeHelper.Now(_tenantService.GetCountryCode())).TotalDays : 0;

            var branch = await _context.Branches.FindAsync(branchId);

            var status = new SubscriptionStatusDto();
            status.BranchSubscriptions.Add(new BranchSubscriptionDto
            {
                BranchId = branchId,
                BranchName = branch?.BranchName,
                HasActiveSubscription = active != null,
                ActiveSubscription = active != null ? MapToDto(active) : null,
                QueuedSubscription = queued != null ? MapToDto(queued) : null,
                IsExpiringSoon = active != null && daysUntilExpiry <= 7,
                DaysUntilExpiry = Math.Max(daysUntilExpiry, 0)
            });

            return status;
        }

        public async Task<IEnumerable<SubscriptionDto>> GetSubscriptionHistoryAsync(string userId)
        {
            var subscriptions = await _subscriptionRepo.GetAllByUserIdAsync(userId);
            return subscriptions.Select(MapToDto);
        }

        public async Task<IEnumerable<SubscriptionDto>> GetSubscriptionHistoryByStoreIdAsync(int storeId)
        {
            var subscriptions = await _subscriptionRepo.GetAllByStoreIdAsync(storeId);
            return subscriptions.Select(MapToDto);
        }

        public async Task<IEnumerable<SubscriptionDto>> GetSubscriptionHistoryByBranchIdAsync(int branchId)
        {
            var subscriptions = await _subscriptionRepo.GetAllByBranchIdAsync(branchId);
            return subscriptions.Select(MapToDto);
        }

        /// <summary>
        /// Called by background service: expire active subscriptions past EndDate, activate queued ones.
        /// </summary>
        public async Task ProcessExpiredSubscriptionsAsync()
        {
            var expired = await _subscriptionRepo.GetExpiredActiveSubscriptionsAsync();
            foreach (var sub in expired)
            {
                sub.Status = "expired";
                sub.ExpiredAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                await _subscriptionRepo.UpdateAsync(sub);
            }

            var readyToActivate = await _subscriptionRepo.GetQueuedSubscriptionsReadyToActivateAsync();
            foreach (var sub in readyToActivate)
            {
                sub.Status = "active";
                sub.ActivatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                await _subscriptionRepo.UpdateAsync(sub);
            }
        }

        /// <summary>
        /// Process branch subscriptions:
        /// 1. Expire overdue active subs, promote queued subs.
        /// 2. Auto-recover: if paid orders exist for this branch without a subscription, activate them.
        /// </summary>
        private async Task ProcessBranchSubscriptionsAsync(int branchId)
        {
            var active = await _subscriptionRepo.GetActiveByBranchIdAsync(branchId);
            if (active != null && active.EndDate <= DateTimeHelper.Now(_tenantService.GetCountryCode()))
            {
                // Expire the overdue subscription
                active.Status = "expired";
                active.ExpiredAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                await _subscriptionRepo.UpdateAsync(active);

                // Promote queued subscription if its start date has arrived
                var queued = await _subscriptionRepo.GetQueuedByBranchIdAsync(branchId);
                if (queued != null && queued.StartDate <= DateTimeHelper.Now(_tenantService.GetCountryCode()))
                {
                    queued.Status = "active";
                    queued.ActivatedAt = DateTimeHelper.Now(_tenantService.GetCountryCode());
                    await _subscriptionRepo.UpdateAsync(queued);
                }
            }

            // Auto-recover: find paid orders for THIS branch that have no subscription row
            await RecoverPaidOrdersForBranchAsync(branchId);
        }

        /// <summary>
        /// For a specific branch, find paid Razorpay orders that have no matching subscription row
        /// and activate them. This handles cases where payment succeeded but subscription creation failed.
        /// Scoped strictly to the given branchId — never affects other branches.
        /// </summary>
        private async Task RecoverPaidOrdersForBranchAsync(int branchId)
        {
            var paidOrdersWithoutSubscription = await _context.RazorpayOrders
                .Where(o => o.BranchId == branchId
                    && o.Status == "paid"
                    && o.PlanId.HasValue
                    && o.StoreId.HasValue
                    && o.UserId != null)
                .Where(o => !_context.Subscriptions.Any(s => s.RazorpayOrderId == o.RazorpayOrderId))
                .OrderBy(o => o.PaidAt)
                .ToListAsync();

            foreach (var order in paidOrdersWithoutSubscription)
            {
                try
                {
                    await ActivateSubscriptionAsync(
                        order.UserId!,
                        order.StoreId!.Value,
                        order.PlanId!.Value,
                        order.RazorpayOrderId,
                        order.BranchId);
                }
                catch { /* Skip if activation fails — don't break the check flow */ }
            }
        }

        /// <summary>
        /// Check subscription status for ANY user (Administrator, Manager, or Staff).
        /// Resolves through StoreUser → BranchId to find the branch's subscription.
        /// Falls back to store-level if user has no branch assigned.
        /// </summary>
        public async Task<SubscriptionStatusDto> CheckSubscriptionForAnyUserAsync(string userId)
        {
            var storeUser = await _context.StoreUsers
                .FirstOrDefaultAsync(su => su.UserId == userId);

            if (storeUser == null)
                return new SubscriptionStatusDto();

            var status = new SubscriptionStatusDto();

            // Populate branchSubscriptions for ALL branches in the store
            var branches = await _context.Branches
                .Where(b => b.StoreId == storeUser.StoreId)
                .OrderBy(b => b.Id)
                .ToListAsync();

            foreach (var branch in branches)
            {
                await ProcessBranchSubscriptionsAsync(branch.Id);

                var active = await _subscriptionRepo.GetActiveByBranchIdAsync(branch.Id);
                var queued = await _subscriptionRepo.GetQueuedByBranchIdAsync(branch.Id);
                var daysUntilExpiry = active != null ? (int)(active.EndDate - DateTimeHelper.Now(_tenantService.GetCountryCode())).TotalDays : 0;

                status.BranchSubscriptions.Add(new BranchSubscriptionDto
                {
                    BranchId = branch.Id,
                    BranchName = branch.BranchName,
                    HasActiveSubscription = active != null,
                    ActiveSubscription = active != null ? MapToDto(active) : null,
                    QueuedSubscription = queued != null ? MapToDto(queued) : null,
                    IsExpiringSoon = active != null && daysUntilExpiry <= 7,
                    DaysUntilExpiry = Math.Max(daysUntilExpiry, 0)
                });
            }

            return status;
        }

        private static SubscriptionDto MapToDto(Subscription sub)
        {
            var isActiveOrTrial = sub.Status == "active" || sub.Status == "trial";
            var remainingDays = isActiveOrTrial
                ? Math.Max(0, (int)(sub.EndDate - DateTimeHelper.IndianNow).TotalDays)
                : 0;

            return new SubscriptionDto
            {
                Id = sub.Id,
                UserId = sub.UserId,
                UserName = sub.User?.UserName,
                StoreId = sub.StoreId,
                BranchId = sub.BranchId,
                BranchName = sub.Branch?.BranchName,
                PlanId = sub.PlanId,
                PlanName = sub.Status == "trial"
                    ? "Free Trial (7 days)"
                    : sub.Plan?.PlanName ?? (sub.PlanId == null ? "Extended Trial" : null),
                PlanType = sub.Status == "trial"
                    ? "Online"
                    : sub.Plan?.PlanType ?? (sub.PlanId == null ? "Online" : null),
                RazorpayOrderId = sub.RazorpayOrderId,
                Status = sub.Status,
                StartDate = sub.StartDate,
                EndDate = sub.EndDate,
                RemainingDays = remainingDays,
                CreatedAt = sub.CreatedAt,
                ActivatedAt = sub.ActivatedAt,
                ExpiredAt = sub.ExpiredAt,
                DeviceId = sub.DeviceId
            };
        }
    }
}
