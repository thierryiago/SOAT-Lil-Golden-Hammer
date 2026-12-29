namespace Oficina.Domain.ServiceOrders;

public sealed class ServiceOrderTransitionRejectedException(string message) : InvalidOperationException(message)
{
}
