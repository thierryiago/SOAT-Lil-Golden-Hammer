using System.Globalization;
using Serilog.Events;
using Serilog.Formatting;
using Serilog.Parsing;
using Serilog.Templates;

namespace Oficina.Api.Observability;

/// <summary>All console events pass through this boundary, including framework events.</summary>
public sealed class SafeJsonLogFormatter : ITextFormatter
{
    private static readonly MessageTemplate SafeMessageTemplate = new MessageTemplateParser().Parse("{renderedMessage:l}");
    private static readonly ExpressionTemplate Template = new(
        "{ {timestamp: @t, level: @l, message: @m, traceId: traceId, spanId: spanId, correlationId: correlationId, route: route, statusCode: statusCode, durationMs: durationMs, properties: properties} }\n");
    private static readonly HashSet<string> RedactedKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "password", "secret", "token", "authorization", "cookie", "connectionstring", "signingkey",
        "body", "requestbody", "responsebody", "query", "querystring", "headers", "requestheaders",
        "responseheaders", "requestpath", "url", "uri", "name", "customername", "recipient", "subject",
        "telephone", "telephonenumber", "phone", "plate", "document", "cpf", "cnpj", "email"
    };
    private static readonly HashSet<string> FrameworkKeys = new(StringComparer.Ordinal)
    {
        "SourceContext", "EventId", "correlationId", "traceId", "spanId", "route", "statusCode", "durationMs"
    };

    public void Format(LogEvent logEvent, TextWriter output)
    {
        var source = logEvent.Properties.GetValueOrDefault("SourceContext") as ScalarValue;
        var framework = source?.Value is string category
            && (category is "Microsoft" or "System"
                || category.StartsWith("Microsoft.", StringComparison.Ordinal) || category.StartsWith("System.", StringComparison.Ordinal));
        var properties = logEvent.Properties
            .Where(property => !framework || FrameworkKeys.Contains(property.Key))
            .Select(property => new LogEventProperty(SensitiveDataMasker.Mask(property.Key), Sanitize(property.Key, property.Value)))
            .ToList();
        if (logEvent.Exception is { } exception)
            properties.Add(new LogEventProperty("failureType", new ScalarValue(exception.GetType().Name)));

        var safeMessage = new LogEvent(logEvent.Timestamp, logEvent.Level, null, logEvent.MessageTemplate, properties)
            .RenderMessage(CultureInfo.InvariantCulture);
        var fields = new List<LogEventProperty>
        {
            new("renderedMessage", new ScalarValue(framework ? "Framework event." : SensitiveDataMasker.Mask(safeMessage))),
            new("properties", new StructureValue(properties))
        };
        foreach (var field in new[] { "traceId", "spanId", "correlationId", "route", "statusCode", "durationMs" })
        {
            var value = logEvent.Properties.GetValueOrDefault(field);
            if (field == "traceId" && logEvent.TraceId is { } traceId) value = new ScalarValue(traceId.ToHexString());
            if (field == "spanId" && logEvent.SpanId is { } spanId) value = new ScalarValue(spanId.ToHexString());
            fields.Add(new LogEventProperty(field, value is null ? new ScalarValue(null) : Sanitize(field, value)));
        }
        // Never serialize the original Exception: its message/Data/inner exceptions may contain PII.
        var sanitized = new LogEvent(logEvent.Timestamp.ToUniversalTime(), logEvent.Level, null, SafeMessageTemplate, fields);
        Template.Format(sanitized, output);
    }

    private static LogEventPropertyValue Sanitize(string key, LogEventPropertyValue value)
    {
        // W3C hexadecimal identifiers can coincidentally contain eleven consecutive digits.
        // They are protocol metadata, not personal documents, and must retain their identity.
        if (value is ScalarValue { Value: string identifier }
            && ((key == "traceId" && identifier.Length == 32) || (key == "spanId" && identifier.Length == 16))
            && identifier.All(char.IsAsciiHexDigit))
            return value;

        if (RedactedKeys.Contains(key.Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal)))
            return new ScalarValue(key.Equals("email", StringComparison.OrdinalIgnoreCase) ? "[EMAIL]"
                : key.Equals("cpf", StringComparison.OrdinalIgnoreCase) ? "[CPF]" : "[REDACTED]");

        return value switch
        {
            ScalarValue { Value: string text } => new ScalarValue(SensitiveDataMasker.Mask(text)),
            ScalarValue scalar when scalar.Value is not null && scalar.Value is not bool
                && scalar.Value is not DateTime && scalar.Value is not DateTimeOffset
                && scalar.Value is not Guid && !scalar.Value.GetType().IsPrimitive && !scalar.Value.GetType().IsEnum && scalar.Value is not decimal =>
                new ScalarValue("[REDACTED]"),
            ScalarValue scalar when scalar.Value is long or ulong or int or uint or decimal or double or float =>
                MaskNumber(scalar),
            SequenceValue sequence => new SequenceValue(sequence.Elements.Select(element => Sanitize("", element))),
            StructureValue structure => new StructureValue(structure.Properties.Select(property =>
                new LogEventProperty(SensitiveDataMasker.Mask(property.Name), Sanitize(property.Name, property.Value)))),
            DictionaryValue dictionary => new DictionaryValue(dictionary.Elements.Select(pair =>
                new KeyValuePair<ScalarValue, LogEventPropertyValue>(
                    new ScalarValue(SensitiveDataMasker.Mask(Convert.ToString(pair.Key.Value, CultureInfo.InvariantCulture) ?? "")),
                    Sanitize(Convert.ToString(pair.Key.Value, CultureInfo.InvariantCulture) ?? "", pair.Value)))),
            _ => value
        };
    }

    private static LogEventPropertyValue MaskNumber(ScalarValue value)
    {
        var text = Convert.ToString(value.Value, CultureInfo.InvariantCulture)!;
        var masked = SensitiveDataMasker.Mask(text);
        return masked == text ? value : new ScalarValue(masked);
    }
}
