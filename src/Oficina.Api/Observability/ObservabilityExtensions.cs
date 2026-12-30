using Oficina.Application.Common;
using Oficina.Application.Metrics;
using OpenTelemetry;
using OpenTelemetry.Exporter;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog;
using Serilog.Events;
using Serilog.Sinks.OpenTelemetry;

namespace Oficina.Api.Observability;

public static class ObservabilityExtensions
{
    internal static void AddOficinaObservability(this IHostApplicationBuilder builder, Func<HttpMessageHandler>? createOtlpHandler = null)
    {
        var telemetry = TelemetrySettings.Read(builder.Configuration);
        var resources = telemetry.ResourceAttributes();

        builder.Services.AddOpenTelemetry()
            .ConfigureResource(resource => resource.AddAttributes(resources))
            .WithTracing(tracing =>
            {
                tracing.AddAspNetCoreInstrumentation()
                    .AddHttpClientInstrumentation()
                    .AddSource("Npgsql")
                    .AddProcessor(new SensitiveSpanDataProcessor());
                if (telemetry.ExportEnabled)
                    tracing.AddOtlpExporter(options => ConfigureOtlp(options, telemetry, "traces", createOtlpHandler));
            })
            .WithMetrics(metrics =>
            {
                metrics.AddAspNetCoreInstrumentation()
                    .AddMeter("System.Runtime")
                    .AddMeter(BusinessMetrics.MeterName)
                    .AddView(BusinessMetrics.StatusDurationName, new Base2ExponentialBucketHistogramConfiguration
                    {
                        TagKeys = ["status"]
                    })
                    .AddView("http.server.request.duration", new Base2ExponentialBucketHistogramConfiguration
                    {
                        TagKeys = ["http.request.method", "http.route", "http.response.status_code"]
                    });
                if (telemetry.ExportEnabled)
                    metrics.AddOtlpExporter((options, reader) =>
                    {
                        ConfigureOtlp(options, telemetry, "metrics", createOtlpHandler);
                        reader.TemporalityPreference = MetricReaderTemporalityPreference.Delta;
                    });
            });

        builder.Logging.ClearProviders();
        builder.Services.AddSerilog((services, configuration) =>
        {
            ConfigureLogger(configuration, services.GetRequiredService<IConfiguration>(),
                services.GetRequiredService<ICorrelationContext>());
            configuration.WriteTo.Console(new SafeJsonLogFormatter());
            if (telemetry.ExportEnabled)
            {
                var exporter = new LoggerConfiguration().MinimumLevel.Verbose()
                    .WriteTo.OpenTelemetry(options =>
                    {
                        options.Endpoint = null;
                        options.LogsEndpoint = $"{TelemetrySettings.NewRelicEndpoint}/v1/logs";
                        options.Protocol = OtlpProtocol.HttpProtobuf;
                        options.Headers = new Dictionary<string, string> { ["api-key"] = telemetry.ApiKey! };
                        options.ResourceAttributes = resources;
                        options.IncludedData = IncludedData.TraceIdField | IncludedData.SpanIdField
                            | IncludedData.SpecRequiredResourceAttributes;
                        options.OnBeginSuppressInstrumentation = SuppressInstrumentationScope.Begin;
                        options.HttpMessageHandler = createOtlpHandler?.Invoke();
                    }, ignoreEnvironment: true)
                    .CreateLogger();
                configuration.WriteTo.Sink(new SanitizedLogSink(exporter));
            }
        }, preserveStaticLogger: true);
    }

    private static void ConfigureOtlp(OtlpExporterOptions options, TelemetrySettings telemetry, string signal,
        Func<HttpMessageHandler>? createOtlpHandler)
    {
        options.Protocol = OtlpExportProtocol.HttpProtobuf;
        options.Endpoint = new Uri($"{TelemetrySettings.NewRelicEndpoint}/v1/{signal}");
        options.Headers = $"api-key={Uri.EscapeDataString(telemetry.ApiKey!)}";
        if (createOtlpHandler is not null)
            options.HttpClientFactory = () => new HttpClient(createOtlpHandler());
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
