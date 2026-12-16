using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oficina.Api.Authentication;
using Oficina.Application.Budgets;
using Oficina.Application.Budgets.UseCases;
using Oficina.Application.Budgets.UseCases.Queries;
using Oficina.Application.Common;
using Oficina.Application.ServiceOrders;
using Oficina.Application.ServiceOrders.UseCases;
using System.Diagnostics.CodeAnalysis;

namespace Oficina.Api.Controllers;

[ApiController]
[Route("api/v1/budgets")]
[Authorize(Policy = AuthorizationPolicies.AdminOrCustomer)]
[ExcludeFromCodeCoverage]
public sealed class BudgetsController : ControllerBase
{
    private readonly ListBudgetsUseCase _listBudgets;
    private readonly GetBudgetByIdUseCase _getBudgetById;
    private readonly SetBudgetApprovalByBudgetIdUseCase _setBudgetApproval;
    private readonly ApproveServiceOrderUseCase _approveServiceOrder;
    private readonly CancelServiceOrderUseCase _cancelServiceOrder;
    private readonly IAuthorizationService _authorization;

    public BudgetsController(
        ListBudgetsUseCase listBudgets,
        GetBudgetByIdUseCase getBudgetById,
        SetBudgetApprovalByBudgetIdUseCase setBudgetApproval,
        ApproveServiceOrderUseCase approveServiceOrder,
        CancelServiceOrderUseCase cancelServiceOrder,
        IAuthorizationService authorization)
    {
        _listBudgets = listBudgets;
        _getBudgetById = getBudgetById;
        _setBudgetApproval = setBudgetApproval;
        _approveServiceOrder = approveServiceOrder;
        _cancelServiceOrder = cancelServiceOrder;
        _authorization = authorization;
    }

    [HttpGet(Name = "ListBudgets")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(PagedResponse<BudgetResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] PageRequest request,
        CancellationToken cancellationToken)
    {
        var budgets = await _listBudgets.ListAsync(request, cancellationToken);
        return Ok(budgets);
    }

    [HttpGet("{id:guid}", Name = "GetBudgetById")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(BudgetResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var budget = await _getBudgetById.GetByIdAsync(id, cancellationToken);
        return budget is null ? NotFound() : Ok(budget);
    }

    [HttpPost("{id:guid}/approve", Name = "ApproveBudget")]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken) =>
        DecideAsync(id, approved: true, cancellationToken);

    [HttpPost("{id:guid}/reject", Name = "RejectBudget")]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public Task<IActionResult> Reject(Guid id, CancellationToken cancellationToken) =>
        DecideAsync(id, approved: false, cancellationToken);

    private async Task<IActionResult> DecideAsync(Guid id, bool approved, CancellationToken cancellationToken)
    {
        var budget = await _getBudgetById.GetByIdAsync(id, cancellationToken);
        if (budget is null)
        {
            return NotFound();
        }

        var ownership = await _authorization.AuthorizeAsync(User, budget.CustomerId, AuthorizationPolicies.CustomerOwnership);
        if (!ownership.Succeeded)
        {
            return Forbid();
        }

        await _setBudgetApproval.SetApprovalByBudgetIdAsync(id, approved, cancellationToken);
        var decided = approved
            ? await _approveServiceOrder.ExecuteAsync(budget.ServiceOrderId, cancellationToken)
            : await _cancelServiceOrder.ExecuteAsync(budget.ServiceOrderId, cancellationToken);
        return Ok(decided);
    }
}
