namespace Oficina.Application.ServiceOrders;

public sealed class ServiceOrderNotAwaitingApprovalException : InvalidOperationException
{
    public ServiceOrderNotAwaitingApprovalException(string? currentStatus)
        : base($"Invalid service order for this action. Current status: {currentStatus ?? "None"}.")
    {
    }
}
