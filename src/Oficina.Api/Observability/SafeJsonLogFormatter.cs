using Serilog.Events;
using Serilog.Formatting;
using Serilog.Parsing;
using Serilog.Templates;

namespace Oficina.Api.Observability;

/// <summary>Writes one sanitized JSON object for each console event.</summary>
public sealed class SafeJsonLogFormatter : ITextFormatter
{
    private static readonly MessageTemplate SafeMessageTemplate = new MessageTemplateParser().Parse("{renderedMessage:l}");
    private static readonly ExpressionTemplate Template = new(
        "{ {timestamp: @t, level: @l, message: @m, traceId: traceId, spanId: spanId, correlationId: correlationId, route: route, statusCode: statusCode, durationMs: durationMs, properties: properties} }\n");

    public void Format(LogEvent logEvent, TextWriter output)
    {
        var sanitizer = new LogEventSanitizer(logEvent);
        var properties = sanitizer.GetProperties();
        var metadata = properties.Values.Where(property => !RequestLogFields.All.Contains(property.Name)).ToList();
        if (logEvent.Exception is { } exception)
        {
            metadata.RemoveAll(property => property.Name is "failureType" or "exceptionChain");
            metadata.AddRange(LogExceptionDetails.Describe(exception));
        }

        var fields = new List<LogEventProperty>
        {
            new("renderedMessage", new ScalarValue(sanitizer.RenderMessage(properties.Values))),
            new("properties", new StructureValue(metadata))
        };
        foreach (var field in RequestLogFields.All)
            fields.Add(properties.GetValueOrDefault(field) ?? new LogEventProperty(field, new ScalarValue(null)));

        var sanitized = new LogEvent(logEvent.Timestamp.ToUniversalTime(), logEvent.Level, null, SafeMessageTemplate, fields);
        Template.Format(sanitized, output);
    }
}
