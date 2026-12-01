using System.Data;
using Moq;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Application.UseCases.Orders;
using PeriquitoManagement.Application.UseCases.Sales;
using PeriquitoManagement.Domain.Constants;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Tests;

public sealed class OrderAndSaleRulesTests
{
    [Fact]
    public async Task AddingSameDishTwiceKeepsIndependentLinesAndObservations()
    {
        var order = OpenOrder();
        var (handler, orders) = AddDishHandler(order);
        var dish = AvailableDish();
        var dishes = new Mock<IDishRepository>();
        dishes.Setup(repository => repository.GetByIdWithCategoryAsync(dish.Id, It.IsAny<CancellationToken>()))
            .ReturnsAsync(dish);
        var unit = UnitOfWork();
        var add = new AddOrderItemHandler(orders.Object, dishes.Object, unit.Object);

        await add.Handle(new AddOrderItemCommand(order.Id, dish.Id, 3, "Sin cebolla"), default);
        await add.Handle(new AddOrderItemCommand(order.Id, dish.Id, 1, "Sin picante"), default);

        Assert.Equal(2, order.OrderDetails.Count);
        Assert.Equal(new[] { "Sin cebolla", "Sin picante" }, order.OrderDetails.Select(line => line.Observations));
        Assert.Equal(40m, order.Total);
        Assert.NotSame(order.OrderDetails.ElementAt(0), order.OrderDetails.ElementAt(1));
        _ = handler;
    }

    [Fact]
    public async Task QuantityAndObservationsUpdateOnlyTheSelectedLine()
    {
        var first = Line(31, quantity: 3, observations: "Sin cebolla");
        var second = Line(32, quantity: 1, observations: "Sin picante");
        var order = OpenOrder(first, second);
        var orders = OrderRepository(order);
        var unit = UnitOfWork();
        var dishes = new Mock<IDishRepository>();
        var handler = new SetOrderItemQuantityHandler(orders.Object, dishes.Object, unit.Object);

        await handler.Handle(new SetOrderItemQuantityCommand(order.Id, first.Id, 2, "Poca cebolla"), default);

        Assert.Equal(2, first.Quantity);
        Assert.Equal("Poca cebolla", first.Observations);
        Assert.Equal(1, second.Quantity);
        Assert.Equal("Sin picante", second.Observations);
        Assert.Equal(30m, order.Total);
    }

    [Fact]
    public async Task RemovingOneLineLeavesSameDishSiblingUntouched()
    {
        var first = Line(41, quantity: 2, observations: "Sin cebolla");
        var second = Line(42, quantity: 1, observations: "Normal");
        var order = OpenOrder(first, second);
        var orders = OrderRepository(order);
        var handler = new RemoveOrderItemHandler(orders.Object, UnitOfWork().Object);

        await handler.Handle(new RemoveOrderItemCommand(order.Id, first.Id), default);

        Assert.Single(order.OrderDetails);
        Assert.Same(second, order.OrderDetails.Single());
        Assert.Equal(10m, order.Total);
    }

    [Fact]
    public async Task MiscellaneousItemStoresDescriptionAndPriceAndRecalculatesTotal()
    {
        var order = OpenOrder(Line(51, quantity: 2));
        var orders = OrderRepository(order);
        var handler = new AddMiscellaneousItemHandler(orders.Object, UnitOfWork().Object);

        await handler.Handle(new AddMiscellaneousItemCommand(order.Id, "Botella de agua", 4.50m, 2, "Sin hielo"), default);

        var custom = Assert.Single(order.OrderDetails, line => line.DishId is null);
        Assert.Equal("Botella de agua", custom.CustomDescription);
        Assert.Equal(4.50m, custom.UnitPrice);
        Assert.Null(custom.UnitCost);
        Assert.Equal("Sin hielo", custom.Observations);
        Assert.Equal(29m, order.Total);
    }

