namespace PeriquitoManagement.Application.DTOs;

public sealed record OrderDto(
    long Id,
    long? TableId,
    short? TableNumber,
    long WaiterId,
    string WaiterUsername,
    DateTime OrderedAt,
    DateTime? ClosedAt,
    string Status,
    decimal Total,
    IReadOnlyList<OrderDetailDto> Details);

public sealed record AdminOrderDto(
    long Id,
    long? TableId,
    short? TableNumber,
    long WaiterId,
    string WaiterUsername,
    DateTime OrderedAt,
    DateTime? ClosedAt,
    string Status,
    decimal Total,
    decimal? TotalCost,
    IReadOnlyList<AdminOrderDetailDto> Details,
    string? CancellationReason = null,
    string? CancellationDetails = null,
    string? CancellationNotes = null,
    DateTime? CancelledAt = null,
    string? CancelledBy = null);

public sealed record CancelOrderRequest(string Reason, string? CustomReason, string? Notes);

public sealed record CreateOrderRequest(long TableId);

public sealed record AddOrderItemRequest(long DishId, int Quantity, string? Observations = null);

public sealed record AddMiscellaneousItemRequest(string Description, decimal UnitPrice, int Quantity, string? Observations = null);

public sealed record SetOrderItemQuantityRequest(int Quantity);

public sealed record UpdateOrderItemRequest(int Quantity, string? Observations = null);
