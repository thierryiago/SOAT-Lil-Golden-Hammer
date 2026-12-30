using System.Diagnostics.Metrics;
using System.Net;
using System.Net.Mail;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Microsoft.Extensions.Options;
using Oficina.Application.Common;
using Oficina.Application.Metrics;
using Oficina.Application.ServiceOrders.UseCases;
using Oficina.Domain.Customers;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.Vehicles;
using Oficina.Infrastructure;
using Oficina.Infrastructure.Notifications;
using Oficina.Infrastructure.Observability;
using Oficina.Infrastructure.Persistence;

namespace Oficina.Tests.Infrastructure;

[CollectionDefinition("Business metrics", DisableParallelization = true)]
public sealed class BusinessMetricsCollection;

[Collection("Business metrics")]
public sealed class BusinessMetricsTests
{
    private static readonly DateTimeOffset Start = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);

    [Fact]
    public async Task Both_opening_paths_count_only_persisted_orders_and_skip_synthetic_diagnosis()
    {
        using var capture = new MeasurementCapture();
        await using var context = new AppDbContext(MemoryOptions());
        var standard = OpenOrder();
        var withItems = OpenOrder();
        AddWorkshopService(withItems);
        withItems.RequestApprovalOnOpening(Start.AddMinutes(1));

        Assert.Empty(capture.Measurements);
        context.AddRange(standard, withItems);
        await context.SaveChangesAsync();
        await context.SaveChangesAsync();

        Assert.Equal(2, capture.For(BusinessMetrics.CreatedName).Sum(point => point.Value));
        Assert.All(capture.For(BusinessMetrics.CreatedName), point => Assert.Equal("{order}", point.Unit));
        Assert.Empty(capture.For(BusinessMetrics.StatusDurationName));
        Assert.Empty(standard.DomainEvents);
        Assert.Empty(withItems.DomainEvents);
    }

    [Fact]
    public async Task Status_durations_survive_reload_and_measure_separate_execution_periods()
    {
        using var capture = new MeasurementCapture();
        var options = MemoryOptions();
        var order = OpenOrder();
        order.Update(Guid.NewGuid(), null, "Checklist", null, null);
        order.UpdateStatus(occurredAt: Start.AddMinutes(1));
        order.UpdateStatus(occurredAt: Start.AddMinutes(2));
        AddWorkshopService(order);
        await using (var context = new AppDbContext(options))
        {
            context.Add(order);
            await context.SaveChangesAsync();
        }

        await using (var context = new AppDbContext(options))
        {
            order = (await new ServiceOrderRepository(context).GetByIdAsync(order.Id, CancellationToken.None))!;
            Assert.Empty(order.DomainEvents);
            Assert.Equal(Start.AddMinutes(2), order.StatusEnteredAt);
            order.UpdateStatus(occurredAt: Start.AddMinutes(12));
            await context.SaveChangesAsync();
            order.UpdateStatus(clientApproved: true, occurredAt: Start.AddMinutes(20));
            await context.SaveChangesAsync();
            order.UpdateStatus(occurredAt: Start.AddMinutes(21)); // No status change.
            await context.SaveChangesAsync();
            order.RequestReapproval(true, Start.AddMinutes(30));
            await context.SaveChangesAsync();
            order.UpdateStatus(clientApproved: true, occurredAt: Start.AddMinutes(40));
            await context.SaveChangesAsync();
            order.UpdateStatus(finalized: true, occurredAt: Start.AddMinutes(60));
            await context.SaveChangesAsync();
            order.UpdateStatus(delivered: true, occurredAt: Start.AddMinutes(65));
            await context.SaveChangesAsync();
        }

        var durations = capture.For(BusinessMetrics.StatusDurationName);
        Assert.Equal(new[] { ("InDiagnosis", 600d), ("InExecution", 600d), ("InExecution", 1200d), ("Finalized", 300d) },
            durations.Select(point => ((string)point.Tags["status"]!, point.Value)));
        Assert.All(durations, point => Assert.Equal("s", point.Unit));
        Assert.Single(capture.For(BusinessMetrics.CreatedName));
    }

    [Fact]
    public async Task Unknown_legacy_timestamp_is_skipped_and_next_status_is_measured()
    {
        using var capture = new MeasurementCapture();
        await using var context = new AppDbContext(MemoryOptions());
        var order = OpenOrder();
        context.Add(order);
        context.Entry(order).Property(x => x.Status).CurrentValue = ServiceOrderStatus.InExecution;
        context.Entry(order).Property(x => x.StatusEnteredAt).CurrentValue = null;
        await context.SaveChangesAsync();
        order.UpdateStatus(finalized: true, occurredAt: Start.AddHours(1));
        await context.SaveChangesAsync();
        order.UpdateStatus(delivered: true, occurredAt: Start.AddHours(2));
        await context.SaveChangesAsync();

        var point = Assert.Single(capture.For(BusinessMetrics.StatusDurationName));
        Assert.Equal("Finalized", point.Tags["status"]);
        Assert.Equal(3600, point.Value);
    }

    [Fact]
    public async Task Concurrent_transition_is_measured_once()
    {
        using var capture = new MeasurementCapture();
        var options = MemoryOptions();
        var order = OpenOrder();
        AddWorkshopService(order);
        order.RequestApprovalOnOpening(Start);
        order.UpdateStatus(clientApproved: true, occurredAt: Start);
        await using (var context = new AppDbContext(options))
        {
            context.Add(order);
            await context.SaveChangesAsync();
        }

        await using var first = new AppDbContext(options);
        await using var second = new AppDbContext(options);
        var firstOrder = await first.ServiceOrders.SingleAsync();
        var secondOrder = await second.ServiceOrders.SingleAsync();
        firstOrder.UpdateStatus(finalized: true, occurredAt: Start.AddHours(1));
        secondOrder.UpdateStatus(finalized: true, occurredAt: Start.AddHours(2));
        await first.SaveChangesAsync();
        var conflict = await Assert.ThrowsAsync<ConflictException>(() => second.SaveChangesAsync());
        Assert.IsType<DbUpdateConcurrencyException>(conflict.InnerException);

        Assert.Equal(3600, Assert.Single(capture.For(BusinessMetrics.StatusDurationName)).Value);
    }

    [Fact]
    public async Task Order_creation_is_only_measured_after_the_transaction_commits()
    {
        using var capture = new MeasurementCapture();
        await using var connection = new SqliteConnection("Data Source=:memory:");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection).Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();
        var customer = Customer.Create("Test Customer", "customer@example.test", "11999990000", "11144477735");
        var vehicle = Vehicle.Create(customer.Id, "ABC1D23", "Test", "Car", 2020, EnumVehicleCategory.Car);
        context.AddRange(customer, vehicle);
        await context.SaveChangesAsync();
        var unitOfWork = new UnitOfWork(context);

        await Assert.ThrowsAsync<InvalidOperationException>(() => unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            context.Add(ServiceOrder.Open(customer.Id, vehicle.Id, "Rolled back", Start));
            await context.SaveChangesAsync(token);
            Assert.Empty(capture.For(BusinessMetrics.CreatedName));
            throw new InvalidOperationException("Simulated transaction failure.");
        }, CancellationToken.None));

        Assert.Empty(capture.For(BusinessMetrics.CreatedName));
        Assert.Empty(await context.ServiceOrders.ToListAsync());

        await unitOfWork.ExecuteInTransactionAsync(async token =>
        {
            context.Add(ServiceOrder.Open(customer.Id, vehicle.Id, "Committed", Start));
            await context.SaveChangesAsync(token);
            Assert.Empty(capture.For(BusinessMetrics.CreatedName));
        }, CancellationToken.None);

        Assert.Equal(1, Assert.Single(capture.For(BusinessMetrics.CreatedName)).Value);
    }

    [Fact]
    public async Task Failed_database_write_records_failure_but_creation_only_after_retry_succeeds()
    {
        using var capture = new MeasurementCapture();
        await using var connection = new SqliteConnection("Data Source=:memory:;Foreign Keys=True");
        await connection.OpenAsync();
        var options = new DbContextOptionsBuilder<AppDbContext>().UseSqlite(connection)
            .AddInterceptors(new DatabaseCommandFailureInterceptor(), new DatabaseConnectionFailureInterceptor()).Options;
        await using var context = new AppDbContext(options);
        await context.Database.EnsureCreatedAsync();
        var customer = Customer.Create("Test Customer", "customer@example.test", "11999990000", "11144477735");
        var vehicle = Vehicle.Create(customer.Id, "ABC1D23", "Test", "Car", 2020, EnumVehicleCategory.Car);
        context.Add(ServiceOrder.Open(customer.Id, vehicle.Id, "Test", Start));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        Assert.Empty(capture.For(BusinessMetrics.CreatedName));
        var failure = Assert.Single(capture.For(BusinessMetrics.IntegrationFailuresName));
        Assert.Equal("database", failure.Tags["integration"]);
        Assert.Equal("command_error", failure.Tags["reason"]);

        context.AddRange(customer, vehicle);
        context.SaveChanges();
        Assert.Single(capture.For(BusinessMetrics.CreatedName));
    }

    [Fact]
    public async Task Failed_database_connection_is_recorded_once()
    {
        using var capture = new MeasurementCapture();
        var missingFile = Path.Combine(Path.GetTempPath(), $"oficina-{Guid.NewGuid()}.db");
        var options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(new SqliteConnectionStringBuilder { DataSource = missingFile, Mode = SqliteOpenMode.ReadOnly }.ToString())
            .AddInterceptors(new DatabaseCommandFailureInterceptor(), new DatabaseConnectionFailureInterceptor()).Options;
        await using var context = new AppDbContext(options);
        await Assert.ThrowsAsync<SqliteException>(() => context.Database.OpenConnectionAsync());

        var point = Assert.Single(capture.For(BusinessMetrics.IntegrationFailuresName));
        Assert.Equal("database", point.Tags["integration"]);
        Assert.Equal("connection", point.Tags["reason"]);
    }

    [Fact]
    public async Task Rejected_transition_and_missing_resource_are_counted_at_use_case_boundary()
    {
        using var capture = new MeasurementCapture();
        await using var context = new AppDbContext(MemoryOptions());
        var order = OpenOrder();
        context.Add(order);
        await context.SaveChangesAsync();
        var useCase = new FinalizeServiceOrderUseCase(new ServiceOrderRepository(context),
            new ServiceOrderHistoryRepository(context), null!);

        await Assert.ThrowsAsync<ServiceOrderValidationException>(() => useCase.ExecuteAsync(order.Id, CancellationToken.None));
        await Assert.ThrowsAsync<KeyNotFoundException>(() => useCase.ExecuteAsync(Guid.NewGuid(), CancellationToken.None));

        var points = capture.For(BusinessMetrics.ProcessingFailuresName);
        Assert.Equal(new[] { "validation", "not_found" }, points.Select(point => point.Tags["reason"]));
        Assert.All(points, point =>
        {
            Assert.Equal("{failure}", point.Unit);
            Assert.Equal(nameof(FinalizeServiceOrderUseCase), point.Tags["use_case"]);
        });
        Assert.Empty(capture.For(BusinessMetrics.StatusDurationName));
    }

    [Fact]
    public async Task Unexpected_processing_failure_preserves_exception_and_caller_cancellation_is_excluded()
    {
        using var capture = new MeasurementCapture();
        var exception = new IOException("private detail");
        Assert.Same(exception, await Assert.ThrowsAsync<IOException>(() => BusinessMetrics.TrackProcessingAsync(
            "ExampleUseCase", () => Task.FromException<int>(exception), CancellationToken.None)));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => BusinessMetrics.TrackProcessingAsync(
            "ExampleUseCase", () => Task.FromCanceled<int>(canceled.Token), canceled.Token));

        var point = Assert.Single(capture.For(BusinessMetrics.ProcessingFailuresName));
        Assert.Equal("unexpected", point.Tags["reason"]);
        Assert.Equal(2, point.Tags.Count);
    }

    [Fact]
    public async Task Smtp_configuration_and_delivery_failures_are_counted_once_each()
    {
        using var capture = new MeasurementCapture();
        var failure = new SmtpException("private@example.test");
        var options = new SmtpOptions { Host = "smtp.example.test", From = "sender@example.test" };
        var transport = new SmtpEmailTransport(Options.Create(options), new CorrelationContext(),
            new FailingSmtpSender(failure), NullLogger<SmtpEmailTransport>.Instance, TimeProvider.System);
        Assert.Same(failure, await Assert.ThrowsAsync<SmtpException>(() => transport.SendAsync(
            "customer@example.test", "Subject", "Body", false, CancellationToken.None)));
        transport = new SmtpEmailTransport(Options.Create(new SmtpOptions()), new CorrelationContext(),
            new FailingSmtpSender(failure), NullLogger<SmtpEmailTransport>.Instance, TimeProvider.System);
        await Assert.ThrowsAsync<InvalidOperationException>(() => transport.SendAsync(
            "customer@example.test", "Subject", "Body", false, CancellationToken.None));

        var points = capture.For(BusinessMetrics.IntegrationFailuresName);
        Assert.Equal(new[] { "smtp_error", "configuration" }, points.Select(point => point.Tags["reason"]));
        Assert.All(points, point => Assert.Equal("smtp", point.Tags["integration"]));
    }

    [Theory]
    [InlineData(HttpStatusCode.OK, null)]
    [InlineData(HttpStatusCode.BadRequest, "http_4xx")]
    [InlineData(HttpStatusCode.ServiceUnavailable, "http_5xx")]
    public async Task Named_webhook_client_records_only_unsuccessful_responses(HttpStatusCode status, string? reason)
    {
        using var capture = new MeasurementCapture();
        var services = new ServiceCollection();
        services.AddInfrastructure("Host=localhost;Database=test", new ConfigurationBuilder().Build());
        services.AddHttpClient("webhook").ConfigurePrimaryHttpMessageHandler(() => new FakeHttpHandler(
            _ => Task.FromResult(new HttpResponseMessage(status))));
        using var provider = services.BuildServiceProvider();
        using var client = provider.GetRequiredService<IHttpClientFactory>().CreateClient("webhook");
        using var response = await client.GetAsync("https://webhook.example.test");
        Assert.Equal(status, response.StatusCode);

        var points = capture.For(BusinessMetrics.IntegrationFailuresName);
        if (reason is null)
            Assert.Empty(points);
        else
        {
            var point = Assert.Single(points);
            Assert.Equal("webhook", point.Tags["integration"]);
            Assert.Equal(reason, point.Tags["reason"]);
        }
    }

    [Fact]
    public async Task Webhook_timeout_is_counted_and_caller_cancellation_is_excluded()
    {
        using var capture = new MeasurementCapture();
        using var timeoutHandler = new WebhookFailureMetricsHandler(TimeSpan.Zero)
        {
            InnerHandler = new FakeHttpHandler(async token =>
            {
                await Task.Delay(Timeout.InfiniteTimeSpan, token);
                return new HttpResponseMessage();
            })
        };
        using var timeoutClient = new HttpClient(timeoutHandler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => timeoutClient.GetAsync("https://webhook.example.test"));
        using var canceled = new CancellationTokenSource();
        canceled.Cancel();
        using var cancelHandler = new WebhookFailureMetricsHandler { InnerHandler = new FakeHttpHandler(
            token => Task.FromCanceled<HttpResponseMessage>(token)) };
        using var cancelClient = new HttpClient(cancelHandler);
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => cancelClient.GetAsync("https://webhook.example.test", canceled.Token));

        Assert.Equal("timeout", Assert.Single(capture.For(BusinessMetrics.IntegrationFailuresName)).Tags["reason"]);
    }

    [Fact]
    public async Task Webhook_connection_error_is_recorded_without_changing_the_exception()
    {
        using var capture = new MeasurementCapture();
        var error = new HttpRequestException(HttpRequestError.ConnectionError, "private URL");
        using var handler = new WebhookFailureMetricsHandler
        {
            InnerHandler = new FakeHttpHandler(_ => Task.FromException<HttpResponseMessage>(error))
        };
        using var client = new HttpClient(handler);
        Assert.Same(error, await Assert.ThrowsAsync<HttpRequestException>(() => client.GetAsync("https://webhook.example.test")));

        var point = Assert.Single(capture.For(BusinessMetrics.IntegrationFailuresName));
        Assert.Equal("webhook", point.Tags["integration"]);
        Assert.Equal("connection", point.Tags["reason"]);
        Assert.Equal(2, point.Tags.Count);
    }

    private static DbContextOptions<AppDbContext> MemoryOptions() => new DbContextOptionsBuilder<AppDbContext>()
        .UseInMemoryDatabase(Guid.NewGuid().ToString()).Options;

    private static ServiceOrder OpenOrder() => ServiceOrder.Open(Guid.NewGuid(), Guid.NewGuid(), "Test order", Start);

    private static void AddWorkshopService(ServiceOrder order) =>
        order.AddWorkshopService(ServiceOrderWorkshop.Create(order.Id, Guid.NewGuid()));

    private sealed class FailingSmtpSender(Exception failure) : ISmtpMessageSender
    {
        public Task SendAsync(MailMessage message, SmtpOptions options, CancellationToken cancellationToken) => Task.FromException(failure);
    }

    private sealed class FakeHttpHandler(Func<CancellationToken, Task<HttpResponseMessage>> send) : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) => send(cancellationToken);
    }

    private sealed record Measurement(string Name, string? Unit, double Value, Dictionary<string, object?> Tags);

    private sealed class MeasurementCapture : IDisposable
    {
        private readonly MeterListener _listener = new();
        public List<Measurement> Measurements { get; } = [];

        public MeasurementCapture()
        {
            _listener.InstrumentPublished = (instrument, listener) =>
            {
                if (instrument.Meter.Name == BusinessMetrics.MeterName)
                    listener.EnableMeasurementEvents(instrument);
            };
            _listener.SetMeasurementEventCallback<long>((instrument, value, tags, _) => Record(instrument, value, tags));
            _listener.SetMeasurementEventCallback<double>((instrument, value, tags, _) => Record(instrument, value, tags));
            _listener.Start();
        }

        private void Record(Instrument instrument, double value, ReadOnlySpan<KeyValuePair<string, object?>> tags) =>
            Measurements.Add(new(instrument.Name, instrument.Unit, value, tags.ToArray().ToDictionary()));

        public Measurement[] For(string name) => Measurements.Where(point => point.Name == name).ToArray();

        public void Dispose() => _listener.Dispose();
    }
}
