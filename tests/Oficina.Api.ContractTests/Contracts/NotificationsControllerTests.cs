using Oficina.Api.ContractTests.Infrastructure;
using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Oficina.Api.ContractTests.Contracts;

public sealed class NotificationsControllerTests(OficinaApiFactory factory) : IClassFixture<OficinaApiFactory>
{
    [Fact]
    public async Task Send_email_should_return_no_content()
    {
        using var client = ClientWith(TestTokens.Admin());

        var response = await client.PostAsJsonAsync("/api/v1/notifications/email", new { email = "cliente@example.com" });

        Assert.Equal(HttpStatusCode.NoContent, response.StatusCode);
    }

    [Fact]
    public async Task Send_email_should_reject_invalid_address()
    {
        using var client = ClientWith(TestTokens.Admin());

        var response = await client.PostAsJsonAsync("/api/v1/notifications/email", new { email = "invalid-email" });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Send_email_should_be_forbidden_for_a_customer_token()
    {
        using var client = ClientWith(TestTokens.Customer(Guid.NewGuid()));

        var response = await client.PostAsJsonAsync("/api/v1/notifications/email", new { email = "cliente@example.com" });

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("approveBudget")]
    [InlineData("rejectBudget")]
    public async Task Former_anonymous_budget_decision_routes_should_no_longer_exist(string route)
    {
        using var client = ClientWith(TestTokens.Admin());

        var response = await client.GetAsync($"/api/v1/notifications/{route}?budgetId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    private HttpClient ClientWith(string token)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
        return client;
    }
}
