using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oficina.Api.Authentication;
using Oficina.Application.ServiceOrders;
using Oficina.Application.ServiceOrders.UseCases;
using Oficina.Application.ServiceOrders.UseCases.Queries;
using System.Diagnostics.CodeAnalysis;

namespace Oficina.Api.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.AdminOrCustomer)]
[Route("api/v1/service-orders")]
[ExcludeFromCodeCoverage]
public sealed class ServiceOrdersController : ControllerBase
{
    private readonly ApproveServiceOrderUseCase _approveServiceOrder;
    private readonly CancelServiceOrderUseCase _cancelServiceOrder;
    private readonly FinalizeServiceOrderUseCase _finalizeServiceOrder;
    private readonly DeliverServiceOrderUseCase _deliverServiceOrder;
    private readonly ListServiceOrdersUseCase _listServiceOrders;
    private readonly ListServiceOrdersByStatusUseCase _listServiceOrdersByStatus;
    private readonly GetServiceOrderByIdUseCase _getServiceOrderById;
    private readonly TrackServiceOrderUseCase _trackServiceOrder;
    private readonly TrackServiceOrdersByDocumentUseCase _trackServiceOrdersByDocument;
    private readonly OpenServiceOrderUseCase _openServiceOrder;
    private readonly UpdateServiceOrderUseCase _updateServiceOrder;
    private readonly OpenServiceOrderWithItemsUseCase _openServiceOrderWithItems;
    private readonly IAuthorizationService _authorization;

    public ServiceOrdersController(
        ApproveServiceOrderUseCase approveServiceOrder,
        CancelServiceOrderUseCase cancelServiceOrder,
        FinalizeServiceOrderUseCase finalizeServiceOrder,
        DeliverServiceOrderUseCase deliverServiceOrder,
        OpenServiceOrderUseCase openServiceOrder,
        UpdateServiceOrderUseCase updateServiceOrder,
        ListServiceOrdersUseCase listServiceOrders,
        ListServiceOrdersByStatusUseCase listServiceOrdersByStatus,
        GetServiceOrderByIdUseCase getServiceOrderById,
        TrackServiceOrderUseCase trackServiceOrder,
        TrackServiceOrdersByDocumentUseCase trackServiceOrdersByDocument,
        OpenServiceOrderWithItemsUseCase openServiceOrderWithItems,
        IAuthorizationService authorization)
    {
        _approveServiceOrder = approveServiceOrder;
        _cancelServiceOrder = cancelServiceOrder;
        _finalizeServiceOrder = finalizeServiceOrder;
        _deliverServiceOrder = deliverServiceOrder;
        _openServiceOrder = openServiceOrder;
        _updateServiceOrder = updateServiceOrder;
        _listServiceOrders = listServiceOrders;
        _listServiceOrdersByStatus = listServiceOrdersByStatus;
        _getServiceOrderById = getServiceOrderById;
        _trackServiceOrder = trackServiceOrder;
        _trackServiceOrdersByDocument = trackServiceOrdersByDocument;
        _openServiceOrderWithItems = openServiceOrderWithItems;
        _authorization = authorization;
    }

