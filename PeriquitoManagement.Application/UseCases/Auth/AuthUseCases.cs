using MediatR;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Application.Interfaces;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Application.UseCases.Auth;

public sealed record LoginCommand(string? Username, string? Password) : IRequest<AuthSessionIssue>;
public sealed record RefreshSessionCommand(string? RefreshToken) : IRequest<AuthSessionIssue>;
public sealed record LogoutSessionCommand(string? RefreshToken) : IRequest;

public sealed class LoginHandler(
    IUserRepository users,
    IPasswordService passwords,
    ITokenService tokens,
    IRefreshTokenService refreshTokens,
    IUserSessionRepository sessions,
    IUnitOfWork unitOfWork)
    : IRequestHandler<LoginCommand, AuthSessionIssue>
{
    public async Task<AuthSessionIssue> Handle(
        LoginCommand request,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(request.Username) || string.IsNullOrEmpty(request.Password))
            throw new UnauthorizedException("Invalid username or password.");

        var user = await users.GetByUsernameAsync(request.Username.Trim(), cancellationToken);
        if (user is null || !user.IsActive || user.Role is null
            || !passwords.VerifyPassword(user, request.Password))
            throw new UnauthorizedException("Invalid username or password.");

        var now = DateTime.UtcNow;
        var session = new UserSession
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            RoleName = user.Role.Name,
            CreatedAt = now,
            ExpiresAt = refreshTokens.GetSessionExpiry(now)
        };
        var refreshToken = refreshTokens.Create(session.Id);
        session.RefreshTokenHash = refreshTokens.Hash(refreshToken);

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await sessions.AddAsync(session, cancellationToken);
            var token = tokens.CreateToken(user.Id, user.Username, user.FullName, user.Role.Name, session.Id);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return new AuthSessionIssue(token, refreshToken, session.ExpiresAt);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

public sealed class RefreshSessionHandler(
    IUserSessionRepository sessions,
    IRefreshTokenService refreshTokens,
    ITokenService tokens,
    IUnitOfWork unitOfWork)
    : IRequestHandler<RefreshSessionCommand, AuthSessionIssue>
{
    public async Task<AuthSessionIssue> Handle(RefreshSessionCommand request, CancellationToken cancellationToken)
    {
        if (!RefreshTokenServiceTokenParser.TryParse(request.RefreshToken, out var sessionId))
            throw new UnauthorizedException("The authentication session is invalid.");

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        var committed = false;
        var revoked = false;
        AuthSessionIssue? issue = null;
        try
        {
            await sessions.LockAsync(sessionId, cancellationToken);
            var session = await sessions.GetByIdAsync(sessionId, cancellationToken);
            if (session is null || session.RevokedAt is not null || session.ExpiresAt <= DateTime.UtcNow
                || !refreshTokens.Matches(request.RefreshToken!, sessionId, session.RefreshTokenHash))
                throw new UnauthorizedException("The authentication session is invalid or expired.");

            if (!session.User.IsActive || session.User.Role.Name != session.RoleName)
            {
                session.RevokedAt = DateTime.UtcNow;
                sessions.Update(session);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                await unitOfWork.CommitTransactionAsync(cancellationToken);
                committed = true;
                revoked = true;
            }
            else
            {
                var refreshToken = refreshTokens.Create(session.Id);
                session.RefreshTokenHash = refreshTokens.Hash(refreshToken);
                session.LastRefreshedAt = DateTime.UtcNow;
                sessions.Update(session);
                var token = tokens.CreateToken(session.UserId, session.User.Username, session.User.FullName,
                    session.User.Role.Name, session.Id);
                await unitOfWork.SaveChangesAsync(cancellationToken);
                await unitOfWork.CommitTransactionAsync(cancellationToken);
                committed = true;
                issue = new AuthSessionIssue(token, refreshToken, session.ExpiresAt);
            }
        }
        catch
        {
            if (!committed) await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
        if (revoked) throw new UnauthorizedException("The account is inactive or its permissions changed.");
        return issue!;
    }
}

public sealed class LogoutSessionHandler(
    IUserSessionRepository sessions,
    IUnitOfWork unitOfWork) : IRequestHandler<LogoutSessionCommand>
{
    public async Task Handle(LogoutSessionCommand request, CancellationToken cancellationToken)
    {
        if (!RefreshTokenServiceTokenParser.TryParse(request.RefreshToken, out var sessionId)) return;
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await sessions.LockAsync(sessionId, cancellationToken);
            var session = await sessions.GetByIdAsync(sessionId, cancellationToken);
            if (session is not null && session.RevokedAt is null)
            {
                session.RevokedAt = DateTime.UtcNow;
                sessions.Update(session);
                await unitOfWork.SaveChangesAsync(cancellationToken);
            }
            await unitOfWork.CommitTransactionAsync(cancellationToken);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

internal static class RefreshTokenServiceTokenParser
{
    public static bool TryParse(string? token, out Guid sessionId)
    {
        sessionId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(token)) return false;
        var separator = token.IndexOf('.');
        return separator == 32 && Guid.TryParseExact(token[..separator], "N", out sessionId)
            && token.Length > separator + 1;
    }
}
