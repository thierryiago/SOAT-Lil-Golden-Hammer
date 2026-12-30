using Oficina.Application.Metrics;
using Oficina.Application.Customers;
using Oficina.Domain.Customers;

namespace Oficina.Application.ServiceOrders.UseCases.Queries;

public sealed class TrackServiceOrdersByDocumentUseCase(
    IServiceOrderRepository serviceOrders,
    ICustomerRepository customers)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;
    private readonly ICustomerRepository _customerRepository = customers;

    public Task<IReadOnlyCollection<ServiceOrderTrackingSummaryResponse>> ExecuteAsync(
        string document,
        CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync<IReadOnlyCollection<ServiceOrderTrackingSummaryResponse>>(nameof(TrackServiceOrdersByDocumentUseCase), async () =>
        {
            var customer = await _customerRepository.GetByDocumentAsync(
                Customer.NormalizeDocument(document),
                cancellationToken);
            if (customer is null)
            {
                return [];
            }

            return await ListForCustomerAsync(customer.Id, cancellationToken);
        }, cancellationToken);

    public Task<IReadOnlyCollection<ServiceOrderTrackingSummaryResponse>> ExecuteForCustomerAsync(
        Guid customerId,
        CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync(nameof(TrackServiceOrdersByDocumentUseCase),
            () => ListForCustomerAsync(customerId, cancellationToken), cancellationToken);

    private async Task<IReadOnlyCollection<ServiceOrderTrackingSummaryResponse>> ListForCustomerAsync(
        Guid customerId,
        CancellationToken cancellationToken)
    {
        var orders = await _serviceOrderRepository.ListByCustomerAsync(customerId, cancellationToken);
        return [.. orders
            .OrderByDescending(order => order.CreatedAt)
            .Select(order => new ServiceOrderTrackingSummaryResponse(
                order.Id,
                order.Status?.ToString(),
                order.Description,
                order.CreatedAt))];
    }
}
