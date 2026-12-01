using Microsoft.EntityFrameworkCore;
using PeriquitoManagement.Domain.Constants;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;
using PeriquitoManagement.Infrastructure.Persistence;

namespace PeriquitoManagement.Infrastructure.Repositories;

public sealed class CashSessionRepository(PeriquitoDbContext context) : ICashSessionRepository
{
    public Task<CashSession?> GetOpenAsync(bool forUpdate = false, CancellationToken cancellationToken = default)
    {
        IQueryable<CashSession> query = context.CashSessions
            .Include(session => session.OpenedByUser)
            .Include(session => session.ClosedByUser)
            .Where(session => session.ClosedAt == null);
        if (forUpdate)
            query = context.CashSessions.FromSqlRaw("SELECT * FROM cash_sessions WHERE closed_at IS NULL FOR UPDATE")
                .Include(session => session.OpenedByUser).Include(session => session.ClosedByUser);
        return query.FirstOrDefaultAsync(cancellationToken);
    }

    public Task<CashSession?> GetByIdAsync(long id, CancellationToken cancellationToken = default) =>
        context.CashSessions.AsNoTracking().Include(session => session.OpenedByUser).Include(session => session.ClosedByUser)
            .FirstOrDefaultAsync(session => session.Id == id, cancellationToken);

    public async Task<IReadOnlyList<CashSession>> GetBetweenAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken = default)
    {
        var query = context.CashSessions.AsNoTracking().Include(session => session.OpenedByUser).Include(session => session.ClosedByUser).AsQueryable();
        if (fromUtc.HasValue) query = query.Where(session => session.OpenedAt >= fromUtc.Value);
        if (toUtc.HasValue) query = query.Where(session => session.OpenedAt < toUtc.Value);
        return await query.OrderByDescending(session => session.OpenedAt).ToListAsync(cancellationToken);
    }

    public Task<long> CountActiveOrdersAsync(CancellationToken cancellationToken = default) =>
        context.Orders.LongCountAsync(order => OrderStatuses.Active.Contains(order.Status), cancellationToken);

    public async Task<IReadOnlyList<long>> GetActiveOrderIdsAsync(CancellationToken cancellationToken = default) =>
        await context.Orders.AsNoTracking().Where(order => OrderStatuses.Active.Contains(order.Status))
            .OrderBy(order => order.Id).Select(order => order.Id).ToListAsync(cancellationToken);

    public async Task<(decimal Cash, decimal Yape, decimal Total, long Count)> GetSalesTotalsAsync(long sessionId, CancellationToken cancellationToken = default)
    {
        var sales = context.Sales.Where(sale => sale.CashSessionId == sessionId);
        var cash = await sales.Where(sale => sale.PaymentMethod == "Efectivo").SumAsync(sale => (decimal?)sale.TotalAmount, cancellationToken) ?? 0m;
        var yape = await sales.Where(sale => sale.PaymentMethod == "Yape").SumAsync(sale => (decimal?)sale.TotalAmount, cancellationToken) ?? 0m;
        var total = await sales.SumAsync(sale => (decimal?)sale.TotalAmount, cancellationToken) ?? 0m;
        var count = await sales.LongCountAsync(cancellationToken);
        return (cash, yape, total, count);
    }

    public async Task<(decimal Inflows, decimal Withdrawals)> GetMovementTotalsAsync(long sessionId, CancellationToken cancellationToken = default)
    {
        var movements = context.CashMovements.Where(movement => movement.CashSessionId == sessionId);
        var inflows = await movements.Where(movement => movement.MovementType == "Entrada").SumAsync(movement => (decimal?)movement.Amount, cancellationToken) ?? 0m;
        var withdrawals = await movements.Where(movement => movement.MovementType == "Retiro").SumAsync(movement => (decimal?)movement.Amount, cancellationToken) ?? 0m;
        return (inflows, withdrawals);
    }

    public async Task<IReadOnlyList<CashMovement>> GetMovementsAsync(long sessionId, CancellationToken cancellationToken = default) =>
        await context.CashMovements.AsNoTracking().Include(movement => movement.CreatedByUser)
            .Where(movement => movement.CashSessionId == sessionId).OrderByDescending(movement => movement.CreatedAt)
            .ToListAsync(cancellationToken);

    public Task AddAsync(CashSession session, CancellationToken cancellationToken = default) => context.CashSessions.AddAsync(session, cancellationToken).AsTask();
    public Task AddMovementAsync(CashMovement movement, CancellationToken cancellationToken = default) => context.CashMovements.AddAsync(movement, cancellationToken).AsTask();
    public void Update(CashSession session) => context.CashSessions.Update(session);

    public async Task LockRegisterAsync(CancellationToken cancellationToken = default)
    {
        await context.Database.ExecuteSqlRawAsync("SELECT pg_advisory_xact_lock(81461201)", cancellationToken);
    }
}
