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
            ConfigureLogger(configuration);
            configuration.WriteTo.Console(new SafeJsonLogFormatter());
        }, preserveStaticLogger: true);
        return builder;
    }

    public static LoggerConfiguration ConfigureLogger(LoggerConfiguration configuration) => configuration
        .MinimumLevel.Information()
        .MinimumLevel.Override("Microsoft", LogEventLevel.Warning)
        .MinimumLevel.Override("System", LogEventLevel.Warning)
        .Enrich.FromLogContext();
}
