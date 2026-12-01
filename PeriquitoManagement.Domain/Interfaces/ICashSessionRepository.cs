using PeriquitoManagement.Domain.Entities;

namespace PeriquitoManagement.Domain.Interfaces;

public interface ICashSessionRepository
{
    Task<CashSession?> GetOpenAsync(bool forUpdate = false, CancellationToken cancellationToken = default);
    Task<CashSession?> GetByIdAsync(long id, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CashSession>> GetBetweenAsync(DateTime? fromUtc, DateTime? toUtc, CancellationToken cancellationToken = default);
    Task<long> CountActiveOrdersAsync(CancellationToken cancellationToken = default);
    Task<IReadOnlyList<long>> GetActiveOrderIdsAsync(CancellationToken cancellationToken = default);
    Task<(decimal Cash, decimal Yape, decimal Total, long Count)> GetSalesTotalsAsync(long sessionId, CancellationToken cancellationToken = default);
    Task<(decimal Inflows, decimal Withdrawals)> GetMovementTotalsAsync(long sessionId, CancellationToken cancellationToken = default);
    Task<IReadOnlyList<CashMovement>> GetMovementsAsync(long sessionId, CancellationToken cancellationToken = default);
    Task AddAsync(CashSession session, CancellationToken cancellationToken = default);
    Task AddMovementAsync(CashMovement movement, CancellationToken cancellationToken = default);
    void Update(CashSession session);
    Task LockRegisterAsync(CancellationToken cancellationToken = default);
}
