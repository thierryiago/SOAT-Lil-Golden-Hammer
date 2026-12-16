using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Oficina.Api.Authentication;
using Oficina.Api.ContractTests.Infrastructure;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using Xunit.Abstractions;

namespace Oficina.Api.ContractTests.Contracts;

// Covers docs/analise-gaps-e-cenarios-faltantes.md, section 2.1 (items 1-5): the security/authorization
// boundary of the API as it stands today. BudgetsController, MetricsController, SchedulesController and
// NotificationsController are administrative and
// require a token (Budgets gained [Authorize] in ARCH-25); and the technical token issued by
// /auth/token carries role=admin, so it can call any administrative endpoint (customer tokens are
// covered by CustomerAuthorizationTests). These tests lock in that behavior as a guard against
// accidental regression in either direction.
public sealed class AnonymousEndpointsTests(OficinaApiFactory factory, ITestOutputHelper output)
    : IClassFixture<OficinaApiFactory>
{
    // Item 1 - GET /api/v1/budgets and GET /api/v1/budgets/{id} without a token must be 401.
    [Fact]
    public async Task Budgets_list_without_token_should_return_unauthorized()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/budgets?page=1&pageSize=20");
        Log("GET /api/v1/budgets (no Authorization header)", response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Budget_by_id_without_token_should_return_unauthorized()
    {
        using var client = factory.CreateClient();

        // Unknown id on purpose: authentication must be checked before the lookup, so the answer
        // is 401 and not 404 (404 would mean BudgetsController lost its [Authorize] attribute).
        var response = await client.GetAsync($"/api/v1/budgets/{Guid.NewGuid()}");
        Log("GET /api/v1/budgets/{id} (no Authorization header)", response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task Send_email_notification_without_token_should_return_unauthorized()
    {
        using var client = factory.CreateClient();

        var response = await client.PostAsJsonAsync(
            "/api/v1/notifications/email",
            new { email = "anonymous.notification@example.com" });
        Log("POST /api/v1/notifications/email (no Authorization header)", response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // Item 3 - GET /api/v1/metrics/... without a token must be 401 (administrative route).
    [Fact]
    public async Task Metrics_route_without_token_should_return_unauthorized()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/metrics/workshop-service/execution-time");
        Log("GET /api/v1/metrics/workshop-service/execution-time (no Authorization header)", response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // Item 4 - GET /api/v1/schedules without a token must be 401 (administrative route).
    [Fact]
    public async Task Schedules_route_without_token_should_return_unauthorized()
    {
        using var client = factory.CreateClient();

        var response = await client.GetAsync("/api/v1/schedules");
        Log("GET /api/v1/schedules (no Authorization header)", response);

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    // Item 5 - the token issued by the anonymous /auth/token endpoint (no credentials yet, see
    // AUTH-3) carries role=admin and can perform any administrative operation, including a
    // destructive one.
    [Fact]
    public async Task Technical_token_should_be_able_to_perform_any_administrative_operation()
    {
        using var client = factory.CreateClient();

        var tokenResponse = await client.PostAsync("/api/v1/auth/token", content: null);
        var accessToken = (await tokenResponse.Content.ReadFromJsonAsync<AccessTokenResponse>())!.AccessToken;
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", accessToken);
        Log("Issue technical token (no credentials required, role=admin)", tokenResponse);

        // Opening a service order, deleting a customer, adjusting stock... any administrative
        // action is reachable with the exact same token. Here: create then delete a mechanic.
        var createResponse = await client.PostAsJsonAsync(
            "/api/v1/mechanics",
            new { name = $"RBAC probe mechanic {Guid.NewGuid():N}" });
        Log("Create mechanic with the generic token", createResponse);
        Assert.Equal(HttpStatusCode.Created, createResponse.StatusCode);
        var mechanicId = (await createResponse.Content.ReadFromJsonAsync<MechanicIdOnly>())!.Id;

        var deleteResponse = await client.DeleteAsync($"/api/v1/mechanics/{mechanicId}");
        Log("Delete (destructive, administrative) the same mechanic with the same generic token", deleteResponse);
        Assert.Equal(HttpStatusCode.NoContent, deleteResponse.StatusCode);
    }

    [Fact]
    public void Only_swagger_redirect_token_issuance_and_health_checks_should_be_anonymous()
    {
        var anonymousRoutes = factory.Services.GetRequiredService<EndpointDataSource>().Endpoints
            .OfType<RouteEndpoint>()
            .Where(endpoint => endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null
                || endpoint.Metadata.GetMetadata<IAuthorizeData>() is null)
            .Select(endpoint => endpoint.RoutePattern.RawText!.TrimStart('/'))
            .Distinct()
            .Order()
            .ToList();
        output.WriteLine(string.Join(Environment.NewLine, anonymousRoutes));

        Assert.Equal(["", "api/v1/auth/token", "health", "health/live", "health/ready"], anonymousRoutes);
    }

    private sealed record MechanicIdOnly(Guid Id);

    private void Log(string scenario, HttpResponseMessage response) =>
        output.WriteLine($"[{scenario}] -> {(int)response.StatusCode} {response.StatusCode}");
}
