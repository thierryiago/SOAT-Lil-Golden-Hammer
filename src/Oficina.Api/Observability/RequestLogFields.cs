using Oficina.Application.Common;

namespace Oficina.Api.Observability;

internal static class RequestLogFields
{
    public const string TraceId = "traceId";
    public const string SpanId = "spanId";
    public const string Route = "route";
    public const string StatusCode = "statusCode";
    public const string DurationMs = "durationMs";

    public static IReadOnlyList<string> All { get; } =
        [TraceId, SpanId, CorrelationId.LogProperty, Route, StatusCode, DurationMs];
}
