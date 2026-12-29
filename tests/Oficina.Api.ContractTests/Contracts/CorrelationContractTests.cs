using System.Collections.Concurrent;
using System.Globalization;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Oficina.Api.ContractTests.Infrastructure;
using Oficina.Api.Observability;
using Oficina.Application.Common;
using Oficina.Application.Notifications;
using Oficina.Infrastructure.Notifications;
using Serilog;
using Serilog.Core;
using Serilog.Events;
using System.Net.Mail;

namespace Oficina.Api.ContractTests.Contracts;

public sealed class CorrelationContractTests
{
    [Fact]
    public async Task Separate_hosts_should_never_share_logger_sinks()
    {
        var firstCapture = new JsonCapture();
        var secondCapture = new JsonCapture();
        using var firstFactory = new OficinaApiFactory(configuration => configuration.WriteTo.Sink(firstCapture));
        using var secondFactory = new OficinaApiFactory(configuration => configuration.WriteTo.Sink(secondCapture));
        using var first = firstFactory.CreateClient();
        using var second = secondFactory.CreateClient();
        first.DefaultRequestHeaders.Add(CorrelationId.HeaderName, "first-host");
        second.DefaultRequestHeaders.Add(CorrelationId.HeaderName, "second-host");
        using var firstResponse = await first.GetAsync("/health");
        using var secondResponse = await second.GetAsync("/health");
        Assert.Equal("first-host", Assert.Single(firstCapture.Entries, IsCompletion).GetProperty("correlationId").GetString());
        Assert.Equal("second-host", Assert.Single(secondCapture.Entries, IsCompletion).GetProperty("correlationId").GetString());
    }

