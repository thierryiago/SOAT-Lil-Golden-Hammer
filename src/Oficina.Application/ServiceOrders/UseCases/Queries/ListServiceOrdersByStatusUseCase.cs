using Oficina.Application.Metrics;

namespace Oficina.Application.ServiceOrders.UseCases.Queries;

public sealed class ListServiceOrdersByStatusUseCase(IServiceOrderRepository serviceOrders)
{
    public Task<IReadOnlyCollection<ServiceOrderListItemResponse>> ExecuteAsync(
        CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync<IReadOnlyCollection<ServiceOrderListItemResponse>>(nameof(ListServiceOrdersByStatusUseCase), async () =>
        {
            var orders = await serviceOrders.ListByStatusAsync(cancellationToken);
            return orders.Select(ServiceOrderResponseMapper.MapListItem).ToList();
        }, cancellationToken);
}
