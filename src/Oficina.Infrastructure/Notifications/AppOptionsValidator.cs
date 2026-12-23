using Microsoft.Extensions.Options;

namespace Oficina.Infrastructure.Notifications;

public sealed class AppOptionsValidator : IValidateOptions<AppOptions>
{
    public ValidateOptionsResult Validate(string? name, AppOptions options)
    {
        var value = options.PublicBaseUrl;
        if (string.IsNullOrWhiteSpace(value) ||
            !string.Equals(value, value.Trim(), StringComparison.Ordinal) ||
            !Uri.TryCreate(value, UriKind.Absolute, out var uri) ||
            (uri.Scheme != Uri.UriSchemeHttp && uri.Scheme != Uri.UriSchemeHttps) ||
            string.IsNullOrWhiteSpace(uri.Host) ||
            uri.UserInfo.Length != 0 ||
            uri.Query.Length != 0 ||
            uri.Fragment.Length != 0 ||
            !HasCanonicalPath(value, uri))
        {
            return ValidateOptionsResult.Fail(
                "App:PublicBaseUrl must be an HTTP(S) URL with an optional path and without credentials, query, or fragment.");
        }

        return ValidateOptionsResult.Success;
    }

    private static bool HasCanonicalPath(string value, Uri uri)
    {
        var authorityStart = value.IndexOf("://", StringComparison.Ordinal) + 3;
        var suffixStart = value.IndexOfAny(['/', '?', '#', '\\'], authorityStart);
        var path = suffixStart < 0 ? "/" : value[suffixStart..];
        return path == uri.AbsolutePath && !path.Contains("//", StringComparison.Ordinal);
    }
}
