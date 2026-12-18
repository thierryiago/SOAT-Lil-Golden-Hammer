using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Oficina.Api.ContractTests.Infrastructure;
using Oficina.Application.Metrics;
using Oficina.Application.ServiceOrders;
using Oficina.Domain.Customers;
using Oficina.Domain.Vehicles;
using Oficina.Domain.WorkshopServices;
using Oficina.Infrastructure.Persistence;
using OpenTelemetry;
using OpenTelemetry.Metrics;
using OpenTelemetry.Resources;

namespace Oficina.Api.ContractTests.Contracts;

[Collection("HTTP telemetry")]
public sealed class TelemetryContractTests
{
    [Fact]
    public async Task Request_latency_groups_distinct_ids_under_the_same_route_template()
    {
        var exporter = new MetricsCapture();
        using var factory = new OficinaApiFactory();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
            services.AddOpenTelemetry().WithMetrics(metrics => metrics.AddReader(new BaseExportingMetricReader(exporter)
            {
                TemporalityPreference = MetricReaderTemporalityPreference.Delta
            }))));
        using var client = app.CreateClient();

        for (var request = 0; request < 2; request++)
        {
            using var response = await client.GetAsync($"/api/v1/customers/{Guid.NewGuid()}?token=private");
            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
        }

        var provider = app.Services.GetRequiredService<MeterProvider>();
        Assert.True(provider.ForceFlush());

        var resources = provider.GetResource().Attributes.ToDictionary();
        Assert.Equal("oficina-api", resources["service.name"]);
        Assert.Equal("local", resources["deployment.environment"]);
        Assert.Equal("dev", resources["service.version"]);
        Assert.Contains("System.Runtime", exporter.Meters);
        var point = Assert.Single(exporter.RequestDurations,
            point => point.Route.TrimStart('/') == "api/v1/customers/{id:guid}" && point.Method == "GET");
        Assert.Equal("s", point.Unit);
        Assert.Equal(AggregationTemporality.Delta, point.Temporality);
        Assert.Equal(2, point.Count);
    }

    [Fact]
    public async Task Business_metrics_export_persisted_orders_status_durations_and_failure_dimensions()
    {
        var exporter = new MetricsCapture();
        var clock = new TestClock();
        using var factory = new OficinaApiFactory();
        using var app = factory.WithWebHostBuilder(builder => builder.ConfigureServices(services =>
        {
            services.AddSingleton<TimeProvider>(clock);
            services.AddOpenTelemetry().WithMetrics(metrics => metrics.AddReader(new BaseExportingMetricReader(exporter)
            {
                TemporalityPreference = MetricReaderTemporalityPreference.Delta
            }));
            services.AddHttpClient("webhook").ConfigurePrimaryHttpMessageHandler(() => new FailedWebhook());
        }));
        using var client = app.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", TestTokens.Admin());
        var customer = Customer.Create("Metrics Customer", "metrics@example.test", "11999990000", TestDocuments.ValidCpf(1));
        var vehicle = Vehicle.Create(customer.Id, "ABC1D23", "Test", "Car", 2020, EnumVehicleCategory.Car);
        var service = WorkshopService.Create("Metrics Service", "Test service", 50m, 30);
        using (var scope = app.Services.CreateScope())
        {
            var context = scope.ServiceProvider.GetRequiredService<AppDbContext>();
            context.AddRange(customer, vehicle, service);
            await context.SaveChangesAsync();
        }

        using var standard = await client.PostAsJsonAsync("/api/v1/service-orders", new OpenServiceOrderRequest(customer.Id, vehicle.Id, "Standard"));
        Assert.Equal(HttpStatusCode.Created, standard.StatusCode);
        using var withItems = await client.PostAsJsonAsync("/api/v1/service-orders/with-items", new OpenServiceOrderWithItemsRequest(
            new(customer.Document), new(vehicle.Plate), "With items", [service.Id]));
        Assert.Equal(HttpStatusCode.Created, withItems.StatusCode);
        var order = (await withItems.Content.ReadFromJsonAsync<ServiceOrderDetailResponse>())!;

        using var invalid = await client.PostAsync($"/api/v1/service-orders/{order.Id}/finalize", null);
        Assert.Equal(HttpStatusCode.BadRequest, invalid.StatusCode);
        using var approve = await client.PostAsync($"/api/v1/service-orders/{order.Id}/approve", null);
        Assert.Equal(HttpStatusCode.OK, approve.StatusCode);
        clock.Now = clock.Now.AddMinutes(10);
        using var finalize = await client.PostAsync($"/api/v1/service-orders/{order.Id}/finalize", null);
        Assert.Equal(HttpStatusCode.OK, finalize.StatusCode);
        clock.Now = clock.Now.AddMinutes(5);
        using var deliver = await client.PostAsync($"/api/v1/service-orders/{order.Id}/deliver", null);
        Assert.Equal(HttpStatusCode.OK, deliver.StatusCode);
        using var webhook = app.Services.GetRequiredService<IHttpClientFactory>().CreateClient("webhook");
        using var webhookResponse = await webhook.PostAsync("https://webhook.example.test", null);
        Assert.Equal(HttpStatusCode.ServiceUnavailable, webhookResponse.StatusCode);

        Assert.True(app.Services.GetRequiredService<MeterProvider>().ForceFlush());
        var points = exporter.BusinessPoints;
        Assert.Equal(2d, Assert.Single(points, point => point.Name == BusinessMetrics.CreatedName).Value);
        var durations = points.Where(point => point.Name == BusinessMetrics.StatusDurationName).ToArray();
        Assert.Equal(2, durations.Length);
        Assert.Equal(600d, Assert.Single(durations, point => (string?)point.Tags["status"] == "InExecution").Value);
        Assert.Equal(300d, Assert.Single(durations, point => (string?)point.Tags["status"] == "Finalized").Value);
        Assert.All(durations, point => Assert.Equal("s", point.Unit));
        var processing = Assert.Single(points, point => point.Name == BusinessMetrics.ProcessingFailuresName);
        Assert.Equal("invalid_transition", processing.Tags["reason"]);
        Assert.Equal("FinalizeServiceOrderUseCase", processing.Tags["use_case"]);
        var integration = Assert.Single(points, point => point.Name == BusinessMetrics.IntegrationFailuresName);
        Assert.Equal("webhook", integration.Tags["integration"]);
        Assert.Equal("http_5xx", integration.Tags["reason"]);
        Assert.All(points, point => Assert.Equal(AggregationTemporality.Delta, point.Temporality));
    }

    private sealed class TestClock : TimeProvider
    {
        public DateTimeOffset Now { get; set; } = new(2026, 1, 1, 10, 0, 0, TimeSpan.Zero);
        public override DateTimeOffset GetUtcNow() => Now;
    }

    private sealed class FailedWebhook : HttpMessageHandler
    {
        protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken) =>
            Task.FromResult(new HttpResponseMessage(HttpStatusCode.ServiceUnavailable));
    }

    private sealed class MetricsCapture : BaseExporter<Metric>
    {
        public List<string> Meters { get; } = [];
        public List<RequestDuration> RequestDurations { get; } = [];
        public List<BusinessPoint> BusinessPoints { get; } = [];

        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                Meters.Add(metric.MeterName);
                if (metric.MeterName == BusinessMetrics.MeterName)
                {
                    foreach (ref readonly var point in metric.GetMetricPoints())
                    {
                        var tags = new Dictionary<string, object?>();
                        foreach (var tag in point.Tags)
                            tags[tag.Key] = tag.Value;
                        double value;
                        if (metric.Name == BusinessMetrics.StatusDurationName)
                        {
                            _ = point.GetExponentialHistogramData();
                            value = point.GetHistogramSum();
                        }
                        else
                        {
                            value = point.GetSumLong();
                        }
                        BusinessPoints.Add(new(metric.Name, metric.Unit, metric.Temporality, value, tags));
                    }
                    continue;
                }
                if (metric.Name != "http.server.request.duration")
                    continue;

                foreach (ref readonly var point in metric.GetMetricPoints())
                {
                    string? route = null;
                    string? method = null;
                    foreach (var tag in point.Tags)
                    {
                        if (tag.Key == "http.route") route = tag.Value as string;
                        if (tag.Key == "http.request.method") method = tag.Value as string;
                    }
                    if (route is null || method is null)
                        continue;

                    // This accessor supports exponential histograms only.
                    _ = point.GetExponentialHistogramData();
                    RequestDurations.Add(new(route, method, metric.Unit, metric.Temporality, point.GetHistogramCount()));
                }
            }
            return ExportResult.Success;
        }
    }

    private sealed record RequestDuration(string Route, string Method, string Unit, AggregationTemporality Temporality, long Count);
    private sealed record BusinessPoint(string Name, string Unit, AggregationTemporality Temporality, double Value, Dictionary<string, object?> Tags);
}

// The ASP.NET Core meter is process-wide across WebApplicationFactory instances.
[CollectionDefinition("HTTP telemetry", DisableParallelization = true)]
public sealed class HttpTelemetryCollection;
