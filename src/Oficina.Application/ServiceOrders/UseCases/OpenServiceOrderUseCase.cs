using Oficina.Application.Metrics;
using Oficina.Application.Notifications;
using Oficina.Application.Customers;
using Oficina.Application.Vehicles;
using Oficina.Domain.ServiceOrders;

namespace Oficina.Application.ServiceOrders.UseCases;

public sealed class OpenServiceOrderUseCase(
    IServiceOrderRepository serviceOrders,
    ICustomerRepository customers,
    IVehicleRepository vehicles,
    ServiceOrderStatusNotifier notifier,
    TimeProvider? timeProvider = null)
{
    private readonly IServiceOrderRepository _serviceOrderRepository = serviceOrders;
    private readonly ICustomerRepository _customerRepository = customers;
    private readonly IVehicleRepository _vehicleRepository = vehicles;

    public Task<ServiceOrderDetailResponse> ExecuteAsync(
        OpenServiceOrderRequest request,
        CancellationToken cancellationToken) =>
        BusinessMetrics.TrackProcessingAsync<ServiceOrderDetailResponse>(nameof(OpenServiceOrderUseCase), async () =>
        {
            var customer = await _customerRepository.GetByIdAsync(request.CustomerId, cancellationToken);
            if (customer is null)
                throw BusinessMetrics.MissingResource("Customer was not found.");

            var vehicle = await _vehicleRepository.GetByIdAsync(request.VehicleId, cancellationToken);
            if (vehicle is null)
                throw BusinessMetrics.MissingResource("Vehicle was not found.");

            var serviceOrder = ServiceOrder.Open(request.CustomerId, request.VehicleId, request.Description, (timeProvider ?? TimeProvider.System).GetUtcNow());
            await _serviceOrderRepository.AddAsync(serviceOrder, cancellationToken);
            await notifier.NotifyAsync(serviceOrder, null, cancellationToken);
            return ServiceOrderResponseMapper.MapDetail(serviceOrder);
        }, cancellationToken);
}