    [HttpGet(Name = "ListServiceOrders")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(IReadOnlyCollection<ServiceOrderListItemResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(CancellationToken cancellationToken)
    {
        var serviceOrders = await _listServiceOrders.ExecuteAsync(cancellationToken);
        return Ok(serviceOrders);
    }

    /// <summary>
    /// Lista OS em execução, aguardando aprovação, em diagnóstico e recebidas, nessa prioridade.
    /// </summary>
    /// <remarks>
    /// Em cada status, ordena por criação crescente e ID como desempate.
    /// Created, Rejected, Finalized, Delivered e status nulo ficam fora desta consulta;
    /// os registros e históricos são preservados.
    /// </remarks>
    [HttpGet("status", Name = "ListServiceOrdersByStatus")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(IReadOnlyCollection<ServiceOrderListItemResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    public async Task<IActionResult> ListByStatus(CancellationToken cancellationToken)
    {
        var serviceOrders = await _listServiceOrdersByStatus.ExecuteAsync(cancellationToken);
        return Ok(serviceOrders);
    }

    [HttpGet("{id:guid}", Name = "GetServiceOrderById")]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken) =>
        await this.ForOwnerAsync(
            _authorization,
            await _getServiceOrderById.ExecuteAsync(id, cancellationToken),
            serviceOrder => serviceOrder.CustomerId,
            serviceOrder => Ok(serviceOrder));

    [HttpGet("{id:guid}/track", Name = "TrackServiceOrder")]
    [ProducesResponseType(typeof(ServiceOrderTrackingResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Track(Guid id, CancellationToken cancellationToken) =>
        await this.ForOwnerAsync(
            _authorization,
            await _trackServiceOrder.ExecuteAsync(id, cancellationToken),
            tracking => tracking.CustomerId,
            tracking => Ok(tracking.Response));

    /// <summary>
    /// Lista as OS de um cliente, com o status de cada uma.
    /// </summary>
    /// <remarks>
    /// Com token de cliente, devolve as OS do próprio cliente, identificado pelo token; o parâmetro document é ignorado.
    /// Com token de admin, o parâmetro document é obrigatório e indica o CPF ou CNPJ do cliente.
    /// </remarks>
    /// <param name="document">CPF ou CNPJ do cliente. Obrigatório só para o admin.</param>
    /// <param name="cancellationToken">Token de cancelamento da requisição.</param>
    [HttpGet("track", Name = "TrackServiceOrdersByDocument")]
    [ProducesResponseType(typeof(IReadOnlyCollection<ServiceOrderTrackingSummaryResponse>), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    public async Task<IActionResult> TrackByDocument([FromQuery] string? document, CancellationToken cancellationToken)
    {
        if (!User.IsInRole(UserRoles.Admin))
        {
            var customerId = User.CustomerId();
            return customerId is null
                ? Forbid()
                : Ok(await _trackServiceOrdersByDocument.ExecuteForCustomerAsync(customerId.Value, cancellationToken));
        }

        if (string.IsNullOrWhiteSpace(document))
        {
            ModelState.AddModelError(nameof(document), "The document is required for an administrative token.");
            return ValidationProblem(ModelState);
        }

        var result = await _trackServiceOrdersByDocument.ExecuteAsync(document, cancellationToken);
        return Ok(result);
    }

    [HttpPost(Name = "OpenServiceOrder")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Open(OpenServiceOrderRequest request, CancellationToken cancellationToken)
    {
        var serviceOrder = await _openServiceOrder.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = serviceOrder.Id }, serviceOrder);
    }

    [HttpPost("with-items", Name = "OpenServiceOrderWithItems")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> OpenWithItems(
        OpenServiceOrderWithItemsRequest request,
        CancellationToken cancellationToken)
    {
        var serviceOrder = await _openServiceOrderWithItems.ExecuteAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = serviceOrder.Id }, serviceOrder);
    }

    [HttpPut(Name = "UpdateServiceOrder")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(UpdateServiceOrderRequest request, CancellationToken cancellationToken)
    {
        var service = await _updateServiceOrder.ExecuteAsync(request, cancellationToken);
        return Ok(service);
    }

    [HttpPost("{id:guid}/approve", Name = "ApproveServiceOrder")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Approve(Guid id, CancellationToken cancellationToken)
    {
        var service = await _approveServiceOrder.ExecuteAsync(id, cancellationToken);
        return Ok(service);
    }

    [HttpPost("{id:guid}/cancel", Name = "CancelServiceOrder")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Cancel(Guid id, CancellationToken cancellationToken)
    {
        var service = await _cancelServiceOrder.ExecuteAsync(id, cancellationToken);
        return Ok(service);
    }

    [HttpPost("{id:guid}/finalize", Name = "FinalizeServiceOrder")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Finalize(Guid id, CancellationToken cancellationToken)
    {
        var service = await _finalizeServiceOrder.ExecuteAsync(id, cancellationToken);
        return Ok(service);
    }

    [HttpPost("{id:guid}/deliver", Name = "DeliverServiceOrder")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(ServiceOrderDetailResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Deliver(Guid id, CancellationToken cancellationToken)
    {
        var service = await _deliverServiceOrder.ExecuteAsync(id, cancellationToken);
        return Ok(service);
    }

}
