using System.Diagnostics;
using System.Globalization;
using System.Text.Json;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.AspNetCore.Routing.Patterns;
using Microsoft.Extensions.Logging;
using Oficina.Api.Observability;
using Oficina.Application.Common;
using Oficina.Infrastructure.Observability;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using Serilog.Extensions.Logging;

namespace Oficina.Tests.Api;

public sealed class StructuredLoggingTests
{
    [Theory]
    [InlineData("CPF 529.982.247-25", "CPF [CPF]")]
    [InlineData("52998224725", "[CPF]")]
    [InlineData("customer+tag@example.test", "[EMAIL]")]
    [InlineData("josé@exemplo.com.br", "[EMAIL]")]
    public void Masker_should_hide_documents_and_complete_email_addresses(string input, string expected) =>
        Assert.Equal(expected, SensitiveDataMasker.Mask(input));

    [Fact]
    public void Formatter_should_preserve_digit_sequences_inside_w3c_identifiers()
    {
        var capture = new JsonCapture();
        using var logger = ObservabilityExtensions.ConfigureLogger(new LoggerConfiguration()).WriteTo.Sink(capture).CreateLogger();
        const string trace = "12345678901abcde12345678901abcde";
        const string span = "12345678901abcde";
        logger.ForContext("traceId", trace).ForContext("spanId", span).Information("Request metadata.");
        var entry = Assert.Single(capture.Entries);
        Assert.Equal(trace, entry.GetProperty("traceId").GetString());
        Assert.Equal(span, entry.GetProperty("spanId").GetString());
    }
    [Theory]
    [InlineData(null, null, null)]
    [InlineData("client-request", "gateway-request", "client-request")]
    [InlineData(null, "gateway-request", "gateway-request")]
    [InlineData("", "gateway-request", "gateway-request")]
    [InlineData("bad id", "gateway-request", "gateway-request")]
    [InlineData("529.982.247-25", null, null)]
    [InlineData("request-52998224725", null, null)]
    [InlineData("person@example.test", null, null)]
    [InlineData("id\r\ninjected", null, null)]
    public async Task Middleware_should_resolve_identifier_and_log_timing(string? supplied, string? gateway, string? expected)
    {
        var capture = new JsonCapture();
        using var factory = CreateLoggerFactory(capture);
        var context = CreateContext();
        if (supplied is not null) context.Request.Headers[CorrelationId.HeaderName] = supplied;
        if (gateway is not null) context.Request.Headers[CorrelationId.GatewayHeaderName] = gateway;
        var correlation = new CorrelationContext();
        string? observed = null;
        var middleware = new CorrelationMiddleware(_ =>
        {
            observed = correlation.CorrelationId;
            return Task.CompletedTask;
        }, factory.CreateLogger<CorrelationMiddleware>());

        await middleware.InvokeAsync(context, correlation, new SteppingTimeProvider());

        if (expected is null) Assert.True(Guid.TryParse(observed, out _));
        else Assert.Equal(expected, observed);
        Assert.Null(correlation.CorrelationId);
        var entry = Assert.Single(capture.Entries);
        Assert.Equal(observed, entry.GetProperty("correlationId").GetString());
        Assert.Equal("api/v1/example/{id:guid}", entry.GetProperty("route").GetString());
        Assert.Equal(125, entry.GetProperty("durationMs").GetDouble());
        Assert.Equal(200, entry.GetProperty("statusCode").GetInt32());
        Assert.Equal(32, entry.GetProperty("traceId").GetString()!.Length);
        Assert.Equal(16, entry.GetProperty("spanId").GetString()!.Length);
    }

