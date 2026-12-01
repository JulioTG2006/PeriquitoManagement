namespace PeriquitoManagement.Application.DTOs;

public sealed record CashSessionDto(long Id, DateTime OpenedAt, string OpenedBy, decimal OpeningCash, string? OpeningNotes, DateTime? ClosedAt, string? ClosedBy, long SalesCount, decimal CashSales, decimal YapeSales, decimal TotalSales, decimal CashInflows, decimal CashWithdrawals, decimal ExpectedCash, decimal? CountedCash, decimal? VerifiedYape, decimal? CashDifference, decimal? YapeDifference, string? ClosingNotes, string? DifferenceReason, bool IsOpen, IReadOnlyList<CashMovementDto>? Movements = null);
public sealed record CashMovementDto(long Id, long CashSessionId, string MovementType, decimal Amount, string Reason, DateTime CreatedAt, string CreatedBy);
public sealed record OpenCashRequest(decimal OpeningCash, string? Notes);
public sealed record CashMovementRequest(decimal Amount, string Reason);
public sealed record CloseCashRequest(decimal CountedCash, decimal VerifiedYape, string? Notes, string? DifferenceReason);
