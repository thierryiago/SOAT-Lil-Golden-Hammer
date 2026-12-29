using Oficina.Application.Common;
using Oficina.Application.ServiceOrders;
using Oficina.Application.ServiceOrders.UseCases;

namespace Oficina.Application.Budgets.UseCases;

public sealed class DecideBudgetUseCase(
    ApproveServiceOrderUseCase approveServiceOrder,
    CancelServiceOrderUseCase cancelServiceOrder)
{
    public async Task<ServiceOrderDetailResponse> ExecuteAsync(
        BudgetResponse budget,
        bool approved,
        CancellationToken cancellationToken)
    {
        if (budget.IsApproved.HasValue)
        {
            throw new ConflictException(
                budget.IsApproved.Value
                    ? "Budget is already approved."
                    : "Budget is already rejected.");
        }

        try
        {
            return approved
                ? await approveServiceOrder.ExecuteAsync(budget.ServiceOrderId, cancellationToken, budget.Id)
                : await cancelServiceOrder.ExecuteAsync(budget.ServiceOrderId, cancellationToken, budget.Id);
        }
        catch (ServiceOrderNotAwaitingApprovalException exception)
        {
            throw new ConflictException("The service order of this budget is no longer awaiting approval.", exception);
        }
    }
}
