using Oficina.Api.ContractTests.Infrastructure;
using Oficina.Api.OpenApi;
using System.Text.Json;

namespace Oficina.Api.ContractTests.Contracts;

public sealed class JwtOpenApiContractTests(OficinaApiFactory factory) : IClassFixture<OficinaApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task OpenApi_should_describe_bearer_security_only_for_protected_operations()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));
        var root = document.RootElement;
        var bearer = root.GetProperty("components").GetProperty("securitySchemes").GetProperty("Bearer");

        Assert.Equal("http", bearer.GetProperty("type").GetString());
        Assert.Equal("bearer", bearer.GetProperty("scheme").GetString());
        Assert.Equal("JWT", bearer.GetProperty("bearerFormat").GetString());

        var paths = root.GetProperty("paths");
        Assert.True(paths.GetProperty("/api/v1/customers").GetProperty("get").GetProperty("security").GetArrayLength() > 0);
        Assert.False(paths.GetProperty("/api/v1/auth/token").GetProperty("post").TryGetProperty("security", out var tokenSecurity)
            && tokenSecurity.GetArrayLength() > 0);
    }

    [Theory]
    [InlineData("/api/v1/customers", "get", BearerSecurityOperationFilter.AdminProfile)]
    [InlineData("/api/v1/budgets", "get", BearerSecurityOperationFilter.AdminProfile)]
    [InlineData("/api/v1/stocks", "get", BearerSecurityOperationFilter.AdminProfile)]
    [InlineData("/api/v1/service-orders/{id}", "get", BearerSecurityOperationFilter.AdminOrCustomerProfile)]
    [InlineData("/api/v1/service-orders/{id}/track", "get", BearerSecurityOperationFilter.AdminOrCustomerProfile)]
    [InlineData("/api/v1/service-orders/track", "get", BearerSecurityOperationFilter.AdminOrCustomerProfile)]
    [InlineData("/api/v1/budgets/{id}/approve", "post", BearerSecurityOperationFilter.AdminOrCustomerProfile)]
    [InlineData("/api/v1/budgets/{id}/reject", "post", BearerSecurityOperationFilter.AdminOrCustomerProfile)]
    public async Task OpenApi_should_describe_the_profile_required_by_each_operation(
        string path, string method, string expectedProfile)
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));

        var description = OperationOf(document, path, method).GetProperty("description").GetString();

        Assert.StartsWith(expectedProfile, description);
    }

    [Fact]
    public async Task OpenApi_should_describe_a_profile_for_every_protected_operation()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));

        var withoutProfile = document.RootElement.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(operation => (Route: $"{operation.Name} {path.Name}", Operation: operation.Value)))
            .Where(item => item.Operation.TryGetProperty("security", out var security) && security.GetArrayLength() > 0)
            .Where(item => !item.Operation.TryGetProperty("description", out var description)
                || !(description.GetString()!.StartsWith(BearerSecurityOperationFilter.AdminProfile)
                    || description.GetString()!.StartsWith(BearerSecurityOperationFilter.AdminOrCustomerProfile)))
            .Select(item => item.Route)
            .ToList();

        Assert.Empty(withoutProfile);
    }

    [Fact]
    public async Task OpenApi_should_explain_that_the_customer_token_ignores_the_tracking_document()
    {
        using var document = JsonDocument.Parse(await _client.GetStringAsync("/swagger/v1/swagger.json"));
        var operation = OperationOf(document, "/api/v1/service-orders/track", "get");

        Assert.Contains("o parâmetro document é ignorado", operation.GetProperty("description").GetString());
        Assert.Contains("Obrigatório só para o admin", operation.GetProperty("parameters")[0].GetProperty("description").GetString());
    }

    private static JsonElement OperationOf(JsonDocument document, string path, string method) =>
        document.RootElement.GetProperty("paths").GetProperty(path).GetProperty(method);
}
