using Oficina.Application.Metrics;
using Oficina.Application.Notifications;
using Oficina.Application.ServiceOrderHistories;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.ServiceOrderHistories;

namespace Oficina.Application.ServiceOrders.UseCases;

public sealed class FinalizeServiceOrderUseCase(
    IServiceOrderRepository serviceOrders,
    IServiceOrderHistoryRepository history,
    ServiceOrderStatusNotifier notifier,
    TimeProvider? timeProvider = null)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;
    private readonly IServiceOrderHistoryRepository _history = history;

    public Task<ServiceOrderDetailResponse> ExecuteAsync(Guid serviceOrderId, CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync<ServiceOrderDetailResponse>(nameof(FinalizeServiceOrderUseCase), async () =>
        {
            var serviceOrder = await _serviceOrderRepository.GetByIdAsync(serviceOrderId, cancellationToken);
            if (serviceOrder is null)
            {
                throw BusinessMetrics.MissingResource("Service Order was not found!");
            }

            if (serviceOrder.Status != ServiceOrderStatus.InExecution)
            {
                throw ServiceOrderTransitionRejection.Create(
                    $"Invalid service order for this action. Current status: {serviceOrder.Status?.ToString() ?? "None"}.");
            }

            var previousStatus = serviceOrder.Status;
            serviceOrder.UpdateStatus(finalized: true, occurredAt: (timeProvider ?? TimeProvider.System).GetUtcNow());

            await _serviceOrderRepository.UpdateAsync(
                serviceOrder,
                Array.Empty<ServiceOrderPart>(),
                Array.Empty<ServiceOrderWorkshop>(),
                cancellationToken);
            await RecordHistoryAsync(serviceOrder, previousStatus, cancellationToken);

            await notifier.NotifyAsync(serviceOrder, previousStatus, cancellationToken);

            return ServiceOrderResponseMapper.MapDetail(serviceOrder);
        }, cancellationToken);

    private async Task RecordHistoryAsync(
        ServiceOrder serviceOrder,
        ServiceOrderStatus? previousStatus,
        CancellationToken cancellationToken)
    {
        if (serviceOrder.Status == previousStatus)
        {
            return;
        }

        var history = ServiceOrderHistory.Create(serviceOrder.Id, serviceOrder.Status?.ToString());
        await _history.AddAsync(history, cancellationToken);
    }
}
