using System.Text.RegularExpressions;

namespace Oficina.Api.Observability;

public static partial class SensitiveDataMasker
{
    public static string Mask(string value) => EmailPattern().Replace(CpfPattern().Replace(value, "[CPF]"), "[EMAIL]");

    [GeneratedRegex(@"(?<![0-9])[0-9]{3}\.?[0-9]{3}\.?[0-9]{3}-?[0-9]{2}(?![0-9])")]
    private static partial Regex CpfPattern();

    [GeneratedRegex("[^\\s<>(),;:\\\"'@]+@[^\\s<>(),;:\\\"'@]+")]
    private static partial Regex EmailPattern();
}
