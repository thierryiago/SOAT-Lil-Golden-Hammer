using Oficina.Application.Common;
using Serilog;
using Serilog.Events;

namespace Oficina.Api.Observability;

public static class ObservabilityExtensions
{
    public static IHostApplicationBuilder AddStructuredLogging(this IHostApplicationBuilder builder)
    {
        builder.Logging.ClearProviders();
        builder.Services.AddSerilog((services, configuration) =>
        {
            ConfigureLogger(configuration, services.GetRequiredService<IConfiguration>(),
                services.GetRequiredService<ICorrelationContext>());
            configuration.WriteTo.Console(new SafeJsonLogFormatter());
        }, preserveStaticLogger: true);
        return builder;
    }

    public static LoggerConfiguration ConfigureLogger(LoggerConfiguration configuration,
        IConfiguration? applicationConfiguration = null, ICorrelationContext? correlationContext = null)
    {
        var levels = new Dictionary<string, LogEventLevel>(StringComparer.OrdinalIgnoreCase)
        {
            ["Default"] = LogEventLevel.Information,
            ["Microsoft"] = LogEventLevel.Warning,
            ["System"] = LogEventLevel.Warning,
            [LogEventSanitizer.HostingLifetime] = LogEventLevel.Information
        };
        if (applicationConfiguration is not null)
        {
            foreach (var setting in applicationConfiguration.GetSection("Logging:LogLevel").GetChildren())
                if (Enum.TryParse<LogLevel>(setting.Value, true, out var level) && Enum.IsDefined(level))
                    levels[setting.Key] = (LogEventLevel)level;
        }

        configuration.MinimumLevel.Is(levels["Default"]);
        foreach (var (category, level) in levels)
            if (!category.Equals("Default", StringComparison.OrdinalIgnoreCase))
                configuration.MinimumLevel.Override(category, level);

        configuration.Enrich.FromLogContext();
        if (correlationContext is not null)
            configuration.Enrich.With(new CorrelationLogEnricher(correlationContext));
        return configuration;
    }
}
