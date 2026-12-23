using Microsoft.Extensions.Options;
using Oficina.Infrastructure.Notifications;

namespace Oficina.Tests.Infrastructure;

public sealed class BudgetDecisionLinksTests
{
    [Theory]
    [InlineData("https://oficina.example.test", "https://oficina.example.test")]
    [InlineData("https://oficina.example.test/", "https://oficina.example.test")]
    [InlineData("https://gateway.example.test/prod", "https://gateway.example.test/prod")]
    [InlineData("https://gateway.example.test/prod/", "https://gateway.example.test/prod")]
    public void Links_should_keep_the_public_base_url_path(string publicBaseUrl, string expectedBaseUrl)
    {
        var budgetId = Guid.NewGuid();
        var links = LinksFor(publicBaseUrl);

        Assert.Equal($"{expectedBaseUrl}/auth/cpf", links.CustomerToken());
        Assert.Equal($"{expectedBaseUrl}/api/v1/budgets/{budgetId}/approve", links.Approve(budgetId));
        Assert.Equal($"{expectedBaseUrl}/api/v1/budgets/{budgetId}/reject", links.Reject(budgetId));
    }

    [Theory]
    [InlineData("52998224725")]
    [InlineData("529.982.247-25")]
    public void Instructions_should_show_how_to_send_the_cpf(string customerDocument)
    {
        var instructions = LinksFor("https://oficina.example.test").InstructionsHtml(Guid.NewGuid(), customerDocument);

        Assert.Contains("<code>Content-Type: application/json</code>", instructions);
        Assert.Contains("<code>{ \"cpf\": \"SEU_CPF\" }</code>", instructions);
    }

    [Theory]
    [InlineData("11222333000181")]
    [InlineData("11.222.333/0001-81")]
    public void Instructions_should_ask_a_cnpj_customer_to_contact_the_workshop(string customerDocument)
    {
        var budgetId = Guid.NewGuid();

        var instructions = LinksFor("https://oficina.example.test").InstructionsHtml(budgetId, customerDocument);

        Assert.Contains("entre em contato com a oficina", instructions);
        Assert.Contains($"<strong>{budgetId}</strong>", instructions);
        Assert.DoesNotContain("/auth/cpf", instructions);
        Assert.DoesNotContain("SEU_CPF", instructions);
    }

    private static BudgetDecisionLinks LinksFor(string publicBaseUrl) =>
        new(Options.Create(new AppOptions { PublicBaseUrl = publicBaseUrl }));
}
