using Microsoft.Extensions.Options;
using Oficina.Domain.Customers;

namespace Oficina.Infrastructure.Notifications;

public sealed class BudgetDecisionLinks(IOptions<AppOptions> options)
{
    private const int CnpjLength = 14;

    private readonly string _publicBaseUrl = new Uri(options.Value.PublicBaseUrl)
        .GetLeftPart(UriPartial.Path)
        .TrimEnd('/');

    public string DecisionPage(Guid budgetId) =>
        $"{_publicBaseUrl}/budget-decision/index.html?budgetId={budgetId}";

    public string InstructionsHtml(Guid budgetId, string customerDocument) =>
        IsCnpj(customerDocument)
            ? ContactWorkshopHtml(budgetId)
            : DecisionPageHtml(budgetId);

    private string DecisionPageHtml(Guid budgetId) =>
        "<h3>Como aprovar ou recusar</h3>" +
        $"<p><a href=\"{DecisionPage(budgetId)}\">Aprovar ou recusar o orçamento</a></p>" +
        "<p>A página pede o seu CPF para confirmar que o orçamento é seu.</p>";

    private static string ContactWorkshopHtml(Guid budgetId) =>
        "<h3>Como aprovar ou recusar</h3>" +
        "<p>Para aprovar ou recusar este orçamento, entre em contato com a oficina " +
        $"e informe o ID do orçamento: <strong>{budgetId}</strong>.</p>";

    private static bool IsCnpj(string customerDocument) =>
        Customer.NormalizeDocument(customerDocument).Length == CnpjLength;
}
