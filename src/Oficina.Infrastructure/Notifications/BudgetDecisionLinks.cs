using Microsoft.Extensions.Options;
using Oficina.Domain.Customers;

namespace Oficina.Infrastructure.Notifications;

public sealed class BudgetDecisionLinks(IOptions<AppOptions> options)
{
    private const int CnpjLength = 14;

    private readonly string _publicBaseUrl = new Uri(options.Value.PublicBaseUrl)
        .GetLeftPart(UriPartial.Path)
        .TrimEnd('/');

    public string CustomerToken() =>
        $"{_publicBaseUrl}/auth/cpf";

    public string Approve(Guid budgetId) =>
        $"{_publicBaseUrl}/api/v1/budgets/{budgetId}/approve";

    public string Reject(Guid budgetId) =>
        $"{_publicBaseUrl}/api/v1/budgets/{budgetId}/reject";

    public string InstructionsHtml(Guid budgetId, string customerDocument) =>
        IsCnpj(customerDocument)
            ? ContactWorkshopHtml(budgetId)
            : CpfInstructionsHtml(budgetId);

    private string CpfInstructionsHtml(Guid budgetId) =>
        "<h3>Como aprovar ou recusar</h3>" +
        "<ol>" +
        $"<li>Obtenha o seu token de acesso com <code>POST {CustomerToken()}</code>, " +
        "o header <code>Content-Type: application/json</code> e o corpo " +
        "<code>{ \"cpf\": \"SEU_CPF\" }</code>.</li>" +
        $"<li>Para aprovar, envie <code>POST {Approve(budgetId)}</code>. " +
        $"Para recusar, envie <code>POST {Reject(budgetId)}</code>. " +
        "Nos dois casos, use o header <code>Authorization: Bearer &lt;token&gt;</code>.</li>" +
        "</ol>";

    private static string ContactWorkshopHtml(Guid budgetId) =>
        "<h3>Como aprovar ou recusar</h3>" +
        "<p>Para aprovar ou recusar este orçamento, entre em contato com a oficina " +
        $"e informe o ID do orçamento: <strong>{budgetId}</strong>.</p>";

    private static bool IsCnpj(string customerDocument) =>
        Customer.NormalizeDocument(customerDocument).Length == CnpjLength;
}
