using System.Data;
using Moq;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Application.Interfaces;
using PeriquitoManagement.Application.UseCases.Auth;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Tests;

public sealed class AuthSessionUseCasesTests
{
    [Fact]
    public async Task LoginCreatesHashedRefreshSessionAndShortAccessToken()
    {
        var user = TestUser();
        var users = new Mock<IUserRepository>();
        users.Setup(repo => repo.GetByUsernameAsync("admin.dev", It.IsAny<CancellationToken>())).ReturnsAsync(user);
        var passwords = new Mock<IPasswordService>();
        passwords.Setup(service => service.VerifyPassword(user, "dev-password")).Returns(true);
        var tokens = TokenServiceMock();
        var refresh = RefreshServiceMock();
        var sessions = new Mock<IUserSessionRepository>();
        UserSession? stored = null;
        sessions.Setup(repo => repo.AddAsync(It.IsAny<UserSession>(), It.IsAny<CancellationToken>()))
            .Callback<UserSession, CancellationToken>((session, _) => stored = session).Returns(Task.CompletedTask);
        var uow = UnitOfWork();

        var result = await new LoginHandler(users.Object, passwords.Object, tokens.Object, refresh.Object, sessions.Object, uow.Object)
            .Handle(new LoginCommand(" admin.dev ", "dev-password"), default);

        Assert.NotNull(stored);
        Assert.Equal(user.Id, stored.UserId);
        Assert.Equal(user.Role.Name, stored.RoleName);
        Assert.NotEqual(result.RefreshToken, stored.RefreshTokenHash);
        Assert.Equal("access", result.Token.AccessToken);
        tokens.Verify(service => service.CreateToken(user.Id, user.Username, user.FullName, user.Role.Name, stored.Id), Times.Once);
        uow.Verify(unit => unit.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RefreshRotatesTokenWithoutExtendingAbsoluteSessionExpiry()
    {
        var sessionId = Guid.NewGuid();
        var session = TestSession(sessionId);
        var oldExpiry = session.ExpiresAt;
        var sessions = SessionRepository(session);
        var refresh = RefreshServiceMock();
        refresh.Setup(service => service.Create(sessionId)).Returns($"{sessionId:N}.rotated-secret");
        var uow = UnitOfWork();

        var result = await new RefreshSessionHandler(sessions.Object, refresh.Object, TokenServiceMock().Object, uow.Object)
            .Handle(new RefreshSessionCommand($"{sessionId:N}.old-secret"), default);

        Assert.Equal(oldExpiry, result.SessionExpiresAtUtc);
        Assert.Equal("stored-hash", session.RefreshTokenHash);
        Assert.NotNull(session.LastRefreshedAt);
        sessions.Verify(repo => repo.LockAsync(sessionId, It.IsAny<CancellationToken>()), Times.Once);
        uow.Verify(unit => unit.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RefreshRejectsDisabledAccountAndRevokesSession()
    {
        var sessionId = Guid.NewGuid();
        var session = TestSession(sessionId);
        session.User.IsActive = false;
        var sessions = SessionRepository(session);
        var uow = UnitOfWork();

        await Assert.ThrowsAsync<UnauthorizedException>(() => new RefreshSessionHandler(sessions.Object,
            RefreshServiceMock().Object, TokenServiceMock().Object, uow.Object)
            .Handle(new RefreshSessionCommand($"{sessionId:N}.old-secret"), default));

        Assert.NotNull(session.RevokedAt);
        uow.Verify(unit => unit.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task RefreshRejectsRoleChangeAndRollsNoNewToken()
    {
        var sessionId = Guid.NewGuid();
        var session = TestSession(sessionId);
        session.User.Role.Name = "Mesero";
        var sessions = SessionRepository(session);
        var tokens = TokenServiceMock();
        var uow = UnitOfWork();

        await Assert.ThrowsAsync<UnauthorizedException>(() => new RefreshSessionHandler(sessions.Object,
            RefreshServiceMock().Object, tokens.Object, uow.Object)
            .Handle(new RefreshSessionCommand($"{sessionId:N}.old-secret"), default));

        Assert.NotNull(session.RevokedAt);
        tokens.Verify(service => service.CreateToken(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>()), Times.Never);
    }

    [Fact]
    public async Task LogoutRevokesTheMatchingSession()
    {
        var sessionId = Guid.NewGuid();
        var session = TestSession(sessionId);
        var sessions = SessionRepository(session);
        var uow = UnitOfWork();

        await new LogoutSessionHandler(sessions.Object, uow.Object)
            .Handle(new LogoutSessionCommand($"{sessionId:N}.refresh-secret"), default);

        Assert.NotNull(session.RevokedAt);
        uow.Verify(unit => unit.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static User TestUser() => new()
    {
        Id = 42,
        Username = "admin.dev",
        FullName = "Administrador Dev",
        IsActive = true,
        Role = new Role { Id = 1, Name = "Administrador" }
    };

    private static UserSession TestSession(Guid id) => new()
    {
        Id = id,
        UserId = 42,
        RoleName = "Administrador",
        RefreshTokenHash = "old-hash",
        CreatedAt = DateTime.UtcNow.AddMinutes(-2),
        ExpiresAt = DateTime.UtcNow.AddHours(22),
        User = TestUser()
    };

    private static Mock<IUserSessionRepository> SessionRepository(UserSession session)
    {
        var repo = new Mock<IUserSessionRepository>();
        repo.Setup(item => item.LockAsync(session.Id, It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        repo.Setup(item => item.GetByIdAsync(session.Id, It.IsAny<CancellationToken>())).ReturnsAsync(session);
        repo.Setup(item => item.Update(session));
        return repo;
    }

    private static Mock<IRefreshTokenService> RefreshServiceMock()
    {
        var service = new Mock<IRefreshTokenService>();
        service.Setup(item => item.Create(It.IsAny<Guid>())).Returns<Guid>(id => $"{id:N}.new-secret");
        service.Setup(item => item.Hash(It.IsAny<string>())).Returns("stored-hash");
        service.Setup(item => item.Matches(It.IsAny<string>(), It.IsAny<Guid>(), It.IsAny<string>())).Returns(true);
        service.Setup(item => item.GetSessionExpiry(It.IsAny<DateTime>())).Returns<DateTime>(created => created.AddHours(24));
        return service;
    }

    private static Mock<ITokenService> TokenServiceMock()
    {
        var service = new Mock<ITokenService>();
        service.Setup(item => item.CreateToken(It.IsAny<long>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<Guid>()))
            .Returns<long, string, string, string, Guid>((id, username, name, role, _) =>
                new TokenResponse("access", DateTime.UtcNow.AddMinutes(15), new AuthenticatedUserDto(id, username, name, role)));
        return service;
    }

    private static Mock<IUnitOfWork> UnitOfWork()
    {
        var unit = new Mock<IUnitOfWork>();
        unit.Setup(item => item.BeginTransactionAsync(It.IsAny<CancellationToken>(), It.IsAny<IsolationLevel>())).Returns(Task.CompletedTask);
        unit.Setup(item => item.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        unit.Setup(item => item.CommitTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        unit.Setup(item => item.RollbackTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return unit;
    }
}