    [Fact]
    public async Task Middleware_should_reject_multiple_and_oversized_values()
    {
        var capture = new JsonCapture();
        using var factory = CreateLoggerFactory(capture);
        foreach (var values in new[] { new[] { "one", "two" }, new[] { new string('a', 129) } })
        {
            var context = CreateContext();
            context.Request.Headers[CorrelationId.HeaderName] = values;
            context.Request.Headers[CorrelationId.GatewayHeaderName] = "gateway-fallback";
            var correlation = new CorrelationContext();
            await new CorrelationMiddleware(_ =>
            {
                Assert.Equal("gateway-fallback", correlation.CorrelationId);
                return Task.CompletedTask;
            }, factory.CreateLogger<CorrelationMiddleware>()).InvokeAsync(context, correlation, TimeProvider.System);
        }
    }

    [Fact]
    public async Task Middleware_should_preserve_existing_trace_and_span()
    {
        using var activity = new Activity("upstream").SetIdFormat(ActivityIdFormat.W3C).Start();
        var capture = new JsonCapture();
        using var factory = CreateLoggerFactory(capture);
        await new CorrelationMiddleware(_ => Task.CompletedTask, factory.CreateLogger<CorrelationMiddleware>())
            .InvokeAsync(CreateContext(), new CorrelationContext(), TimeProvider.System);
        var entry = Assert.Single(capture.Entries);
        Assert.Equal(activity.TraceId.ToHexString(), entry.GetProperty("traceId").GetString());
        Assert.Equal(activity.SpanId.ToHexString(), entry.GetProperty("spanId").GetString());
        Assert.Same(activity, Activity.Current);
    }

    [Theory]
    [InlineData(false, 500, "Error", "failed")]
    [InlineData(true, 499, "Warning", "aborted")]
    public async Task Middleware_should_log_failure_once_and_restore_scope(bool canceled, int statusCode, string level, string outcome)
    {
        var capture = new JsonCapture();
        using var factory = CreateLoggerFactory(capture);
        var correlation = new CorrelationContext();
        var context = CreateContext();
        using var cancellation = new CancellationTokenSource();
        context.RequestAborted = cancellation.Token;
        var middleware = new CorrelationMiddleware(_ =>
        {
            if (canceled)
            {
                cancellation.Cancel();
                throw new OperationCanceledException(cancellation.Token);
            }
            throw new Exception("52998224725 customer@example.test");
        }, factory.CreateLogger<CorrelationMiddleware>());

        await Assert.ThrowsAnyAsync<Exception>(() => middleware.InvokeAsync(context, correlation, TimeProvider.System));

        var entry = Assert.Single(capture.Entries);
        Assert.Equal(statusCode, entry.GetProperty("statusCode").GetInt32());
        Assert.Equal(level, entry.GetProperty("level").GetString());
        Assert.Equal(outcome, entry.GetProperty("properties").GetProperty("outcome").GetString());
        Assert.Equal(200, context.Response.StatusCode);
        Assert.Null(correlation.CorrelationId);
    }

    [Fact]
    public async Task Logs_inside_child_operations_should_use_current_span_and_keep_request_correlation()
    {
        var capture = new JsonCapture();
        using var factory = CreateLoggerFactory(capture);
        using var requestActivity = new Activity("request").SetIdFormat(ActivityIdFormat.W3C).Start();
        var context = CreateContext();
        context.Request.Headers[CorrelationId.HeaderName] = "child-operation-request";
        string? childSpan = null;
        await new CorrelationMiddleware(_ =>
        {
            using var activity = new Activity("dependency").Start();
            childSpan = activity.SpanId.ToHexString();
            factory.CreateLogger<StructuredLoggingTests>().LogInformation("Dependency operation.");
            return Task.CompletedTask;
        }, factory.CreateLogger<CorrelationMiddleware>()).InvokeAsync(context, new CorrelationContext(), TimeProvider.System);

        var child = Assert.Single(capture.Entries, entry => entry.GetProperty("message").GetString() == "Dependency operation.");
        Assert.Equal(childSpan, child.GetProperty("spanId").GetString());
        Assert.Equal(requestActivity.TraceId.ToHexString(), child.GetProperty("traceId").GetString());
        Assert.Equal("child-operation-request", child.GetProperty("correlationId").GetString());
        var completion = Assert.Single(capture.Entries, entry => entry.GetProperty("statusCode").ValueKind == JsonValueKind.Number);
        Assert.Equal(requestActivity.SpanId.ToHexString(), completion.GetProperty("spanId").GetString());
    }

