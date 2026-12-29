using Microsoft.Extensions.Options;
using System.Security.Cryptography;
using System.Text;

namespace Oficina.Api.Authentication;

public sealed class AdminClientCredentials(IOptions<AdminClientOptions> options)
{
    private readonly AdminClientOptions _options = options.Value;

    public bool Matches(AccessTokenRequest? request)
    {
        var clientIdMatches = IsSame(request?.ClientId, _options.ClientId);
        var clientSecretMatches = IsSame(request?.ClientSecret, _options.ClientSecret);

        return clientIdMatches & clientSecretMatches;
    }

    private static bool IsSame(string? provided, string expected) =>
        CryptographicOperations.FixedTimeEquals(Hash(provided ?? string.Empty), Hash(expected));

    private static byte[] Hash(string value) => SHA256.HashData(Encoding.UTF8.GetBytes(value));
}
