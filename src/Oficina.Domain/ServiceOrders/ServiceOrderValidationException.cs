namespace Oficina.Domain.ServiceOrders;

public sealed class ServiceOrderValidationException(string message) : InvalidOperationException(message)
{
}
