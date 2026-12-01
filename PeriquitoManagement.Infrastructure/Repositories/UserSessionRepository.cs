using Microsoft.EntityFrameworkCore;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;
using PeriquitoManagement.Infrastructure.Persistence;

namespace PeriquitoManagement.Infrastructure.Repositories;

public sealed class UserSessionRepository(PeriquitoDbContext context) : IUserSessionRepository
{
    public Task AddAsync(UserSession session, CancellationToken cancellationToken = default) =>
        context.UserSessions.AddAsync(session, cancellationToken).AsTask();

    public async Task LockAsync(Guid sessionId, CancellationToken cancellationToken = default)
    {
        var lockId = BitConverter.ToInt64(sessionId.ToByteArray(), 0);
        await context.Database.ExecuteSqlInterpolatedAsync($"SELECT pg_advisory_xact_lock({lockId})", cancellationToken);
    }

    public Task<UserSession?> GetByIdAsync(Guid sessionId, CancellationToken cancellationToken = default) =>
        context.UserSessions.Include(session => session.User).ThenInclude(user => user.Role)
            .FirstOrDefaultAsync(session => session.Id == sessionId, cancellationToken);

    public Task<bool> IsActiveAsync(Guid sessionId, long userId, string role, CancellationToken cancellationToken = default) =>
        context.UserSessions.AsNoTracking().AnyAsync(session => session.Id == sessionId
            && session.UserId == userId && session.RevokedAt == null && session.ExpiresAt > DateTime.UtcNow
            && session.RoleName == role && session.User.IsActive && session.User.Role.Name == role, cancellationToken);

    public Task<int> RevokeForUserAsync(long userId, DateTime revokedAtUtc, CancellationToken cancellationToken = default) =>
        context.UserSessions.Where(session => session.UserId == userId && session.RevokedAt == null)
            .ExecuteUpdateAsync(update => update.SetProperty(session => session.RevokedAt, revokedAtUtc), cancellationToken);

    public void Update(UserSession session) => context.UserSessions.Update(session);
}