    [Theory]
    [InlineData(" ", 2.00, 1)]
    [InlineData("Cargo", 0, 1)]
    [InlineData("Cargo", -1, 1)]
    [InlineData("Cargo", 1.005, 1)]
    [InlineData("Cargo", 1, 0)]
    public async Task MiscellaneousItemRejectsInvalidDescriptionPriceOrQuantity(string description, decimal price, int quantity)
    {
        var handler = new AddMiscellaneousItemHandler(OrderRepository(OpenOrder()).Object, UnitOfWork().Object);

        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(
            new AddMiscellaneousItemCommand(1, description, price, quantity, null), default));
    }

    [Fact]
    public async Task CompletingKnownCostSaleCalculatesProfitAndClosesOrder()
    {
        var line = Line(61, quantity: 2, unitPrice: 20m, unitCost: 8m);
        var order = OpenOrder(line);
        order.TableId = null;
        var orders = OrderRepository(order);
        var sales = new Mock<ISaleRepository>();
        var cash = OpenCashRepository();
        sales.Setup(repository => repository.ExistsForOrderAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        sales.Setup(repository => repository.AddAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var handler = new CompleteOrderHandler(orders.Object, new Mock<ITableRepository>().Object, sales.Object, cash.Object, UnitOfWork().Object);

        await handler.Handle(new CompleteOrderCommand(order.Id, "Efectivo", 40m, null, null), default);

        Assert.NotNull(order.Sale);
        Assert.Equal(40m, order.Sale!.TotalAmount);
        Assert.Equal(24m, order.Sale.GrossProfit);
        Assert.Equal(OrderStatuses.Closed, order.Status);
        Assert.Equal(40m, order.Sale.ReceivedAmount);
        Assert.Equal(0m, order.Sale.ChangeAmount);
        Assert.Equal("Efectivo", order.Sale.PaymentMethod);
    }

    [Theory]
    [InlineData("Efectivo", "39.99", null)]
    [InlineData("Yape", null, false)]
    public async Task CompletionRejectsInsufficientCashOrUnconfirmedYape(string method, string? receivedText, bool? confirmed)
    {
        decimal? received = receivedText is null ? null : decimal.Parse(receivedText, System.Globalization.CultureInfo.InvariantCulture);
        var order = OpenOrder(Line(81, unitPrice: 40m));
        order.TableId = null;
        var sales = new Mock<ISaleRepository>();
        sales.Setup(repo => repo.ExistsForOrderAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        var handler = new CompleteOrderHandler(OrderRepository(order).Object, new Mock<ITableRepository>().Object,
            sales.Object, OpenCashRepository().Object, UnitOfWork().Object);

        await Assert.ThrowsAsync<ValidationException>(() => handler.Handle(
            new CompleteOrderCommand(order.Id, method, received, confirmed, null), default));
        Assert.Null(order.Sale);
        Assert.Equal(OrderStatuses.Open, order.Status);
    }

    [Fact]
    public async Task CompletingOrderWithUnknownCustomCostDoesNotInventProfit()
    {
        var known = Line(71, quantity: 1, unitPrice: 20m, unitCost: 8m);
        var custom = new OrderDetail { Id = 72, Quantity = 1, UnitPrice = 5m, UnitCost = null, CustomDescription = "Servicio especial" };
        var order = OpenOrder(known, custom);
        order.TableId = null;
        var orders = OrderRepository(order);
        var sales = new Mock<ISaleRepository>();
        var cash = OpenCashRepository();
        sales.Setup(repository => repository.ExistsForOrderAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(false);
        sales.Setup(repository => repository.AddAsync(It.IsAny<Sale>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        var handler = new CompleteOrderHandler(orders.Object, new Mock<ITableRepository>().Object, sales.Object, cash.Object, UnitOfWork().Object);

        await handler.Handle(new CompleteOrderCommand(order.Id, "Efectivo", 25m, null, null), default);

        Assert.NotNull(order.Sale);
        Assert.Equal(25m, order.Sale!.TotalAmount);
        Assert.Null(order.Sale.GrossProfit);
    }

    private static (AddOrderItemHandler Handler, Mock<IOrderRepository> Orders) AddDishHandler(Order order)
    {
        var orders = OrderRepository(order);
        var dishes = new Mock<IDishRepository>();
        var dish = AvailableDish();
        dishes.Setup(repository => repository.GetByIdWithCategoryAsync(dish.Id, It.IsAny<CancellationToken>())).ReturnsAsync(dish);
        return (new AddOrderItemHandler(orders.Object, dishes.Object, UnitOfWork().Object), orders);
    }

    private static Mock<IOrderRepository> OrderRepository(Order order)
    {
        var mock = new Mock<IOrderRepository>();
        mock.Setup(repository => repository.GetByIdForUpdateAsync(order.Id, It.IsAny<CancellationToken>())).ReturnsAsync(order);
        mock.Setup(repository => repository.AddDetailAsync(It.IsAny<OrderDetail>(), It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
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

    private static Mock<ICashSessionRepository> OpenCashRepository()
    {
        var cash = new Mock<ICashSessionRepository>();
        cash.Setup(repository => repository.GetOpenAsync(It.IsAny<bool>(), It.IsAny<CancellationToken>()))
            .ReturnsAsync(new CashSession { Id = 3, OpeningCash = 0m, OpenedAt = DateTime.UtcNow, OpenedByUserId = 1 });
        cash.Setup(repository => repository.LockRegisterAsync(It.IsAny<CancellationToken>())).Returns(Task.CompletedTask);
        return cash;
    }

    private static Order OpenOrder(params OrderDetail[] details)
    {
        var order = new Order { Id = 10, Status = OrderStatuses.Open, OrderedAt = DateTime.UtcNow, Total = 0m };
        foreach (var detail in details)
        {
            detail.OrderId = order.Id;
            detail.Order = order;
            order.OrderDetails.Add(detail);
        }
        order.Total = order.OrderDetails.Sum(line => line.UnitPrice * line.Quantity);
        return order;
    }

    private static OrderDetail Line(long id, int quantity = 1, string? observations = null, decimal unitPrice = 10m, decimal? unitCost = 4m) =>
        new() { Id = id, DishId = 2, Quantity = quantity, UnitPrice = unitPrice, UnitCost = unitCost, Observations = observations, Dish = new Dish { Id = 2, Name = "Ceviche", IsAvailable = true } };

    private static Dish AvailableDish() => new() { Id = 2, Name = "Ceviche", Price = 10m, Cost = 4m, IsAvailable = true };
}
