using System.Globalization;
using Oficina.Application.Common;
using Serilog.Events;

namespace Oficina.Api.Observability;

internal sealed class LogEventSanitizer(LogEvent logEvent)
{
    public const string HostingLifetime = "Microsoft.Hosting.Lifetime";
    private const string SourceContext = "SourceContext";
    private const string EventId = "EventId";
    private const string Redacted = "[REDACTED]";

    private static readonly HashSet<string> SensitiveKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "authorization", "cookie", "connectionstring", "signingkey", "body", "requestbody", "responsebody",
        "query", "querystring", "headers", "requestheaders", "responseheaders", "requestpath", "url", "uri",
        "recipient", "subject", "document", "cpf", "cnpj", "email"
    };

    private static readonly string[] SensitiveSuffixes =
        ["token", "password", "secret", "apikey", "phone", "phonenumber", "plate", "name", "email", "emailaddress", "document", "cpf", "cnpj"];
    private readonly string? _category = (logEvent.Properties.GetValueOrDefault(SourceContext) as ScalarValue)?.Value as string;
    private bool IsFramework => _category is "Microsoft" or "System"
        || _category?.StartsWith("Microsoft.", StringComparison.Ordinal) == true
        || _category?.StartsWith("System.", StringComparison.Ordinal) == true;

    public Dictionary<string, LogEventProperty> GetProperties()
    {
        var properties = new Dictionary<string, LogEventProperty>(StringComparer.Ordinal);
        foreach (var (key, value) in logEvent.Properties)
        {
            if (IsFramework && key is not (SourceContext or EventId) && !RequestLogFields.All.Contains(key))
                continue;

            var property = new LogEventProperty(SensitiveDataMasker.Mask(key),
                IsFramework && key == EventId ? SanitizeEventId(value) : Sanitize(key, value));
            properties[property.Name] = property;
        }

        if (logEvent.TraceId is { } traceId)
            properties[RequestLogFields.TraceId] = new(RequestLogFields.TraceId, new ScalarValue(traceId.ToHexString()));
        if (logEvent.SpanId is { } spanId)
            properties[RequestLogFields.SpanId] = new(RequestLogFields.SpanId, new ScalarValue(spanId.ToHexString()));

        return properties;
    }

    public string RenderMessage(IEnumerable<LogEventProperty> properties)
    {
        if (!IsFramework)
        {
            var message = new LogEvent(logEvent.Timestamp, logEvent.Level, null, logEvent.MessageTemplate, properties);
            return SensitiveDataMasker.Mask(message.RenderMessage(CultureInfo.InvariantCulture));
        }

        if (_category != HostingLifetime)
            return "Framework event.";

        var template = logEvent.MessageTemplate.Text;
        if (template is "Application started. Press Ctrl+C to shut down." or "Application is shutting down...")
            return template;

        if (template == "Now listening on: {address}"
            && logEvent.Properties.GetValueOrDefault("address") is ScalarValue { Value: string address }
            && Uri.TryCreate(address, UriKind.Absolute, out var uri)
            && uri.Scheme is "http" or "https"
            && uri.UserInfo.Length == 0 && uri.PathAndQuery == "/" && uri.Fragment.Length == 0)
            return "Now listening on: " + SensitiveDataMasker.Mask(uri.GetLeftPart(UriPartial.Authority));

        return "Framework event.";
    }

    public void AddExceptionDetails(Dictionary<string, LogEventProperty> properties)
    {
        if (logEvent.Exception is not { } exception)
            return;

        properties.Remove("failureType");
        properties.Remove("exceptionChain");
        foreach (var property in LogExceptionDetails.Describe(exception))
            properties[property.Name] = property;
    }

    private static LogEventPropertyValue SanitizeEventId(LogEventPropertyValue value)
    {
        if (value is not StructureValue structure)
            return new ScalarValue(Redacted);

        var fields = new List<LogEventProperty>();
        foreach (var property in structure.Properties)
        {
            if (property is { Name: "Id", Value: ScalarValue { Value: int } })
                fields.Add(property);
            if (property is { Name: "Name", Value: ScalarValue { Value: string name } }
                && name.Length <= 128 && name.All(character => char.IsAsciiLetterOrDigit(character) || character is '.' or '_'))
                fields.Add(new LogEventProperty("Name", new ScalarValue(SensitiveDataMasker.Mask(name))));
        }

        return new StructureValue(fields);
    }

    private static LogEventPropertyValue Sanitize(string key, LogEventPropertyValue value)
    {
        if (value is ScalarValue { Value: string identifier }
            && (key == CorrelationId.LogProperty && CorrelationId.IsValid(identifier)
                || IsW3cIdentifier(key, identifier)))
            return value;

        var normalizedKey = key.Replace("_", "", StringComparison.Ordinal).Replace("-", "", StringComparison.Ordinal);
        if (SensitiveKeys.Contains(normalizedKey) || SensitiveSuffixes.Any(suffix => normalizedKey.EndsWith(suffix, StringComparison.OrdinalIgnoreCase)))
            return new ScalarValue(normalizedKey.ToLowerInvariant() switch
            {
                "cpf" => "[CPF]",
                "email" => "[EMAIL]",
                _ => Redacted
            });

        return value switch
        {
            ScalarValue { Value: string text } => new ScalarValue(SensitiveDataMasker.Mask(text)),
            ScalarValue { Value: long or ulong or int or uint or decimal or double or float } number => MaskNumber(number),
            ScalarValue { Value: { } scalar } when !IsSafeScalar(scalar) => new ScalarValue(Redacted),
            SequenceValue sequence => new SequenceValue(sequence.Elements.Select(element => Sanitize("", element))),
            StructureValue structure => new StructureValue(structure.Properties.Select(property =>
                new LogEventProperty(SensitiveDataMasker.Mask(property.Name), Sanitize(property.Name, property.Value)))),
            DictionaryValue dictionary => new DictionaryValue(dictionary.Elements.Select(pair =>
            {
                var name = Convert.ToString(pair.Key.Value, CultureInfo.InvariantCulture) ?? "";
                return new KeyValuePair<ScalarValue, LogEventPropertyValue>(new ScalarValue(SensitiveDataMasker.Mask(name)), Sanitize(name, pair.Value));
            })),
            _ => value
        };
    }

    private static bool IsW3cIdentifier(string key, string value) =>
        ((key == RequestLogFields.TraceId && value.Length == 32) || (key == RequestLogFields.SpanId && value.Length == 16))
        && value.All(char.IsAsciiHexDigit);

    private static bool IsSafeScalar(object value) => value is DateTime or DateTimeOffset or Guid
        || value.GetType().IsPrimitive || value.GetType().IsEnum;

    private static LogEventPropertyValue MaskNumber(ScalarValue value)
    {
        var text = Convert.ToString(value.Value, CultureInfo.InvariantCulture)!;
        var masked = SensitiveDataMasker.Mask(text);
        return masked == text ? value : new ScalarValue(masked);
    }
}
