using System.Diagnostics.Metrics;
using Oficina.Application.Common;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.Stocks;

namespace Oficina.Application.Metrics;

public static class BusinessMetrics
{
    public const string MeterName = "Oficina.Business";
    public const string CreatedName = "oficina.service_order.created";
    public const string StatusDurationName = "oficina.service_order.status.duration";
    public const string ProcessingFailuresName = "oficina.service_order.processing.failures";
    public const string IntegrationFailuresName = "oficina.integration.failures";

    private const string MissingResourceKey = "Oficina.ServiceOrder.MissingResource";
    private const string ConcurrencyConflictKey = "Oficina.ServiceOrder.ConcurrencyConflict";
    private static readonly Meter Meter = new(MeterName);
    private static readonly Counter<long> Created = Meter.CreateCounter<long>(CreatedName, "{order}", "Persisted service orders created");
    private static readonly Histogram<double> StatusDuration = Meter.CreateHistogram<double>(StatusDurationName, "s", "Time spent in a service order status");
    private static readonly Counter<long> ProcessingFailures = Meter.CreateCounter<long>(ProcessingFailuresName, "{failure}", "Failed service order use case executions");
    private static readonly Counter<long> IntegrationFailures = Meter.CreateCounter<long>(IntegrationFailuresName, "{failure}", "Failed external integration attempts");

    public static void Record(ServiceOrderEvent domainEvent)
    {
        if (domainEvent is ServiceOrderCreated)
        {
            Created.Add(1);
            return;
        }

        if (domainEvent is ServiceOrderStatusChanged transition &&
            transition.PreviousStatus is ServiceOrderStatus.InDiagnosis or ServiceOrderStatus.InExecution or ServiceOrderStatus.Finalized &&
            transition.PreviousStatusEnteredAt is { } enteredAt && transition.OccurredAt >= enteredAt)
        {
            StatusDuration.Record((transition.OccurredAt - enteredAt).TotalSeconds,
                new KeyValuePair<string, object?>("status", transition.PreviousStatus.Value.ToString()));
        }
    }

    public static async Task<T> TrackProcessingAsync<T>(string useCase, Func<Task<T>> execute, CancellationToken cancellationToken)
    {
        try
        {
            return await execute();
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            throw;
        }
        catch (Exception exception)
        {
            ProcessingFailures.Add(1, new KeyValuePair<string, object?>("use_case", useCase),
                new KeyValuePair<string, object?>("reason", ProcessingFailureReason(exception)));
            throw;
        }
    }

    public static InvalidOperationException MissingResource(string message)
    {
        var exception = new InvalidOperationException(message);
        exception.Data[MissingResourceKey] = true;
        return exception;
    }

    public static InvalidOperationException ConcurrencyConflict(string message, Exception cause)
    {
        var exception = new InvalidOperationException(message, cause);
        exception.Data[ConcurrencyConflictKey] = true;
        return exception;
    }

    private static string ProcessingFailureReason(Exception exception) => exception switch
    {
        _ when ServiceOrderTransitionRejection.IsRejection(exception) => "invalid_transition",
        KeyNotFoundException => "not_found",
        _ when exception.Data[MissingResourceKey] is true => "not_found",
        InsufficientStockException => "insufficient_stock",
        ConflictException => "conflict",
        _ when exception.Data[ConcurrencyConflictKey] is true => "conflict",
        ArgumentException => "validation",
        TimeoutException or OperationCanceledException => "timeout",
        InvalidOperationException => "invalid_operation",
        _ => "unexpected"
    };

    public static void RecordIntegrationFailure(string integration, string reason) =>
        IntegrationFailures.Add(1, new KeyValuePair<string, object?>("integration", integration),
            new KeyValuePair<string, object?>("reason", reason));
}
