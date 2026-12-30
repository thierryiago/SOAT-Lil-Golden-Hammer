using Oficina.Application.Metrics;
using Oficina.Application.Notifications;
using Oficina.Application.Budgets.UseCases;
using Oficina.Application.Common;
using Oficina.Application.ServiceOrderHistories;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.ServiceOrderHistories;

namespace Oficina.Application.ServiceOrders.UseCases;

public sealed class ApproveServiceOrderUseCase(
    IServiceOrderRepository serviceOrders,
    IServiceOrderHistoryRepository history,
    SetBudgetApprovalByServiceOrderUseCase setBudgetApproval,
    ServiceOrderStatusNotifier notifier,
    IUnitOfWork unitOfWork,
    TimeProvider? timeProvider = null)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;
    private readonly IServiceOrderHistoryRepository _history = history;
    private readonly SetBudgetApprovalByServiceOrderUseCase _setBudgetApproval = setBudgetApproval;

    public Task<ServiceOrderDetailResponse> ExecuteAsync(
        Guid serviceOrderId,
        CancellationToken cancellationToken,
        Guid? expectedBudgetId = null) =>
        BusinessMetrics.TrackProcessingAsync<ServiceOrderDetailResponse>(nameof(ApproveServiceOrderUseCase), async () =>
        {
            var serviceOrder = await GetAwaitingApprovalServiceOrderAsync(serviceOrderId, cancellationToken);

            var previousStatus = serviceOrder.Status;
            serviceOrder.UpdateStatus(clientApproved: true, occurredAt: (timeProvider ?? TimeProvider.System).GetUtcNow());

            await unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                await _serviceOrderRepository.UpdateAsync(
                    serviceOrder,
                    newParts: Array.Empty<ServiceOrderPart>(),
                    newWorkshopServices: Array.Empty<ServiceOrderWorkshop>(),
                    token);
                await RecordHistoryAsync(serviceOrder, previousStatus, token);
                await _setBudgetApproval.SetApprovalByServiceOrderAsync(serviceOrder.Id, true, token, expectedBudgetId);
            }, cancellationToken);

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

    private async Task<ServiceOrder> GetAwaitingApprovalServiceOrderAsync(Guid serviceOrderId, CancellationToken cancellationToken)
    {
        var serviceOrder = await _serviceOrderRepository.GetByIdAsync(serviceOrderId, cancellationToken);
        if (serviceOrder is null)
        {
            throw new KeyNotFoundException("Service Order was not found!");
        }

        if (serviceOrder.Status != ServiceOrderStatus.AwaitingApproval)
        {
            throw new ServiceOrderNotAwaitingApprovalException(serviceOrder.Status?.ToString());
        }

        return serviceOrder;
    }
}
