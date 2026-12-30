using System.Net.Sockets;
using System.Security.Authentication;
using Npgsql;

namespace Oficina.Infrastructure.Observability;

internal static class IntegrationFailureReason
{
    public static string FromException(Exception exception, string fallback)
    {
        for (Exception? current = exception; current is not null; current = current.InnerException)
        {
            switch (current)
            {
                case TimeoutException or OperationCanceledException:
                    return "timeout";
                case AuthenticationException:
                    return "authentication";
                case SocketException:
                    return "connection";
                case PostgresException postgres when postgres.SqlState.StartsWith("23", StringComparison.Ordinal):
                    return "constraint";
                case PostgresException postgres when postgres.SqlState.StartsWith("28", StringComparison.Ordinal):
                    return "authentication";
                case PostgresException postgres when postgres.SqlState.StartsWith("08", StringComparison.Ordinal):
                    return "connection";
                case PostgresException { SqlState: "57014" }:
                    return "timeout";
                case HttpRequestException { HttpRequestError: HttpRequestError.ConnectionError or HttpRequestError.NameResolutionError }:
                    return "connection";
                case HttpRequestException { HttpRequestError: HttpRequestError.SecureConnectionError }:
                    return "authentication";
            }
        }

        return fallback;
    }
}
