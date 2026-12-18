using Oficina.Application.Metrics;

namespace Oficina.Application.ServiceOrders.UseCases.Queries;

public sealed class ListSchedulesUseCase(IServiceOrderRepository serviceOrders)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;

    public Task<List<ServiceOrderSchedulesDto>> ExecuteAsync(CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync<List<ServiceOrderSchedulesDto>>(nameof(ListSchedulesUseCase), async () =>
        {
            var serviceOrders = await _serviceOrderRepository.ListSchedulesAsync(cancellationToken);
            return serviceOrders.Select(ServiceOrderResponseMapper.MapSchedule).ToList();
        }, cancellationToken);
}
