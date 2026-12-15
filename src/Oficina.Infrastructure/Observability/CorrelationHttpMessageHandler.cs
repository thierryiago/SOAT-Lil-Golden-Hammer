using Oficina.Application.Common;

namespace Oficina.Infrastructure.Observability;

public sealed class CorrelationHttpMessageHandler(ICorrelationContext correlationContext) : DelegatingHandler
{
    protected override Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        // A caller-provided identifier must not split the current request's correlation.
        request.Headers.Remove(CorrelationId.HeaderName);
        if (correlationContext.CorrelationId is { } correlationId)
            request.Headers.Add(CorrelationId.HeaderName, correlationId);

        return base.SendAsync(request, cancellationToken);
    }
}
