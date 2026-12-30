using Oficina.Application.Metrics;

namespace Oficina.Application.ServiceOrders.UseCases.Queries;

public sealed class ListServiceOrdersUseCase(IServiceOrderRepository serviceOrders)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;

    public Task<IReadOnlyCollection<ServiceOrderListItemResponse>> ExecuteAsync(
        CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync<IReadOnlyCollection<ServiceOrderListItemResponse>>(nameof(ListServiceOrdersUseCase), async () =>
        {
            var orders = await _serviceOrderRepository.ListAsync(cancellationToken);
            return orders.Select(ServiceOrderResponseMapper.MapListItem).ToList();
        }, cancellationToken);
}
