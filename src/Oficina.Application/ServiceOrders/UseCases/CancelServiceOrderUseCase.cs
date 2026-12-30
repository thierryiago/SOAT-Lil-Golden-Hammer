using Oficina.Application.Metrics;
using Oficina.Application.Notifications;
using Oficina.Application.Budgets.UseCases;
using Oficina.Application.Common;
using Oficina.Application.ServiceOrderHistories;
using Oficina.Application.Stocks;
using Oficina.Domain.ServiceOrders;
using Oficina.Domain.ServiceOrderHistories;

namespace Oficina.Application.ServiceOrders.UseCases;

public sealed class CancelServiceOrderUseCase(
    IServiceOrderRepository serviceOrders,
    IServiceOrderHistoryRepository history,
    SetBudgetApprovalByServiceOrderUseCase setBudgetApproval,
    IStockRepository stocks,
    ServiceOrderStatusNotifier notifier,
    IUnitOfWork unitOfWork,
    TimeProvider? timeProvider = null)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;
    private readonly IServiceOrderHistoryRepository _history = history;
    private readonly SetBudgetApprovalByServiceOrderUseCase _setBudgetApproval = setBudgetApproval;
    private readonly IStockRepository _stocks = stocks;

    public Task<ServiceOrderDetailResponse> ExecuteAsync(
        Guid serviceOrderId,
        CancellationToken cancellationToken,
        Guid? expectedBudgetId = null) =>
        BusinessMetrics.TrackProcessingAsync<ServiceOrderDetailResponse>(nameof(CancelServiceOrderUseCase), async () =>
        {
            var serviceOrder = await GetAwaitingApprovalServiceOrderAsync(serviceOrderId, cancellationToken);

            var previousStatus = serviceOrder.Status;
            serviceOrder.UpdateStatus(clientApproved: false, occurredAt: (timeProvider ?? TimeProvider.System).GetUtcNow());

            await unitOfWork.ExecuteInTransactionAsync(async token =>
            {
                await ReturnPartsToStockAsync(serviceOrder.Parts, token);
                await _serviceOrderRepository.UpdateAsync(
                    serviceOrder,
                    Array.Empty<ServiceOrderPart>(),
                    Array.Empty<ServiceOrderWorkshop>(),
                    token);
                await RecordHistoryAsync(serviceOrder, previousStatus, token);
                await _setBudgetApproval.SetApprovalByServiceOrderAsync(serviceOrder.Id, false, token, expectedBudgetId);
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

    private async Task ReturnPartsToStockAsync(
        IReadOnlyCollection<ServiceOrderPart> parts,
        CancellationToken cancellationToken)
    {
        foreach (var part in parts.OrderBy(part => part.PartId))
        {
            var stock = await _stocks.GetByPartIdAsync(part.PartId, cancellationToken);
            if (stock is null)
            {
                continue;
            }

            stock.Release(part.QuantityUsed);
            await _stocks.UpdateAsync(stock, cancellationToken);
        }
    }
}
