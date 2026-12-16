using Microsoft.Extensions.Options;

namespace Oficina.Infrastructure.Notifications;

public sealed class BudgetDecisionLinks(IOptions<AppOptions> options)
{
    private readonly string _publicBaseUrl = new Uri(options.Value.PublicBaseUrl)
        .GetLeftPart(UriPartial.Authority);

    public string CustomerToken() =>
        $"{_publicBaseUrl}/auth/cpf";

    public string Approve(Guid budgetId) =>
        $"{_publicBaseUrl}/api/v1/budgets/{budgetId}/approve";

    public string Reject(Guid budgetId) =>
        $"{_publicBaseUrl}/api/v1/budgets/{budgetId}/reject";

    public string InstructionsHtml(Guid budgetId) =>
        "<h3>Como aprovar ou recusar</h3>" +
        "<ol>" +
        $"<li>Obtenha o seu token de acesso enviando o seu CPF para <code>POST {CustomerToken()}</code>.</li>" +
        $"<li>Para aprovar, envie <code>POST {Approve(budgetId)}</code>. " +
        $"Para recusar, envie <code>POST {Reject(budgetId)}</code>. " +
        "Nos dois casos, use o header <code>Authorization: Bearer &lt;token&gt;</code>.</li>" +
        "</ol>";
}
