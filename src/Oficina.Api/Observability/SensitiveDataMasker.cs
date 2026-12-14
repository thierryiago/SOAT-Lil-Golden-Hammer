using System.Text.RegularExpressions;
using Oficina.Application.Common;

namespace Oficina.Api.Observability;

public static partial class SensitiveDataMasker
{
    private const string EmailCharacter = """[^\s<>(),;:"'@]""";
    private const string Email = "(?<!" + EmailCharacter + ")" + EmailCharacter + "+?(?:@|%40)" + EmailCharacter + "+";
    private const string Uuid = @"(?<![0-9A-Za-z])(?:[0-9a-f]{8}-(?:[0-9a-f]{4}-){3}[0-9a-f]{12}|[0-9a-f]{32})(?![0-9A-Za-z])";
    private const string Phone = @"(?<![0-9])(?:\+55[ .-]?)?(?:\([0-9]{2}\)[ .-]?|[0-9]{2}[ .-])(?:9[ .-]?)?[0-9]{4}[ .-][0-9]{4}(?![0-9])";

    public static string Mask(string value) => SensitiveText().Replace(value, match =>
        match.Groups["email"].Success ? "[EMAIL]"
        : match.Groups["uuid"].Success ? match.Value
        : match.Groups["cnpj"].Success ? "[CNPJ]"
        : match.Groups["phone"].Success ? "[PHONE]" : "[CPF]");

    [GeneratedRegex("(?<email>" + Email + ")|(?<uuid>" + Uuid + ")|(?<cnpj>" + PersonalDocumentPatterns.Cnpj
        + ")|(?<phone>" + Phone + ")|" + PersonalDocumentPatterns.Cpf, RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex SensitiveText();
}
