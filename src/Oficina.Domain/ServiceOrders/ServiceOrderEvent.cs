namespace Oficina.Domain.ServiceOrders;

public abstract record ServiceOrderEvent(Guid ServiceOrderId, DateTimeOffset OccurredAt);

public sealed record ServiceOrderCreated(Guid ServiceOrderId, DateTimeOffset OccurredAt)
    : ServiceOrderEvent(ServiceOrderId, OccurredAt);

public sealed record ServiceOrderStatusChanged(
    Guid ServiceOrderId,
    ServiceOrderStatus? PreviousStatus,
    ServiceOrderStatus CurrentStatus,
    DateTimeOffset? PreviousStatusEnteredAt,
    DateTimeOffset OccurredAt)
    : ServiceOrderEvent(ServiceOrderId, OccurredAt);
