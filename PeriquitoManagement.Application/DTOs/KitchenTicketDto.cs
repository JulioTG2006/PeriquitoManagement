namespace PeriquitoManagement.Application.DTOs;

public sealed record KitchenTicketDto(
    long Id,
    int Number,
    long OrderId,
    int? TableNumber,
    string WaiterName,
    DateTime CreatedAt,
    string Type,
    string CreatedBy,
    string? Reason,
    IReadOnlyList<KitchenTicketLineDto> Lines,
    bool IsReplay = false);

public sealed record KitchenTicketLineDto(
    long SourceOrderDetailId,
    string Action,
    string ItemName,
    int Quantity,
    int? PreviousQuantity,
    string? Observations,
    string? PreviousObservations,
    int? ReferenceTicketNumber);

public sealed record CreateKitchenTicketRequest(Guid IdempotencyKey, string? Reason);
