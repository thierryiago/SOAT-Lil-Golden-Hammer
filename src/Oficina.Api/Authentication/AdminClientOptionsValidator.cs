using Microsoft.Extensions.Options;
using System.Text;

namespace Oficina.Api.Authentication;

public sealed class AdminClientOptionsValidator : IValidateOptions<AdminClientOptions>
{
    public ValidateOptionsResult Validate(string? name, AdminClientOptions options)
    {
        var failures = new List<string>();

        if (string.IsNullOrWhiteSpace(options.ClientId))
        {
            failures.Add("An admin client id is required.");
        }

        if (string.IsNullOrWhiteSpace(options.ClientSecret))
        {
            failures.Add("An admin client secret is required.");
        }
        else if (Encoding.UTF8.GetByteCount(options.ClientSecret) < 32)
        {
            failures.Add("The admin client secret must contain at least 32 UTF-8 bytes.");
        }

        return failures.Count == 0
            ? ValidateOptionsResult.Success
            : ValidateOptionsResult.Fail(failures);
    }
}
