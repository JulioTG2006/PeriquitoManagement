using PeriquitoManagement.Domain.Entities;

namespace PeriquitoManagement.Domain.Interfaces;

public interface IUserSessionRepository
{
    Task AddAsync(UserSession session, CancellationToken cancellationToken = default);
    Task LockAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<UserSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken = default);
    Task<bool> IsActiveAsync(Guid sessionId, long userId, string role, CancellationToken cancellationToken = default);
    Task<int> RevokeForUserAsync(long userId, DateTime revokedAtUtc, CancellationToken cancellationToken = default);
    void Update(UserSession session);
}
