using System.Collections.Concurrent;
using System.Diagnostics;
using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Oficina.Api.Observability;
using Oficina.Application.Common;
using Oficina.Application.Metrics;
using Oficina.Domain.ServiceOrders;
using Oficina.Infrastructure.Observability;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;
using OpenTelemetry.Trace;
using Serilog.Events;
using Serilog.Parsing;

namespace Oficina.Tests.Api;

public sealed class TelemetryTests
{
    private const string Digest = "sha256:0123456789abcdef0123456789abcdef0123456789abcdef0123456789abcdef";

    [Fact]
    public void Export_is_disabled_without_a_key_by_default()
    {
        var settings = TelemetrySettings.Read(new ConfigurationBuilder().Build());

        Assert.False(settings.ExportEnabled);
        Assert.Null(settings.ApiKey);
        Assert.Equal("local", settings.ResourceAttributes()["deployment.environment"]);
        Assert.Equal("dev", settings.ResourceAttributes()["service.version"]);
    }

    [Theory]
    [InlineData(null)]
    [InlineData(" ")]
    [InlineData("private\r\nheader")]
    public void Export_requires_a_key_without_echoing_it(string? key)
    {
        var configuration = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telemetry:ExportEnabled"] = "true",
            ["Telemetry:ApiKey"] = key
        }).Build();

        var error = Assert.Throws<InvalidOperationException>(() => TelemetrySettings.Read(configuration));
        Assert.Contains("Telemetry:ApiKey", error.Message);
        Assert.DoesNotContain("private", error.Message);
    }

    [Theory]
    [InlineData("dev")]
    [InlineData("sha256:short")]
    public void Production_export_requires_a_published_image_digest(string version)
    {
        var config = new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telemetry:ExportEnabled"] = "true",
            ["Telemetry:ApiKey"] = "fake-ingest-key",
            ["Telemetry:Environment"] = "prod",
            ["Telemetry:ServiceVersion"] = version
        }).Build();

        Assert.Contains("Telemetry:ServiceVersion",
            Assert.Throws<InvalidOperationException>(() => TelemetrySettings.Read(config)).Message);
        config["Telemetry:ServiceVersion"] = Digest;
        Assert.Equal(Digest, TelemetrySettings.Read(config).ResourceAttributes()["service.version"]);
    }

    [Fact]
    public async Task Trace_pipeline_collects_http_and_npgsql_children_and_removes_sensitive_attributes()
    {
        var exporter = new ActivityCapture();
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telemetry:ExportEnabled"] = "false",
            ["Telemetry:Environment"] = "prod",
            ["Telemetry:ServiceVersion"] = Digest
        });
        builder.AddOficinaObservability();
        builder.Services.AddSingleton<ICorrelationContext, CorrelationContext>();
        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddProcessor(new SimpleActivityExportProcessor(exporter)));
        using var host = builder.Build();
        var provider = host.Services.GetRequiredService<TracerProvider>();
        var resource = provider.GetResource().Attributes.ToDictionary();

        using var request = new Activity("test request").SetIdFormat(ActivityIdFormat.W3C).Start();
        request.ActivityTraceFlags = ActivityTraceFlags.Recorded;
        using var database = new ActivitySource("Npgsql");
        using (var span = database.StartActivity("postgresql", ActivityKind.Client)!)
        {
            span.SetTag("db.system.name", "postgresql");
            span.SetTag("db.query.text", "SELECT 'private'");
            span.SetTag("db.query.parameter.0", "private");
        }

        using var handler = new SocketsHttpHandler
        {
            UseProxy = false,
            ConnectCallback = (_, _) => ValueTask.FromException<Stream>(new IOException("test transport"))
        };
        using var client = new HttpClient(handler);
        await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("http://example.test/private?token=secret"));

        Assert.Equal("oficina-api", resource["service.name"]);
        Assert.Equal("prod", resource["deployment.environment"]);
        Assert.Equal(Digest, resource["service.version"]);
        var databaseSpan = Assert.Single(exporter.Spans, span => span.TraceId == request.TraceId && span.Source.Name == "Npgsql");
        var httpSpan = Assert.Single(exporter.Spans, span => span.TraceId == request.TraceId && span.Source.Name == "System.Net.Http");
        Assert.Equal(request.SpanId, databaseSpan.ParentSpanId);
        Assert.Equal(request.SpanId, httpSpan.ParentSpanId);
        Assert.Equal("postgresql", databaseSpan.GetTagItem("db.system.name"));
        Assert.Null(databaseSpan.GetTagItem("db.query.text"));
        Assert.Null(databaseSpan.GetTagItem("db.query.parameter.0"));
        Assert.Null(httpSpan.GetTagItem("url.full"));
    }

    [Fact]
    public void Exported_log_has_native_trace_ids_and_sanitized_message_and_properties()
    {
        const string traceId = "0123456789abcdef0123456789abcdef";
        const string spanId = "0123456789abcdef";
        var original = new LogEvent(DateTimeOffset.UtcNow, LogEventLevel.Error, new Exception("raw exception"),
            new MessageTemplateParser().Parse("Customer {email}"),
            [
                new("email", new ScalarValue("private@example.test")),
                new("traceId", new ScalarValue(traceId)),
                new("spanId", new ScalarValue(spanId)),
                new("correlationId", new ScalarValue("test-request")),
                new("SpanStartTimestamp", new ScalarValue(DateTime.UnixEpoch))
            ]);

        var exported = SanitizedLogSink.Sanitize(original);

        Assert.Equal(traceId, exported.TraceId?.ToHexString());
        Assert.Equal(spanId, exported.SpanId?.ToHexString());
        Assert.Equal("test-request", Assert.IsType<ScalarValue>(exported.Properties["correlationId"]).Value);
        Assert.Contains("[EMAIL]", exported.RenderMessage());
        Assert.Null(exported.Exception);
        Assert.Equal(nameof(Exception), Assert.IsType<ScalarValue>(exported.Properties["failureType"]).Value);
        Assert.DoesNotContain("raw exception", exported.Properties["exceptionChain"].ToString());
        Assert.DoesNotContain("SpanStartTimestamp", exported.Properties.Keys);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Otlp_switch_controls_all_three_signals(bool enabled)
    {
        var signals = new ConcurrentQueue<OtlpRequest>();
        const string key = "fake-ingest-key";
        var builder = Host.CreateApplicationBuilder();
        builder.Configuration.AddInMemoryCollection(new Dictionary<string, string?>
        {
            ["Telemetry:ExportEnabled"] = enabled.ToString(),
            ["Telemetry:ApiKey"] = key,
            ["Telemetry:Environment"] = "local",
            ["Telemetry:ServiceVersion"] = Digest
        });
        builder.AddOficinaObservability(() => new OtlpCapture(signals));
        builder.Services.AddSingleton<ICorrelationContext, CorrelationContext>();
        using (var host = builder.Build())
        {
            var traces = host.Services.GetRequiredService<TracerProvider>();
            var metrics = host.Services.GetRequiredService<MeterProvider>();
            using var database = new ActivitySource("Npgsql");
            using (database.StartActivity("trace payload", ActivityKind.Client))
            {
                host.Services.GetRequiredService<ILogger<TelemetryTests>>()
                    .LogWarning("Log payload for {Email}", "private@example.test");
            }

            var id = Guid.NewGuid();
            var now = DateTimeOffset.UtcNow;
            BusinessMetrics.Record(new ServiceOrderCreated(id, now));
            BusinessMetrics.Record(new ServiceOrderStatusChanged(id, ServiceOrderStatus.InDiagnosis,
                ServiceOrderStatus.AwaitingApproval, now.AddMinutes(-2), now));
            await Assert.ThrowsAsync<InvalidOperationException>(() => BusinessMetrics.TrackProcessingAsync(
                "UpdateServiceOrderUseCase", () => Task.FromException<int>(new InvalidOperationException("operation failed", new ServiceOrderTransitionRejectedException("private detail"))), CancellationToken.None));
            BusinessMetrics.RecordIntegrationFailure("smtp", "smtp_error");

            Assert.True(traces.ForceFlush());
            Assert.True(metrics.ForceFlush());
        }

        if (!enabled)
        {
            Assert.Empty(signals);
            return;
        }

        Assert.Equal(new[] { "/v1/logs", "/v1/metrics", "/v1/traces" }, signals.Select(signal => signal.Endpoint.AbsolutePath).Distinct().Order());
        Assert.All(signals, signal =>
        {
            Assert.Equal("https", signal.Endpoint.Scheme);
            Assert.Equal("otlp.nr-data.net", signal.Endpoint.Host);
            Assert.Equal("application/x-protobuf", signal.ContentType);
            Assert.Equal(key, signal.ApiKey);
            Assert.Contains("service.name", signal.Body);
            Assert.Contains("oficina-api", signal.Body);
            Assert.Contains("deployment.environment", signal.Body);
            Assert.Contains("local", signal.Body);
            Assert.Contains("service.version", signal.Body);
            Assert.Contains(Digest, signal.Body);
        });
        Assert.Contains(signals, signal => signal.Endpoint.AbsolutePath == "/v1/logs" && signal.Body.Contains("[EMAIL]"));
        var metricsBody = string.Concat(signals.Where(signal => signal.Endpoint.AbsolutePath == "/v1/metrics").Select(signal => signal.Body));
        foreach (var expected in new[] { BusinessMetrics.CreatedName, BusinessMetrics.StatusDurationName,
            BusinessMetrics.ProcessingFailuresName, BusinessMetrics.IntegrationFailuresName, "InDiagnosis", "invalid_transition", "smtp_error", "use_case", "integration", "reason", "{order}", "{failure}" })
            Assert.Contains(expected, metricsBody);
        Assert.All(signals, signal => Assert.DoesNotContain("private@example.test", signal.Body));
    }

    private sealed class ActivityCapture : BaseExporter<Activity>
    {
        public ConcurrentQueue<Activity> Spans { get; } = new();

        public override ExportResult Export(in Batch<Activity> batch)
        {
            foreach (var activity in batch)
                Spans.Enqueue(activity);
            return ExportResult.Success;
        }
    }

    private sealed record OtlpRequest(Uri Endpoint, string? ApiKey, string? ContentType, string Body);

    private sealed class OtlpCapture(ConcurrentQueue<OtlpRequest> requests) : HttpMessageHandler
    {
        protected override HttpResponseMessage Send(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            using var body = new MemoryStream();
            request.Content!.CopyTo(body, null, cancellationToken);
            return Capture(request, body.ToArray());
        }

        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
        {
            var bytes = await request.Content!.ReadAsByteArrayAsync(cancellationToken);
            return Capture(request, bytes);
        }

        private HttpResponseMessage Capture(HttpRequestMessage request, byte[] bytes)
        {
            requests.Enqueue(new(request.RequestUri!, request.Headers.GetValues("api-key").Single(),
                request.Content?.Headers.ContentType?.MediaType, Encoding.UTF8.GetString(bytes)));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new ByteArrayContent([]) };
        }
    }
}
