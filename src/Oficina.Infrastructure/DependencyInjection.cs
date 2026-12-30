using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Oficina.Application.Budgets;
using Oficina.Application.Customers;
using Oficina.Application.Mechanics;
using Oficina.Application.Metrics;
using Oficina.Application.Notifications;
using Oficina.Application.ServiceOrderHistories;
using Oficina.Application.Parts;
using Oficina.Application.ServiceOrders;
using Oficina.Application.Stocks;
using Oficina.Application.Vehicles;
using Oficina.Application.WorkshopServices;
using Oficina.Infrastructure.Notifications;
using Oficina.Infrastructure.Persistence;
using Oficina.Application.Common;
using Oficina.Infrastructure.Observability;

namespace Oficina.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(
        this IServiceCollection services,
        string? connectionString,
        IConfiguration configuration)
    {
        services.AddSingleton<ICorrelationContext, CorrelationContext>();
        services.AddTransient<CorrelationHttpMessageHandler>();
        services.AddTransient<WebhookFailureMetricsHandler>();
        // The webhook handler owns the timeout so it can distinguish it from caller cancellation.
        services.AddHttpClient("webhook", client => client.Timeout = Timeout.InfiniteTimeSpan)
            .AddCorrelationPropagation()
            .AddHttpMessageHandler<WebhookFailureMetricsHandler>();
        services.AddSingleton<DatabaseCommandFailureInterceptor>();
        services.AddSingleton<DatabaseConnectionFailureInterceptor>();
        services.AddDbContext<AppDbContext>((provider, options) =>
        {
            options.UseNpgsql(connectionString);
            options.AddInterceptors(provider.GetRequiredService<DatabaseCommandFailureInterceptor>(),
                provider.GetRequiredService<DatabaseConnectionFailureInterceptor>());
        });
        services.AddScoped<ICustomerRepository, CustomerRepository>();
        services.AddScoped<IVehicleRepository, VehicleRepository>();
        services.AddScoped<IPartRepository, PartRepository>();
        services.AddScoped<IStockRepository, StockPartRepository>();
        services.AddScoped<IWorkshopServiceRepository, WorkshopServiceRepository>();
        services.AddScoped<IServiceOrderRepository, ServiceOrderRepository>();
        services.AddScoped<IMechanicRepository, MechanicRepository>();
        services.AddScoped<IServiceOrderHistoryRepository, ServiceOrderHistoryRepository>();
        services.AddScoped<IMetricExecutionTimeRepository, MetricExecutionTimeRepository>();
        services.AddScoped<IBudgetRepository, BudgetRepository>();
        services.AddScoped<IUnitOfWork, UnitOfWork>();
        services.Configure<SmtpOptions>(configuration.GetSection(SmtpOptions.SectionName));
        services.AddSingleton<IValidateOptions<AppOptions>, AppOptionsValidator>();
        services.AddOptions<AppOptions>()
            .BindConfiguration(AppOptions.SectionName)
            .ValidateOnStart();
        services.AddSingleton<BudgetDecisionLinks>();
        services.AddScoped<ISmtpMessageSender, SmtpMessageSender>();
        services.AddScoped<IEmailTransport, SmtpEmailTransport>();
        services.AddScoped<SendServiceOrderStatus>();
        services.AddScoped<SendEmailNotification>();
        services.AddScoped<SendBudgetAwaitingApproval>();
        services.AddScoped<SendVehicleReadyForPickup>();
        services.AddScoped<SendServiceOrderOpenedAwaitingApproval>();
        services.AddScoped<INotificationEmailSender, NotificationEmailSender>();
        return services;
    }
}
