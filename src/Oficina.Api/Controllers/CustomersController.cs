using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Oficina.Api.Authentication;
using Oficina.Application.Common;
using Oficina.Application.Customers;
using Oficina.Application.Customers.UseCases;
using Oficina.Application.Customers.UseCases.Queries;
using System.Diagnostics.CodeAnalysis;

namespace Oficina.Api.Controllers;

[ApiController]
[Authorize(Policy = AuthorizationPolicies.AdminOrCustomer)]
[Route("api/v1/customers")]
[ExcludeFromCodeCoverage]
public sealed class CustomersController : ControllerBase
{
    private readonly CreateCustomerUseCase _createCustomer;
    private readonly UpdateCustomerUseCase _updateCustomer;
    private readonly DeleteCustomerUseCase _deleteCustomer;
    private readonly ListCustomersUseCase _listCustomers;
    private readonly GetCustomerByIdUseCase _getCustomerById;
    private readonly IAuthorizationService _authorization;

    public CustomersController(
        CreateCustomerUseCase createCustomer,
        UpdateCustomerUseCase updateCustomer,
        DeleteCustomerUseCase deleteCustomer,
        ListCustomersUseCase listCustomers,
        GetCustomerByIdUseCase getCustomerById,
        IAuthorizationService authorization)
    {
        _createCustomer = createCustomer;
        _updateCustomer = updateCustomer;
        _deleteCustomer = deleteCustomer;
        _listCustomers = listCustomers;
        _getCustomerById = getCustomerById;
        _authorization = authorization;
    }

    [HttpGet(Name = "ListCustomers")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(PagedResponse<CustomerResponse>), StatusCodes.Status200OK)]
    public async Task<IActionResult> List(
        [FromQuery] PageRequest request,
        CancellationToken cancellationToken)
    {
        var customers = await _listCustomers.ListAsync(request, cancellationToken);
        return Ok(customers);
    }

    [HttpGet("{id:guid}", Name = "GetCustomerById")]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status403Forbidden)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetById(Guid id, CancellationToken cancellationToken)
    {
        var ownership = await _authorization.AuthorizeAsync(User, id, AuthorizationPolicies.CustomerOwnership);
        if (!ownership.Succeeded)
        {
            return Forbid();
        }

        var customer = await _getCustomerById.GetByIdAsync(id, cancellationToken);
        return customer is null ? NotFound() : Ok(customer);
    }

    [HttpPost(Name = "CreateCustomer")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status201Created)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public async Task<IActionResult> Create(CreateCustomerRequest request, CancellationToken cancellationToken)
    {
        var customer = await _createCustomer.CreateAsync(request, cancellationToken);
        return CreatedAtAction(nameof(GetById), new { id = customer.Id }, customer);
    }

    [HttpPut("{id:guid}", Name = "UpdateCustomer")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(typeof(CustomerResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status409Conflict)]
    public async Task<IActionResult> Update(
        Guid id,
        UpdateCustomerRequest request,
        CancellationToken cancellationToken)
    {
        var customer = await _updateCustomer.UpdateAsync(id, request, cancellationToken);
        return Ok(customer);
    }

    [HttpDelete("{id:guid}", Name = "DeleteCustomer")]
    [Authorize(Policy = AuthorizationPolicies.Admin)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    [ProducesResponseType(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> Delete(Guid id, CancellationToken cancellationToken)
    {
        var deleted = await _deleteCustomer.DeleteAsync(id, cancellationToken);
        return deleted ? NoContent() : NotFound();
    }
}
