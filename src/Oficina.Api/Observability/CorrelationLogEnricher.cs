using Oficina.Application.Common;
using Serilog.Core;
using Serilog.Events;

namespace Oficina.Api.Observability;

internal sealed class CorrelationLogEnricher(ICorrelationContext context) : ILogEventEnricher
{
    public void Enrich(LogEvent logEvent, ILogEventPropertyFactory propertyFactory)
    {
        if (context.CorrelationId is { } identifier)
            logEvent.AddPropertyIfAbsent(propertyFactory.CreateProperty(CorrelationId.LogProperty, identifier));
    }
}