    [Theory]
    [InlineData("/health", 200)]
    [InlineData("/", 302)]
    [InlineData("/api/v1/customers", 401)]
    [InlineData("/missing-customer@example.test", 404)]
    public async Task Responses_should_echo_correlation_and_log_final_status(string path, int status)
    {
        var capture = new JsonCapture();
        using var factory = new OficinaApiFactory(configuration => configuration.WriteTo.Sink(capture));
        using var client = factory.CreateClient(new() { AllowAutoRedirect = false });
        using var request = new HttpRequestMessage(HttpMethod.Get, path);
        request.Headers.Add(CorrelationId.HeaderName, "contract-request");
        request.Headers.Add("traceparent", "00-4bf92f3577b34da6a3ce929d0e0e4736-00f067aa0ba902b7-01");

        using var response = await client.SendAsync(request);

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("contract-request", response.Headers.GetValues(CorrelationId.HeaderName).Single());
        var completed = Assert.Single(capture.Entries, IsCompletion);
        Assert.Equal(status, completed.GetProperty("statusCode").GetInt32());
        Assert.Equal("contract-request", completed.GetProperty("correlationId").GetString());
        Assert.Equal("4bf92f3577b34da6a3ce929d0e0e4736", completed.GetProperty("traceId").GetString());
        Assert.True(completed.GetProperty("durationMs").GetDouble() >= 0);
        Assert.DoesNotContain("customer@example.test", string.Join("", capture.Entries));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Missing_identifiers_should_use_gateway_or_generate_uuid(bool gateway)
    {
        using var factory = new OficinaApiFactory();
        using var client = factory.CreateClient();
        using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
        if (gateway) request.Headers.Add(CorrelationId.GatewayHeaderName, "JKJaXmPLvHcESHA=");
        using var response = await client.SendAsync(request);
        var identifier = response.Headers.GetValues(CorrelationId.HeaderName).Single();
        if (gateway) Assert.Equal("JKJaXmPLvHcESHA=", identifier);
        else Assert.True(Guid.TryParse(identifier, out _));
    }

    [Theory]
    [InlineData(false, 400)]
    [InlineData(true, 500)]
    public async Task Handled_failures_should_keep_header_and_final_status_without_logging_personal_data(bool unexpected, int status)
    {
        var capture = new JsonCapture();
        using var factory = new OficinaApiFactory(configuration => configuration.WriteTo.Sink(capture));
        using var configured = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailTransport>();
            services.AddSingleton<IEmailTransport>(new ThrowingTransport(unexpected));
        }));
        using var client = configured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Admin());
        client.DefaultRequestHeaders.Add(CorrelationId.HeaderName, "error-request");

        using var response = await client.PostAsJsonAsync("/api/v1/notifications/email", new { email = "customer@example.test" });

        Assert.Equal(status, (int)response.StatusCode);
        Assert.Equal("error-request", response.Headers.GetValues(CorrelationId.HeaderName).Single());
        var entry = Assert.Single(capture.Entries, IsCompletion);
        Assert.Equal(status, entry.GetProperty("statusCode").GetInt32());
        Assert.Equal("api/v1/notifications/email", entry.GetProperty("route").GetString());
        var json = string.Join("", capture.Entries);
        Assert.DoesNotContain("customer@example.test", json);
        Assert.DoesNotContain(TestDocuments.ValidCpf(12345), json);
        if (unexpected)
        {
            using var body = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
            Assert.Equal(JsonValueKind.Null, body.RootElement.GetProperty("detail").ValueKind);
        }
    }

    [Fact]
    public async Task Tracking_query_and_validation_payload_should_not_appear_in_logs()
    {
        var capture = new JsonCapture();
        using var factory = new OficinaApiFactory(configuration => configuration.WriteTo.Sink(capture));
        using var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Admin());
        var cpf = TestDocuments.ValidCpf(12345);
        using var tracking = await client.GetAsync($"/api/v1/service-orders/track?document={cpf}&email=customer@example.test");
        using var validation = await client.PostAsJsonAsync("/api/v1/notifications/email", new { email = "invalid-email" });
        Assert.Equal(HttpStatusCode.OK, tracking.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, validation.StatusCode);
        Assert.True(validation.Headers.Contains(CorrelationId.HeaderName));
        Assert.Equal(2, capture.Entries.Count(IsCompletion));
        var json = string.Join("", capture.Entries);
        Assert.DoesNotContain(cpf, json);
        Assert.DoesNotContain("customer@example.test", json);
        Assert.DoesNotContain("invalid-email", json);
        Assert.DoesNotContain("?document=", json);
    }

    [Fact]
    public async Task Concurrent_requests_should_keep_identifiers_isolated()
    {
        var capture = new JsonCapture();
        using var factory = new OficinaApiFactory(configuration => configuration.WriteTo.Sink(capture));
        using var client = factory.CreateClient();
        await Task.WhenAll(Enumerable.Range(0, 20).Select(async index =>
        {
            var identifier = $"parallel-request-{index}";
            using var request = new HttpRequestMessage(HttpMethod.Get, "/health");
            request.Headers.Add(CorrelationId.HeaderName, identifier);
            using var response = await client.SendAsync(request);
            Assert.Equal(identifier, response.Headers.GetValues(CorrelationId.HeaderName).Single());
        }));
        var completions = capture.Entries.Where(IsCompletion).ToArray();
        Assert.Equal(20, completions.Length);
        Assert.Equal(20, completions.Select(entry => entry.GetProperty("correlationId").GetString()).Distinct().Count());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Smtp_delivery_should_share_request_scope_and_message_header(bool fails)
    {
        var capture = new JsonCapture();
        var sender = new CapturingSmtpSender(fails);
        using var factory = new OficinaApiFactory(configuration => configuration.WriteTo.Sink(capture));
        using var configured = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailTransport>();
            services.AddScoped<IEmailTransport, SmtpEmailTransport>();
            services.RemoveAll<ISmtpMessageSender>();
            services.AddSingleton<ISmtpMessageSender>(sender);
        }));
        using var client = configured.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Admin());
        client.DefaultRequestHeaders.Add(CorrelationId.HeaderName, "smtp-request");
        using var response = await client.PostAsJsonAsync("/api/v1/notifications/email", new { email = "customer@example.test" });

        Assert.Equal(fails ? HttpStatusCode.InternalServerError : HttpStatusCode.NoContent, response.StatusCode);
        Assert.Equal("smtp-request", sender.CorrelationId);
        var entries = capture.Entries.Where(entry => entry.GetProperty("correlationId").GetString() == "smtp-request").ToArray();
        Assert.Contains(entries, entry => entry.GetProperty("message").GetString()!.StartsWith(fails ? "SMTP delivery failed." : "SMTP delivery completed."));
        if (fails)
        {
            var failure = Assert.Single(entries, entry => entry.GetProperty("message").GetString()!.StartsWith("SMTP delivery failed."));
            Assert.Equal(nameof(SmtpException), failure.GetProperty("properties").GetProperty("failureType").GetString());
            Assert.DoesNotContain("sensitive-server-message", failure.GetRawText());
        }
        Assert.Single(entries, IsCompletion);
        Assert.Single(entries.Select(entry => entry.GetProperty("traceId").GetString()).Distinct());
        Assert.DoesNotContain("customer@example.test", string.Join("", capture.Entries));
    }

    [Fact]
    public async Task Smtp_delivery_outside_http_should_keep_the_application_correlation_scope()
    {
        var capture = new JsonCapture();
        var sender = new CapturingSmtpSender(false);
        using var factory = new OficinaApiFactory(configuration => configuration.WriteTo.Sink(capture));
        using var configured = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.RemoveAll<IEmailTransport>();
            services.AddScoped<IEmailTransport, SmtpEmailTransport>();
            services.RemoveAll<ISmtpMessageSender>();
            services.AddSingleton<ISmtpMessageSender>(sender);
        }));
        using var scope = configured.Services.CreateScope();
        var correlation = scope.ServiceProvider.GetRequiredService<ICorrelationContext>();
        var smtp = scope.ServiceProvider.GetRequiredService<IEmailTransport>();

        using (correlation.BeginScope("background-smtp"))
            await smtp.SendAsync("recipient@example.test", "Test", "Test", false, CancellationToken.None);

        var delivery = Assert.Single(capture.Entries,
            entry => entry.GetProperty("message").GetString()!.StartsWith("SMTP delivery completed.", StringComparison.Ordinal));
        Assert.Equal("background-smtp", delivery.GetProperty("correlationId").GetString());
        Assert.Equal("background-smtp", sender.CorrelationId);
    }

    private static bool IsCompletion(JsonElement entry) => entry.GetProperty("message").GetString()!.StartsWith("HTTP request completed.", StringComparison.Ordinal);

    private sealed class ThrowingTransport(bool unexpected) : IEmailTransport
    {
        public Task SendAsync(string recipient, string subject, string body, bool isHtml, CancellationToken cancellationToken)
        {
            var message = $"customer@example.test {TestDocuments.ValidCpf(12345)}";
            throw unexpected ? new Exception(message) : new ArgumentException(message);
        }
    }

    private sealed class CapturingSmtpSender(bool fails) : ISmtpMessageSender
    {
        public string? CorrelationId { get; private set; }
        public Task SendAsync(MailMessage message, SmtpOptions options, CancellationToken cancellationToken)
        {
            CorrelationId = message.Headers[Application.Common.CorrelationId.HeaderName];
            if (fails) throw new SmtpException("customer@example.test sensitive-server-message");
            return Task.CompletedTask;
        }
    }

    private sealed class JsonCapture : ILogEventSink
    {
        public ConcurrentQueue<JsonElement> Entries { get; } = new();
        public void Emit(LogEvent logEvent)
        {
            using var writer = new StringWriter(CultureInfo.InvariantCulture);
            new SafeJsonLogFormatter().Format(logEvent, writer);
            using var document = JsonDocument.Parse(writer.ToString());
            Entries.Enqueue(document.RootElement.Clone());
        }
    }
}
