using Oficina.Application.Common;

namespace Oficina.Application.Budgets.UseCases;

public sealed class SetBudgetApprovalByServiceOrderUseCase(IBudgetRepository budgets)
{
    public async Task SetApprovalByServiceOrderAsync(
        Guid serviceOrderId,
        bool isApproved,
        CancellationToken cancellationToken,
        Guid? expectedBudgetId = null)
    {
        var budget = await budgets.GetByServiceOrderIdAsync(serviceOrderId, cancellationToken)
            ?? throw new InvalidOperationException("Budget was not found for the service order.");

        if (expectedBudgetId.HasValue && budget.Id != expectedBudgetId)
        {
            throw new ConflictException("The budget was replaced by a newer version.");
        }

        if (budget.IsApproved.HasValue)
        {
            return;
        }

        budget.SetApproval(isApproved);
        await budgets.UpdateAsync(budget, cancellationToken);
    }
}
