using Oficina.Application.Common;
using Oficina.Application.ServiceOrders;
using Oficina.Application.ServiceOrders.UseCases;

namespace Oficina.Application.Budgets.UseCases;

public sealed class DecideBudgetUseCase(
    IBudgetRepository budgets,
    ApproveServiceOrderUseCase approveServiceOrder,
    CancelServiceOrderUseCase cancelServiceOrder)
{
    public async Task<ServiceOrderDetailResponse> ExecuteAsync(
        Guid budgetId,
        bool approved,
        CancellationToken cancellationToken)
    {
        var budget = await budgets.GetByIdAsync(budgetId, cancellationToken)
            ?? throw new KeyNotFoundException("Budget was not found.");

        if (budget.IsApproved.HasValue)
        {
            throw new ConflictException(
                budget.IsApproved.Value
                    ? "Budget is already approved."
                    : "Budget is already rejected.");
        }

        return approved
            ? await approveServiceOrder.ExecuteAsync(budget.ServiceOrderId, cancellationToken)
            : await cancelServiceOrder.ExecuteAsync(budget.ServiceOrderId, cancellationToken);
    }
}
