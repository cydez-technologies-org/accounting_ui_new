using BillingManagementSystem.Application.Services;
using BillingManagementSystem.Application.Services.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace BillingManagementSystem.Application.Extensions
{
    public static class ServiceCollectionExtensions
    {
        public static IServiceCollection AddApplicationServices(this IServiceCollection services)
        {
            services.AddScoped<IInvoiceService, InvoiceService>();
            services.AddScoped<IPosService, PosService>();
            services.AddScoped<IQuotationService, QuotationService>();
            services.AddScoped<IBranchService, BranchService>();
            services.AddScoped<ICrmService, CrmService>();
            // Add other services here

            //
            return services;
        }
    }
}
