using BillingManagementSystem.Application.Services;

namespace BillingManagementSystem.Api.Services
{
    /// <summary>
    /// Background service that runs every hour to:
    /// 1. Expire active subscriptions past their EndDate
    /// 2. Activate queued subscriptions whose StartDate has arrived
    /// </summary>
    public class SubscriptionBackgroundService : BackgroundService
    {
        private readonly IServiceProvider _serviceProvider;
        private readonly ILogger<SubscriptionBackgroundService> _logger;
        private readonly TimeSpan _checkInterval = TimeSpan.FromHours(1);

        public SubscriptionBackgroundService(
            IServiceProvider serviceProvider,
            ILogger<SubscriptionBackgroundService> logger)
        {
            _serviceProvider = serviceProvider;
            _logger = logger;
        }

        protected override async Task ExecuteAsync(CancellationToken stoppingToken)
        {
            _logger.LogInformation("Subscription Background Service started.");

            while (!stoppingToken.IsCancellationRequested)
            {
                try
                {
                    using var scope = _serviceProvider.CreateScope();
                    var subscriptionService = scope.ServiceProvider.GetRequiredService<ISubscriptionService>();

                    _logger.LogInformation("Processing expired subscriptions and queued activations...");
                    await subscriptionService.ProcessExpiredSubscriptionsAsync();
                    _logger.LogInformation("Subscription processing completed.");
                }
                catch (Exception ex)
                {
                    _logger.LogError(ex, "Error processing subscriptions in background service.");
                }

                await Task.Delay(_checkInterval, stoppingToken);
            }

            _logger.LogInformation("Subscription Background Service stopped.");
        }
    }
}
