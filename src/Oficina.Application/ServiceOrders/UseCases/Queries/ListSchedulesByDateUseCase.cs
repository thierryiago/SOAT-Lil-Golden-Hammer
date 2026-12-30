using Oficina.Application.Metrics;

namespace Oficina.Application.ServiceOrders.UseCases.Queries;

public sealed class ListSchedulesByDateUseCase(IServiceOrderRepository serviceOrders)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;

    public Task<List<ServiceOrderSchedulesDto>> ExecuteAsync(
        DateTimeOffset date,
        CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync<List<ServiceOrderSchedulesDto>>(nameof(ListSchedulesByDateUseCase), async () =>
        {
            var serviceOrders = await _serviceOrderRepository.ListSchedulesByDateAsync(date, cancellationToken);
            return serviceOrders.Select(ServiceOrderResponseMapper.MapSchedule).ToList();
        }, cancellationToken);
}
