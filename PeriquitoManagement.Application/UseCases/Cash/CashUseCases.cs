using MediatR;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Application.UseCases.Cash;

public sealed record GetCashStatusQuery : IRequest<CashSessionDto?>;
public sealed record GetCashHistoryQuery(DateTime? FromUtc, DateTime? ToUtc) : IRequest<IReadOnlyList<CashSessionDto>>;
public sealed record OpenCashCommand(long UserId, decimal OpeningCash, string? Notes) : IRequest<CashSessionDto>;
public sealed record RegisterCashMovementCommand(long UserId, string MovementType, decimal Amount, string Reason) : IRequest<CashMovementDto>;
public sealed record CloseCashCommand(long UserId, decimal CountedCash, decimal VerifiedYape, string? Notes, string? DifferenceReason) : IRequest<CashSessionDto>;

public sealed class GetCashStatusHandler(ICashSessionRepository cash) : IRequestHandler<GetCashStatusQuery, CashSessionDto?>
{
    public async Task<CashSessionDto?> Handle(GetCashStatusQuery request, CancellationToken cancellationToken)
    {
        var session = await cash.GetOpenAsync(cancellationToken: cancellationToken);
        return session is null ? null : await CashMapping.Current(session, cash, cancellationToken);
    }
}

public sealed class GetCashHistoryHandler(ICashSessionRepository cash) : IRequestHandler<GetCashHistoryQuery, IReadOnlyList<CashSessionDto>>
{
    public async Task<IReadOnlyList<CashSessionDto>> Handle(GetCashHistoryQuery request, CancellationToken cancellationToken)
    {
        if (request.FromUtc > request.ToUtc) throw CashValidation.Invalid("dateRange", "La fecha inicial debe ser anterior o igual a la fecha final.");
        return (await cash.GetBetweenAsync(request.FromUtc, request.ToUtc, cancellationToken)).Where(session => session.ClosedAt is not null).Select(session => CashMapping.Stored(session)).ToArray();
    }
}

public sealed class OpenCashHandler(ICashSessionRepository cash, IUnitOfWork uow) : IRequestHandler<OpenCashCommand, CashSessionDto>
{
    public async Task<CashSessionDto> Handle(OpenCashCommand request, CancellationToken cancellationToken)
    {
        CashValidation.Amount(request.OpeningCash, "openingCash", true);
        var notes = CashValidation.Text(request.Notes, 500, "notes");
        await uow.BeginTransactionAsync(cancellationToken);
        try
        {
            await cash.LockRegisterAsync(cancellationToken);
            if (await cash.GetOpenAsync(cancellationToken: cancellationToken) is not null) throw new ConflictException("Ya existe una sesión de caja abierta.");
            var session = new CashSession { OpenedAt = DateTime.UtcNow, OpenedByUserId = request.UserId, OpeningCash = request.OpeningCash, OpeningNotes = notes };
            await cash.AddAsync(session, cancellationToken); await uow.SaveChangesAsync(cancellationToken); await uow.CommitTransactionAsync(cancellationToken);
            return CashMapping.Stored(await cash.GetByIdAsync(session.Id, cancellationToken) ?? session);
        }
        catch { await uow.RollbackTransactionAsync(CancellationToken.None); throw; }
    }
}

public sealed class RegisterCashMovementHandler(ICashSessionRepository cash, IUnitOfWork uow) : IRequestHandler<RegisterCashMovementCommand, CashMovementDto>
{
    public async Task<CashMovementDto> Handle(RegisterCashMovementCommand request, CancellationToken cancellationToken)
    {
        if (request.MovementType is not ("Entrada" or "Retiro")) throw CashValidation.Invalid("movementType", "El movimiento debe ser Entrada o Retiro.");
        CashValidation.Amount(request.Amount, "amount", false);
        var reason = CashValidation.Text(request.Reason, 250, "reason") ?? throw CashValidation.Invalid("reason", "El motivo es obligatorio.");
        await uow.BeginTransactionAsync(cancellationToken);
        try
        {
            await cash.LockRegisterAsync(cancellationToken);
            var session = await cash.GetOpenAsync(true, cancellationToken) ?? throw new ConflictException("No hay una caja abierta.");
            var movement = new CashMovement { CashSessionId = session.Id, MovementType = request.MovementType, Amount = request.Amount, Reason = reason, CreatedAt = DateTime.UtcNow, CreatedByUserId = request.UserId };
            await cash.AddMovementAsync(movement, cancellationToken); await uow.SaveChangesAsync(cancellationToken); await uow.CommitTransactionAsync(cancellationToken);
            return (await cash.GetMovementsAsync(session.Id, cancellationToken)).Where(item => item.Id == movement.Id)
                .Select(CashMapping.Movement).First();
        }
        catch { await uow.RollbackTransactionAsync(CancellationToken.None); throw; }
    }
}

