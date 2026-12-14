using System.Net;
using System.Text.Json;
using Oficina.Api.ContractTests.Infrastructure;
using Oficina.Application.Common;

namespace Oficina.Api.ContractTests.Contracts;

[CollectionDefinition(nameof(ConsoleLoggingContractTests), DisableParallelization = true)]
public sealed class ConsoleLoggingCollection;

[Collection(nameof(ConsoleLoggingContractTests))]
public sealed class ConsoleLoggingContractTests
{
    [Fact]
    public async Task Default_host_should_write_sanitized_request_json_to_stdout()
    {
        var originalOutput = Console.Out;
        using var capture = new StringWriter();
        const string identifier = "stdout-contract-request";
        const string healthIdentifier = "stdout-health-request";

        try
        {
            Console.SetOut(capture);
            using var factory = new OficinaApiFactory();
            using var client = factory.CreateClient();
            using var request = new HttpRequestMessage(HttpMethod.Get, "/missing?email=private%40example.test");
            request.Headers.Add(CorrelationId.HeaderName, identifier);
            using var response = await client.SendAsync(request);
            Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);

            using var healthRequest = new HttpRequestMessage(HttpMethod.Get, "/health/live");
            healthRequest.Headers.Add(CorrelationId.HeaderName, healthIdentifier);
            using var healthResponse = await client.SendAsync(healthRequest);
            Assert.Equal(HttpStatusCode.OK, healthResponse.StatusCode);
        }
        finally
        {
            Console.SetOut(originalOutput);
        }

        var output = capture.ToString();
        var completions = output.Split('\n', StringSplitOptions.RemoveEmptyEntries)
            .Where(line => line.Contains("HTTP request completed.", StringComparison.Ordinal)).ToArray();
        var line = Assert.Single(completions, line => line.Contains(identifier, StringComparison.Ordinal));
        using var parsed = JsonDocument.Parse(line);
        Assert.Equal(identifier, parsed.RootElement.GetProperty("correlationId").GetString());
        Assert.Equal(404, parsed.RootElement.GetProperty("statusCode").GetInt32());
        Assert.Equal("<unmatched>", parsed.RootElement.GetProperty("route").GetString());
        Assert.DoesNotContain("private", output);
        Assert.DoesNotContain(completions, line => line.Contains(healthIdentifier, StringComparison.Ordinal));
    }
}
