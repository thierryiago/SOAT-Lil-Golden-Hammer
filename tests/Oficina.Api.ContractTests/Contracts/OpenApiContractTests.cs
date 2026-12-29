using Oficina.Api.ContractTests.Infrastructure;
using System.Text.Json;

namespace Oficina.Api.ContractTests.Contracts;

public sealed class OpenApiContractTests(OficinaApiFactory factory) : IClassFixture<OficinaApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task OpenApi_should_document_optional_correlation_header_and_response()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));
        var operation = document.RootElement.GetProperty("paths").GetProperty("/api/v1/notifications/email").GetProperty("post");
        var parameter = Assert.Single(operation.GetProperty("parameters").EnumerateArray(),
            parameter => parameter.GetProperty("name").GetString() == "X-Correlation-Id");
        Assert.Equal("header", parameter.GetProperty("in").GetString());
        Assert.False(parameter.TryGetProperty("required", out var required) && required.GetBoolean());
        Assert.Matches(parameter.GetProperty("schema").GetProperty("pattern").GetString()!, "aB12+/xyz=");
        Assert.True(operation.GetProperty("responses").GetProperty("204").GetProperty("headers").TryGetProperty("X-Correlation-Id", out _));
    }

    [Fact]
    public async Task OpenApi_should_require_the_bearer_token_on_every_operation_except_token_issuance()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));
        var operations = document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(operation => (Key: $"{operation.Name.ToUpperInvariant()} {path.Name}", Operation: operation.Value)))
            .ToList();

        var withoutToken = operations
            .Where(item => !item.Operation.TryGetProperty("security", out var security) || security.GetArrayLength() == 0)
            .Select(item => item.Key)
            .ToList();

        Assert.Equal(["POST /api/v1/auth/token"], withoutToken);
        Assert.Contains(operations, item => item.Key == "GET /api/v1/service-orders/{id}/track");
        Assert.Contains(operations, item => item.Key == "GET /api/v1/service-orders/track");
        Assert.Contains(operations, item => item.Key == "POST /api/v1/budgets/{id}/approve");
        Assert.Contains(operations, item => item.Key == "POST /api/v1/budgets/{id}/reject");
        Assert.DoesNotContain(operations, item => item.Key.Contains("approveBudget") || item.Key.Contains("rejectBudget"));
    }

    [Fact]
    public async Task OpenApi_should_publish_only_versioned_administrative_paths_and_dtos()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));
        var paths = document.RootElement.GetProperty("paths").EnumerateObject().Select(path => path.Name).ToList();
        var schemas = document.RootElement.GetProperty("components").GetProperty("schemas").EnumerateObject().Select(schema => schema.Name).ToList();

        Assert.All(paths, path => Assert.StartsWith("/api/v1/", path));
        Assert.Contains("ServiceOrderListItemResponse", schemas);
        Assert.Contains("ServiceOrderDetailResponse", schemas);
        foreach (var schemaName in new[] { "ServiceOrderListItemResponse", "ServiceOrderDetailResponse" })
        {
            var statusSchema = document.RootElement.GetProperty("components").GetProperty("schemas")
                .GetProperty(schemaName).GetProperty("properties").GetProperty("status");
            Assert.Equal("string", statusSchema.GetProperty("type").GetString());
        }
        Assert.Contains("WorkshopServiceExecutionTimeResponse", schemas);
        Assert.DoesNotContain("ServiceOrder", schemas);
        Assert.DoesNotContain("ServiceOrderHistory", schemas);
    }
}
