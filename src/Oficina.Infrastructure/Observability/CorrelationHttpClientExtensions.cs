using Microsoft.Extensions.DependencyInjection;

namespace Oficina.Infrastructure.Observability;

public static class CorrelationHttpClientExtensions
{
    public static IHttpClientBuilder AddCorrelationPropagation(this IHttpClientBuilder builder) =>
        builder.AddHttpMessageHandler<CorrelationHttpMessageHandler>();
}
