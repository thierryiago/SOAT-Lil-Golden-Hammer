namespace Oficina.Domain.ServiceOrders;

public static class ServiceOrderTransitionRejection
{
    private const string RejectionKey = "Oficina.ServiceOrder.TransitionRejected";

    // Preserve the existing InvalidOperationException contract while identifying rejected transitions.
    public static InvalidOperationException Create(string message)
    {
        var exception = new InvalidOperationException(message);
        exception.Data[RejectionKey] = true;
        return exception;
    }

    public static bool IsRejection(Exception exception) => exception.Data[RejectionKey] is true;
}
