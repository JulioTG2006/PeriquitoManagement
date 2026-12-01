using System.Data;
using Moq;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Application.UseCases.KitchenTickets;
using PeriquitoManagement.Application.UseCases.Orders;
using PeriquitoManagement.Domain.Constants;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Tests;

public sealed class KitchenTicketUseCasesTests
{
    [Fact]
    public async Task FirstTicketSnapshotsEveryLineWithoutFinancialFields()
    {
        var order = OpenOrder(Line(101, 2, "Sin cebolla"), Line(102, 1, "Sin picante", custom: "Misceláneo especial"));
        var (orders, tickets) = Repositories(order);
        var handler = new CreateKitchenTicketHandler(orders.Object, tickets.Object, UnitOfWork().Object);

        var result = await handler.Handle(new CreateKitchenTicketCommand(order.Id, 9, Guid.NewGuid(), null), default);

        Assert.Equal("Inicial", result.Type);
        Assert.Equal(2, result.Lines.Count);
        Assert.Contains(result.Lines, line => line.ItemName == "Ceviche" && line.Quantity == 2 && line.Observations == "Sin cebolla");
        Assert.Contains(result.Lines, line => line.ItemName == "Misceláneo especial");
        Assert.DoesNotContain(typeof(KitchenTicketDto).GetProperties(), property => property.Name.Contains("Price", StringComparison.OrdinalIgnoreCase) || property.Name.Contains("Cost", StringComparison.OrdinalIgnoreCase) || property.Name.Contains("Total", StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task AdditionalTicketContainsOnlyNewOrderLines()
    {
        var sent = Line(101, 2, null);
        var added = Line(102, 1, "Extra limón");
        var order = OpenOrder(sent, added);
        var history = new List<KitchenTicket> { Ticket(1, 1, LineSnapshot(101, "Preparar", 2, null)) };
        var (orders, tickets) = Repositories(order, history);

        var result = await new CreateKitchenTicketHandler(orders.Object, tickets.Object, UnitOfWork().Object)
            .Handle(new CreateKitchenTicketCommand(order.Id, 9, Guid.NewGuid(), null), default);

        Assert.Equal("Adicional", result.Type);
        var line = Assert.Single(result.Lines);
        Assert.Equal(102, line.SourceOrderDetailId);
        Assert.Equal("Extra limón", line.Observations);
    }

    [Fact]
    public async Task TicketReportsIndependentCorrectionAndRemoval()
    {
        var changed = Line(101, 1, "Sin cebolla");
        var order = OpenOrder(changed);
        var history = new List<KitchenTicket>
        {
            Ticket(1, 1,
                LineSnapshot(101, "Preparar", 2, null),
                LineSnapshot(102, "Preparar", 1, "Normal"))
        };
        var (orders, tickets) = Repositories(order, history);

        var result = await new CreateKitchenTicketHandler(orders.Object, tickets.Object, UnitOfWork().Object)
            .Handle(new CreateKitchenTicketCommand(order.Id, 9, Guid.NewGuid(), "Ajuste pedido por el cliente"), default);

        Assert.Equal("Correccion", result.Type);
        Assert.Contains(result.Lines, line => line.Action == "Correccion" && line.SourceOrderDetailId == 101
            && line.PreviousQuantity == 2 && line.Quantity == 1 && line.Observations == "Sin cebolla");
        Assert.Contains(result.Lines, line => line.Action == "Anulacion" && line.SourceOrderDetailId == 102
            && line.PreviousQuantity == 1 && line.Quantity == 0);
        Assert.Equal("Ajuste pedido por el cliente", result.Reason);
    }

    [Fact]
    public async Task ObservationOnlyChangeCreatesCorrectionWithSameQuantity()
    {
        var order = OpenOrder(Line(101, 2, "Sin cebolla"));
        var history = new List<KitchenTicket> { Ticket(1, 1, LineSnapshot(101, "Preparar", 2, null)) };
        var (orders, tickets) = Repositories(order, history);

        var result = await new CreateKitchenTicketHandler(orders.Object, tickets.Object, UnitOfWork().Object)
            .Handle(new CreateKitchenTicketCommand(order.Id, 9, Guid.NewGuid(), null), default);

        var correction = Assert.Single(result.Lines);
        Assert.Equal("Correccion", correction.Action);
        Assert.Equal(2, correction.PreviousQuantity);
        Assert.Equal(2, correction.Quantity);
        Assert.Null(correction.PreviousObservations);
        Assert.Equal("Sin cebolla", correction.Observations);
    }

    [Fact]
    public async Task RetryingSameIdempotencyKeyReturnsSameTicketWithoutAddingAnother()
    {
        var order = OpenOrder(Line(101, 1));
        var (orders, tickets) = Repositories(order);
        var unit = UnitOfWork();
        var handler = new CreateKitchenTicketHandler(orders.Object, tickets.Object, unit.Object);
        var key = Guid.NewGuid();
        var request = new CreateKitchenTicketCommand(order.Id, 9, key, null);

        var first = await handler.Handle(request, default);
        var retry = await handler.Handle(request, default);

        Assert.Equal(first.Id, retry.Id);
        Assert.True(retry.IsReplay);
        Assert.Single(await tickets.Object.GetByOrderAsync(order.Id));
        unit.Verify(item => item.SaveChangesAsync(It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task NoPendingChangesCannotCreateAnEmptyTicket()
    {
        var order = OpenOrder(Line(101, 1));
        var history = new List<KitchenTicket> { Ticket(1, 1, LineSnapshot(101, "Preparar", 1, null)) };
        var (orders, tickets) = Repositories(order, history);
        var handler = new CreateKitchenTicketHandler(orders.Object, tickets.Object, UnitOfWork().Object);

        await Assert.ThrowsAsync<ConflictException>(() => handler.Handle(
            new CreateKitchenTicketCommand(order.Id, 9, Guid.NewGuid(), null), default));
        Assert.Single(history);
    }

    [Fact]
    public async Task CancellingSentOrderCreatesAnAnnulmentAndKeepsOriginalTicket()
    {
        var order = OpenOrder(Line(101, 2, "Sin ají"));
        var original = Ticket(1, 1, LineSnapshot(101, "Preparar", 2, "Sin ají"));
        var history = new List<KitchenTicket> { original };
        var (orders, tickets) = Repositories(order, history);
        var handler = new CancelOrderHandler(orders.Object, new Mock<ITableRepository>().Object, tickets.Object, UnitOfWork().Object);

        await handler.Handle(new CancelOrderCommand(order.Id, 9, "ClienteCancelo"), default);

        Assert.Equal(OrderStatuses.Cancelled, order.Status);
        Assert.Equal("ClienteCancelo", order.CancellationReason);
        Assert.Equal(9, order.CancelledByUserId);
        Assert.NotNull(order.CancelledAt);
        Assert.Null(order.CancellationDetails);
        Assert.Equal(2, history.Count);
        var cancellation = history[1];
        Assert.Equal("Anulacion", cancellation.Type);
        Assert.Equal("El cliente canceló el pedido", cancellation.Reason);
        Assert.Equal(2, Assert.Single(cancellation.Lines).PreviousQuantity);
        Assert.Equal(1, Assert.Single(cancellation.Lines).ReferenceTicketId);
    }

    [Fact]
    public async Task OtherCancellationStoresTheCustomReasonWithoutDeletingOrderDetails()
    {
        var detail = Line(103, 2, "Sin cebolla");
        var order = OpenOrder(detail);
        var (orders, tickets) = Repositories(order);
        var handler = new CancelOrderHandler(orders.Object, new Mock<ITableRepository>().Object, tickets.Object, UnitOfWork().Object);

        await handler.Handle(new CancelOrderCommand(order.Id, 11, "Otro", "El cliente cambió de opinión", "Llamó al mesero"), default);

        Assert.Equal("Otro", order.CancellationReason);
        Assert.Equal("El cliente cambió de opinión", order.CancellationDetails);
        Assert.Equal("Llamó al mesero", order.CancellationNotes);
        Assert.Equal(11, order.CancelledByUserId);
        Assert.Same(detail, Assert.Single(order.OrderDetails));
    }

    [Theory]
    [InlineData("", null)]
    [InlineData("Otro", " ")]
    public async Task CancellationRejectsMissingOrInvalidReason(string reason, string? customReason)
    {
        var order = OpenOrder(Line(102, 1));
        var (orders, tickets) = Repositories(order);
        var unit = UnitOfWork();
        var handler = new CancelOrderHandler(orders.Object, new Mock<ITableRepository>().Object, tickets.Object, unit.Object);

        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(
            new CancelOrderCommand(order.Id, 9, reason, customReason), default));
        unit.Verify(item => item.BeginTransactionAsync(It.IsAny<CancellationToken>(), It.IsAny<IsolationLevel>()), Times.Never);
    }

    private static (Mock<IOrderRepository> Orders, Mock<IKitchenTicketRepository> Tickets) Repositories(
        Order order,
        List<KitchenTicket>? history = null)
    {
        history ??= [];
        var orders = new Mock<IOrderRepository>();
        orders.Setup(repository => repository.GetByIdForUpdateAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        orders.Setup(repository => repository.GetByIdWithDetailsAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        var tickets = new Mock<IKitchenTicketRepository>();
        tickets.Setup(repository => repository.GetByOrderAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(() => history.ToArray());
        tickets.Setup(repository => repository.GetByIdempotencyKeyAsync(It.IsAny<Guid>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync((Guid key, CancellationToken _) => history.FirstOrDefault(ticket => ticket.IdempotencyKey == key));
        tickets.Setup(repository => repository.AddAsync(It.IsAny<KitchenTicket>(), It.IsAny<CancellationToken>()))
            .Returns<KitchenTicket, CancellationToken>((ticket, _) =>
            {
                ticket.Id = history.Count + 1;
                foreach (var line in ticket.Lines)
                {
                    line.Id = ticket.Id * 100 + line.SourceOrderDetailId;
                    line.KitchenTicket = ticket;
                }
                history.Add(ticket);
                return Task.CompletedTask;
            });
        return (orders, tickets);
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

    private static Order OpenOrder(params OrderDetail[] lines)
    {
        var order = new Order
        {
            Id = 77,
            Status = OrderStatuses.Open,
            OrderedAt = DateTime.UtcNow,
            Table = new Table { TableNumber = 4 },
            Waiter = new User { FullName = "Mesero Dev", Username = "mesero.dev" }
        };
        foreach (var line in lines)
        {
            line.OrderId = order.Id;
            line.Order = order;
            order.OrderDetails.Add(line);
        }
        return order;
    }

    private static OrderDetail Line(long id, int quantity, string? observations = null, string? custom = null) => new()
    {
        Id = id, Quantity = quantity, Observations = observations, CustomDescription = custom,
        DishId = custom is null ? 5 : null,
        Dish = custom is null ? new Dish { Id = 5, Name = "Ceviche" } : null,
        UnitPrice = 12m, UnitCost = custom is null ? 4m : null
    };

    private static KitchenTicket Ticket(long id, int number, params KitchenTicketLine[] lines)
    {
        var ticket = new KitchenTicket
        {
            Id = id, OrderId = 77, SequenceNumber = number, Type = number == 1 ? "Inicial" : "Adicional",
            IdempotencyKey = Guid.NewGuid(), CreatedByUser = new User { FullName = "Julio Torres" }, Lines = lines.ToList()
        };
        foreach (var line in lines) { line.KitchenTicketId = id; line.KitchenTicket = ticket; }
        return ticket;
    }

    private static KitchenTicketLine LineSnapshot(long id, string action, int quantity, string? observations) => new()
    {
        SourceOrderDetailId = id, Action = action, ItemName = "Ceviche", Quantity = quantity, Observations = observations
    };
}
