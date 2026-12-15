using System.Text.RegularExpressions;

namespace Oficina.Application.Common;

public static partial class CorrelationId
{
    public const string HeaderName = "X-Correlation-Id";
    public const string GatewayHeaderName = "X-Gateway-Request-Id";
    public const string LogProperty = "correlationId";
    public const string HeaderPattern = "^[A-Za-z0-9._+/=-]+$";

    public static bool IsValid(string? value) =>
        value is { Length: > 0 and <= 128 }
        && HeaderRegex().IsMatch(value)
        && (Guid.TryParse(value, out _) || !PersonalDocument().IsMatch(value));

    public static string Create() => Guid.NewGuid().ToString("D");

    // The OpenAPI pattern uses $, which in .NET also matches before a trailing newline.
    [GeneratedRegex(HeaderPattern + @"\z")]
    private static partial Regex HeaderRegex();

    [GeneratedRegex(PersonalDocumentPatterns.Cnpj + "|" + PersonalDocumentPatterns.Cpf)]
    private static partial Regex PersonalDocument();
}
