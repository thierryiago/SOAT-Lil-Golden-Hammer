using Oficina.Application.Metrics;
using Oficina.Application.ServiceOrderHistories;

namespace Oficina.Application.ServiceOrders.UseCases.Queries;

public sealed class TrackServiceOrderUseCase(
    IServiceOrderRepository serviceOrders,
    IServiceOrderHistoryRepository history)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;
    private readonly IServiceOrderHistoryRepository _historyRepository = history;

    public Task<ServiceOrderTracking?> ExecuteAsync(
        Guid serviceOrderId,
        CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync<ServiceOrderTracking?>(nameof(TrackServiceOrderUseCase), async () =>
        {
            var order = await _serviceOrderRepository.GetByIdAsync(serviceOrderId, cancellationToken);
            if (order is null)
            {
                return null;
            }

            var history = await _historyRepository.FindByServiceOrderAsync(serviceOrderId, cancellationToken);
            var timeline = history
                .OrderByDescending(entry => entry.CreatedDate)
                .Select(entry => new ServiceOrderTrackingHistoryItem(entry.StatusName, entry.CreatedDate))
                .ToList();

            return new ServiceOrderTracking(order.CustomerId, new ServiceOrderTrackingResponse(
                order.Id,
                order.Status?.ToString(),
                order.Description,
                order.CreatedAt,
                timeline));
        }, cancellationToken);
}
