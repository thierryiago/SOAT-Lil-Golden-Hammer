using System.Diagnostics;
using Serilog.Core;
using Serilog.Events;
using Serilog.Parsing;

namespace Oficina.Api.Observability;

internal sealed class SanitizedLogSink(Logger target) : ILogEventSink, IDisposable, IAsyncDisposable
{
    public void Emit(LogEvent logEvent) => target.Write(Sanitize(logEvent));

    internal static LogEvent Sanitize(LogEvent logEvent)
    {
        var sanitizer = new LogEventSanitizer(logEvent);
        var properties = sanitizer.GetProperties();
        var message = sanitizer.RenderMessage(properties.Values);
        // The sink treats events with this reserved property as spans.
        properties.Remove("SpanStartTimestamp");
        sanitizer.AddExceptionDetails(properties);
        var safeMessage = new MessageTemplate(message, [new TextToken(message)]);
        return new LogEvent(logEvent.Timestamp, logEvent.Level, null, safeMessage, properties.Values,
            logEvent.TraceId ?? ReadTraceId(properties) ?? default, logEvent.SpanId ?? ReadSpanId(properties) ?? default);
    }

    private static ActivityTraceId? ReadTraceId(Dictionary<string, LogEventProperty> properties) =>
        ReadIdentifier(properties, RequestLogFields.TraceId, 32) is { } hex ? ActivityTraceId.CreateFromString(hex) : null;

    private static ActivitySpanId? ReadSpanId(Dictionary<string, LogEventProperty> properties) =>
        ReadIdentifier(properties, RequestLogFields.SpanId, 16) is { } hex ? ActivitySpanId.CreateFromString(hex) : null;

    private static string? ReadIdentifier(Dictionary<string, LogEventProperty> properties, string key, int length) =>
        properties.GetValueOrDefault(key)?.Value is ScalarValue { Value: string hex } && hex.Length == length
            && hex.All(char.IsAsciiHexDigit) ? hex.ToLowerInvariant() : null;

    public void Dispose() => target.Dispose();

    public ValueTask DisposeAsync() => target.DisposeAsync();
}
