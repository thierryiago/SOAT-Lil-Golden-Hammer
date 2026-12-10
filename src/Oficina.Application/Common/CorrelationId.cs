using System.Text.RegularExpressions;

namespace Oficina.Application.Common;

public static partial class CorrelationId
{
    public const string HeaderName = "X-Correlation-Id";
    public const string GatewayHeaderName = "X-Gateway-Request-Id";

    public static bool IsValid(string? value) =>
        value is { Length: > 0 and <= 128 }
        && value.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '-' or '_')
        && !CpfPattern().IsMatch(value);

    public static string Create()
    {
        string identifier;
        do { identifier = Guid.NewGuid().ToString("D"); }
        while (!IsValid(identifier));
        return identifier;
    }

    // Reject personal documents even when embedded in an otherwise valid identifier.
    [GeneratedRegex(@"(?<![0-9])[0-9]{3}\.?[0-9]{3}\.?[0-9]{3}-?[0-9]{2}(?![0-9])")]
    private static partial Regex CpfPattern();
}
