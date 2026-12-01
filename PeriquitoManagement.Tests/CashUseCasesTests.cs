using System.Data;
using Moq;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Application.UseCases.Cash;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Tests;

public sealed class CashUseCasesTests
{
    [Fact]
    public async Task OpeningCashAllowsZeroAndStoresOpeningAmount()
    {
        var cash = new Mock<ICashSessionRepository>();
        cash.Setup(repo => repo.GetOpenAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync((CashSession?)null);
        cash.Setup(repo => repo.AddAsync(It.IsAny<CashSession>(), It.IsAny<CancellationToken>()))
            .Returns<CashSession, CancellationToken>((session, _) => { session.Id = 10; return Task.CompletedTask; });
        cash.Setup(repo => repo.LockRegisterAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var uow = UnitOfWork();

        var result = await new OpenCashHandler(cash.Object, uow.Object).Handle(new OpenCashCommand(7, 0m, null), default);

        Assert.Equal(0m, result.OpeningCash);
        Assert.True(result.IsOpen);
        Assert.Equal(1, cash.Invocations.Count(call => call.Method.Name == nameof(ICashSessionRepository.LockRegisterAsync)));
    }

    [Fact]
    public async Task OpeningSecondCashSessionIsRejected()
    {
        var cash = OpenSession(new CashSession { Id = 10, OpenedByUserId = 7, OpenedAt = DateTime.UtcNow });
        var uow = UnitOfWork();
        await Assert.ThrowsAsync<ConflictException>(() => new OpenCashHandler(cash.Object, uow.Object)
            .Handle(new OpenCashCommand(7, 5m, null), default));
        uow.Verify(unit => unit.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseCalculatesExpectedPhysicalCashAndYapeSeparately()
    {
        var session = new CashSession { Id = 12, OpeningCash = 10m, OpenedByUserId = 1, OpenedAt = DateTime.UtcNow };
        var cash = OpenSession(session);
        cash.Setup(repo => repo.GetActiveOrderIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<long>());
        cash.Setup(repo => repo.GetSalesTotalsAsync(session.Id, It.IsAny<CancellationToken>())).ReturnsAsync((30m, 5m, 35m, 2L));
        cash.Setup(repo => repo.GetMovementTotalsAsync(session.Id, It.IsAny<CancellationToken>())).ReturnsAsync((4m, 3m));
        var uow = UnitOfWork();

        var result = await new CloseCashHandler(cash.Object, uow.Object)
            .Handle(new CloseCashCommand(8, 40m, 6m, "Cierre", "Diferencia verificada"), default);

        Assert.Equal(41m, result.ExpectedCash);
        Assert.Equal(-1m, result.CashDifference);
        Assert.Equal(1m, result.YapeDifference);
        Assert.Equal(35m, result.TotalSales);
        Assert.Equal(2, result.SalesCount);
        Assert.False(result.IsOpen);
    }

    [Fact]
    public async Task CloseRequiresReasonForCashOrYapeDifference()
    {
        var session = new CashSession { Id = 12, OpeningCash = 0m, OpenedByUserId = 1, OpenedAt = DateTime.UtcNow };
        var cash = OpenSession(session);
        cash.Setup(repo => repo.GetActiveOrderIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(Array.Empty<long>());
        cash.Setup(repo => repo.GetSalesTotalsAsync(session.Id, It.IsAny<CancellationToken>())).ReturnsAsync((0m, 0m, 0m, 0L));
        cash.Setup(repo => repo.GetMovementTotalsAsync(session.Id, It.IsAny<CancellationToken>())).ReturnsAsync((0m, 0m));
        var uow = UnitOfWork();
        await Assert.ThrowsAsync<ValidationException>(() => new CloseCashHandler(cash.Object, uow.Object)
            .Handle(new CloseCashCommand(8, 1m, 0m, null, null), default));
        uow.Verify(unit => unit.CommitTransactionAsync(It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task CloseListsActiveOrdersAndRollsBack()
    {
        var cash = OpenSession(new CashSession { Id = 12, OpenedByUserId = 1, OpenedAt = DateTime.UtcNow });
        cash.Setup(repo => repo.GetActiveOrderIdsAsync(It.IsAny<CancellationToken>())).ReturnsAsync(new long[] { 22, 24 });
        var uow = UnitOfWork();
        var error = await Assert.ThrowsAsync<ConflictException>(() => new CloseCashHandler(cash.Object, uow.Object)
            .Handle(new CloseCashCommand(8, 0m, 0m, null, null), default));
        Assert.Contains("22, 24", error.Message);
        uow.Verify(unit => unit.RollbackTransactionAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    private static Mock<ICashSessionRepository> OpenSession(CashSession session)
    {
        var mock = new Mock<ICashSessionRepository>();
        mock.Setup(repo => repo.GetOpenAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>())).ReturnsAsync(session);
        mock.Setup(repo => repo.LockRegisterAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return mock;
    }

    private static Mock<IUnitOfWork> UnitOfWork()
    {
        var mock = new Mock<IUnitOfWork>();
        mock.Setup(unit => unit.BeginTransactionAsync(It.IsAny<CancellationToken>(), It.IsAny<IsolationLevel>())).Returns(Task.CompletedTask);
        mock.Setup(unit => unit.SaveChangesAsync(It.IsAny<CancellationToken>())).ReturnsAsync(1);
        mock.Setup(unit => unit.CommitTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        mock.Setup(unit => unit.RollbackTransactionAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return mock;
    }
}
