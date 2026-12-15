namespace Oficina.Application.Common;

public static class PersonalDocumentPatterns
{
    public const string Cpf = @"(?<![0-9])[0-9]{3}[. ]?[0-9]{3}[. ]?[0-9]{3}[- ]?[0-9]{2}(?![0-9])";
    public const string Cnpj = @"(?<![0-9])[0-9]{2}[. ]?[0-9]{3}[. ]?[0-9]{3}[/ ]?[0-9]{4}[- ]?[0-9]{2}(?![0-9])";
}
