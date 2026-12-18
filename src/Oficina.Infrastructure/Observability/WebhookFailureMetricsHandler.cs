using Oficina.Application.Metrics;

namespace Oficina.Infrastructure.Observability;

public sealed class WebhookFailureMetricsHandler : DelegatingHandler
{
    private readonly TimeSpan _timeout;

    public WebhookFailureMetricsHandler() : this(TimeSpan.FromSeconds(100)) { }

    public WebhookFailureMetricsHandler(TimeSpan timeout) => _timeout = timeout;

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken cancellationToken)
    {
        using var timeout = new CancellationTokenSource(_timeout);
        using var linked = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken, timeout.Token);
        try
        {
            var response = await base.SendAsync(request, linked.Token);
            if (!response.IsSuccessStatusCode)
            {
                var reason = (int)response.StatusCode switch
                {
                    >= 400 and < 500 => "http_4xx",
                    >= 500 and < 600 => "http_5xx",
                    _ => "http_non_success"
                };
                BusinessMetrics.RecordIntegrationFailure("webhook", reason);
            }

            return response;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (OperationCanceledException exception) when (timeout.IsCancellationRequested)
        {
            BusinessMetrics.RecordIntegrationFailure("webhook", "timeout");
            throw new TaskCanceledException("Webhook request timed out.", new TimeoutException(null, exception));
        }
        catch (Exception exception)
        {
            BusinessMetrics.RecordIntegrationFailure("webhook", IntegrationFailureReason.FromException(exception, "http_error"));
            throw;
        }
    }
}