public sealed class CloseCashHandler(ICashSessionRepository cash, IUnitOfWork uow) : IRequestHandler<CloseCashCommand, CashSessionDto>
{
    public async Task<CashSessionDto> Handle(CloseCashCommand request, CancellationToken cancellationToken)
    {
        CashValidation.Amount(request.CountedCash, "countedCash", true); CashValidation.Amount(request.VerifiedYape, "verifiedYape", true);
        var notes = CashValidation.Text(request.Notes, 500, "notes"); var differenceReason = CashValidation.Text(request.DifferenceReason, 500, "differenceReason");
        await uow.BeginTransactionAsync(cancellationToken);
        try
        {
            await cash.LockRegisterAsync(cancellationToken);
            var session = await cash.GetOpenAsync(true, cancellationToken) ?? throw new ConflictException("No hay una caja abierta para cerrar.");
            var active = await cash.GetActiveOrderIdsAsync(cancellationToken);
            if (active.Count > 0) throw new ConflictException($"No se puede cerrar la caja mientras existan pedidos activos: {string.Join(", ", active)}.");
            var sales = await cash.GetSalesTotalsAsync(session.Id, cancellationToken); var movements = await cash.GetMovementTotalsAsync(session.Id, cancellationToken);
            var expected = session.OpeningCash + sales.Cash + movements.Inflows - movements.Withdrawals;
            var cashDiff = request.CountedCash - expected; var yapeDiff = request.VerifiedYape - sales.Yape;
            if ((cashDiff != 0 || yapeDiff != 0) && differenceReason is null) throw CashValidation.Invalid("differenceReason", "Indica el motivo de la diferencia de efectivo o Yape.");
            session.ClosedAt = DateTime.UtcNow; session.ClosedByUserId = request.UserId; session.CashSales = sales.Cash; session.YapeSales = sales.Yape; session.TotalSales = sales.Total;
            session.CashInflows = movements.Inflows; session.CashWithdrawals = movements.Withdrawals; session.ExpectedCash = expected; session.CountedCash = request.CountedCash;
            session.VerifiedYape = request.VerifiedYape; session.CashDifference = cashDiff; session.YapeDifference = yapeDiff; session.ClosingNotes = notes; session.DifferenceReason = differenceReason;
            session.SalesCount = sales.Count;
            cash.Update(session); await uow.SaveChangesAsync(cancellationToken); await uow.CommitTransactionAsync(cancellationToken);
            return CashMapping.Stored(session, sales.Count);
        }
        catch { await uow.RollbackTransactionAsync(CancellationToken.None); throw; }
    }
}

internal static class CashMapping
{
    public static async Task<CashSessionDto> Current(CashSession session, ICashSessionRepository repo, CancellationToken ct)
    {
        var sales = await repo.GetSalesTotalsAsync(session.Id, ct); var mov = await repo.GetMovementTotalsAsync(session.Id, ct);
        var rows = await repo.GetMovementsAsync(session.Id, ct);
        return new(session.Id, session.OpenedAt, session.OpenedByUser?.FullName ?? "", session.OpeningCash, session.OpeningNotes, null, null,
            sales.Count, sales.Cash, sales.Yape, sales.Total, mov.Inflows, mov.Withdrawals, session.OpeningCash + sales.Cash + mov.Inflows - mov.Withdrawals,
            null, null, null, null, null, null, true, rows.Select(Movement).ToArray());
    }
    public static CashSessionDto Stored(CashSession s, long count = 0) => new(s.Id, s.OpenedAt, s.OpenedByUser?.FullName ?? "", s.OpeningCash, s.OpeningNotes,
        s.ClosedAt, s.ClosedByUser?.FullName, count == 0 ? s.SalesCount ?? 0 : count, s.CashSales ?? 0, s.YapeSales ?? 0, s.TotalSales ?? 0, s.CashInflows ?? 0, s.CashWithdrawals ?? 0,
        s.ExpectedCash ?? 0, s.CountedCash, s.VerifiedYape, s.CashDifference, s.YapeDifference, s.ClosingNotes, s.DifferenceReason, s.ClosedAt is null);
    public static CashMovementDto Movement(CashMovement movement) => new(movement.Id, movement.CashSessionId, movement.MovementType, movement.Amount, movement.Reason, movement.CreatedAt, movement.CreatedByUser.FullName);
}

internal static class CashValidation
{
    private const decimal Max = 9_999_999_999.99m;
    public static void Amount(decimal amount, string field, bool zero)
    { if (amount < 0 || (!zero && amount == 0) || amount > Max || decimal.Round(amount, 2) != amount) throw Invalid(field, "El importe debe ser válido, con hasta dos decimales."); }
    public static string? Text(string? value, int max, string field)
    { var text = value?.Trim(); if (text?.Length > max) throw Invalid(field, $"El texto admite hasta {max} caracteres."); return string.IsNullOrEmpty(text) ? null : text; }
    public static ValidationException Invalid(string field, string message) => new(new Dictionary<string, string[]> { [field] = [message] });
}