    [Fact]
    public void Formatter_should_mask_rendered_messages_nested_properties_and_exception_data()
    {
        var capture = new JsonCapture();
        using var logger = ObservabilityExtensions.ConfigureLogger(new LoggerConfiguration()).WriteTo.Sink(capture).CreateLogger();
        var failure = new Exception("customer@example.test 529.982.247-25 internal-customer-name");
        failure.Data["private"] = "private-value";
        logger.Error(failure, "Literal customer@example.test 529.982.247-25, nested {@payload}, secret {password}",
            new { note = "customer@example.test", entries = new[] { "52998224725", "customer@example.test" },
                values = new Dictionary<string, object> { ["customer@example.test"] = 52998224725L }, name = "Customer Name" }, "test-secret-value");

        var entry = Assert.Single(capture.Entries);
        var json = entry.GetRawText();
        foreach (var secret in new[] { "customer@example.test", "529.982.247-25", "52998224725", "Customer Name", "internal-customer-name", "private-value", "test-secret-value" })
            Assert.DoesNotContain(secret, json);
        Assert.Contains("[CPF]", json);
        Assert.Contains("[EMAIL]", json);
        Assert.Equal(nameof(Exception), entry.GetProperty("properties").GetProperty("failureType").GetString());
        Assert.Equal(JsonValueKind.Null, entry.GetProperty("correlationId").ValueKind);
        Assert.Equal(TimeSpan.Zero, entry.GetProperty("timestamp").GetDateTimeOffset().Offset);
    }

    [Fact]
    public void Framework_events_should_exclude_raw_sql_urls_and_exception_messages()
    {
        var capture = new JsonCapture();
        using var logger = ObservabilityExtensions.ConfigureLogger(new LoggerConfiguration()).WriteTo.Sink(capture).CreateLogger();
        logger.ForContext("SourceContext", "Microsoft.EntityFrameworkCore.Database.Command")
            .Warning(new Exception("Customer Name"), "SQL {sql}, URL {url}", "SELECT 'Customer Name'", "https://example.test?name=CustomerName");
        var json = Assert.Single(capture.Entries).GetRawText();
        Assert.DoesNotContain("Customer", json);
        Assert.DoesNotContain("SELECT", json);
        Assert.DoesNotContain("https", json);
        Assert.Contains("Microsoft.EntityFrameworkCore.Database.Command", json);
    }

    private static DefaultHttpContext CreateContext()
    {
        var context = new DefaultHttpContext();
        context.Request.Method = "GET";
        context.SetEndpoint(new RouteEndpoint(_ => Task.CompletedTask,
            RoutePatternFactory.Parse("api/v1/example/{id:guid}"), 0, EndpointMetadataCollection.Empty, "example"));
        return context;
    }

    private static ILoggerFactory CreateLoggerFactory(JsonCapture capture) => new SerilogLoggerFactory(
        ObservabilityExtensions.ConfigureLogger(new LoggerConfiguration()).WriteTo.Sink(capture).CreateLogger(), dispose: true);

    private sealed class SteppingTimeProvider : TimeProvider
    {
        private long _timestamp;
        public override long TimestampFrequency => 1000;
        public override long GetTimestamp() => Interlocked.Add(ref _timestamp, 125);
    }

    private sealed class JsonCapture : ILogEventSink
    {
        public List<JsonElement> Entries { get; } = [];
        public void Emit(LogEvent logEvent)
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            new SafeJsonLogFormatter().Format(logEvent, writer);
            var json = writer.ToString();
            Assert.Single(json.Split('\n', StringSplitOptions.RemoveEmptyEntries));
            using var document = JsonDocument.Parse(json);
            Entries.Add(document.RootElement.Clone());
        }
    }
}
