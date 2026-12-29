using System.Net;
using Oficina.Api.ContractTests.Infrastructure;

namespace Oficina.Api.ContractTests.Contracts;

public sealed class BudgetDecisionPageTests(OficinaApiFactory factory) : IClassFixture<OficinaApiFactory>
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Page_should_open_without_token_and_ask_for_the_cpf()
    {
        var response = await _client.GetAsync($"/budget-decision/index.html?budgetId={Guid.NewGuid()}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        var html = await response.Content.ReadAsStringAsync();
        Assert.Contains("name=\"cpf\"", html);
        Assert.Contains("value=\"approve\"", html);
        Assert.Contains("value=\"reject\"", html);
    }

    [Theory]
    [InlineData("budget-decision.js", "text/javascript")]
    [InlineData("budget-decision.css", "text/css")]
    public async Task Page_should_load_its_assets(string asset, string mediaType)
    {
        Assert.Contains($"\"{asset}\"", await _client.GetStringAsync("/budget-decision/index.html"));

        var response = await _client.GetAsync($"/budget-decision/{asset}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(mediaType, response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Script_should_get_the_customer_token_before_sending_the_decision()
    {
        var script = await _client.GetStringAsync("/budget-decision/budget-decision.js");

        Assert.Contains("\"../auth/cpf\"", script);
        Assert.Contains("`../api/v1/budgets/${budgetId}/${decision}`", script);
        Assert.Contains("Authorization: `Bearer ${accessToken}`", script);
    }
}
