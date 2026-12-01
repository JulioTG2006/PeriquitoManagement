namespace PeriquitoManagement.Application.DTOs;

public sealed record SaleDto(
    long Id,
    long OrderId,
    DateTime SoldAt,
    decimal TotalAmount,
    decimal? GrossProfit,
    decimal? TotalCost,
    short? TableNumber,
    string WaiterName,
    IReadOnlyList<SaleDetailDto> Details,
    string? PaymentMethod = null,
    decimal? ReceivedAmount = null,
    decimal? ChangeAmount = null,
    string? PaymentReference = null);

public sealed record SaleDetailDto(
    long Id,
    long? DishId,
    string DishName,
    int Quantity,
    decimal UnitPrice,
    decimal? UnitCost,
    decimal Subtotal,
    string? Observations,
    bool IsCustom = false);

public sealed record SaleConfirmationDto(
    long Id,
    long OrderId,
    DateTime SoldAt,
    decimal TotalAmount,
    string PaymentMethod,
    decimal ReceivedAmount,
    decimal ChangeAmount,
    string? PaymentReference);

public sealed record CompleteSaleRequest(string PaymentMethod, decimal? ReceivedAmount, bool? YapeConfirmed, string? PaymentReference);
