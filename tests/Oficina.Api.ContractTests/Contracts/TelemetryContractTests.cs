using System.Net;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.DependencyInjection;
using Oficina.Api.ContractTests.Infrastructure;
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

    private sealed class MetricsCapture : BaseExporter<Metric>
    {
        public List<string> Meters { get; } = [];
        public List<RequestDuration> RequestDurations { get; } = [];

        public override ExportResult Export(in Batch<Metric> batch)
        {
            foreach (var metric in batch)
            {
                Meters.Add(metric.MeterName);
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
}

// The ASP.NET Core meter is process-wide across WebApplicationFactory instances.
[CollectionDefinition("HTTP telemetry", DisableParallelization = true)]
public sealed class HttpTelemetryCollection;
