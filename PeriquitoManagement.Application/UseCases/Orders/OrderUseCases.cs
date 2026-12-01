using MediatR;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Application.UseCases.KitchenTickets;
using PeriquitoManagement.Domain.Constants;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Application.UseCases.Orders;

public sealed record GetActiveOrdersQuery : IRequest<IReadOnlyList<OrderDto>>;
public sealed record GetAdminActiveOrdersQuery : IRequest<IReadOnlyList<AdminOrderDto>>;
public sealed record GetAllOrdersQuery : IRequest<IReadOnlyList<AdminOrderDto>>;
public sealed record GetOrderByIdQuery(long Id) : IRequest<OrderDto>;
public sealed record GetAdminOrderByIdQuery(long Id) : IRequest<AdminOrderDto>;
public sealed record GetActiveOrderByTableQuery(long TableId) : IRequest<OrderDto>;
public sealed record GetAdminActiveOrderByTableQuery(long TableId) : IRequest<AdminOrderDto>;
public sealed record CreateOrderCommand(long TableId, long WaiterId) : IRequest<OrderDto>;
public sealed record AddOrderItemCommand(long OrderId, long DishId, int Quantity, string? Observations) : IRequest<OrderDto>;
public sealed record AddMiscellaneousItemCommand(long OrderId, string Description, decimal UnitPrice, int Quantity, string? Observations) : IRequest<OrderDto>;
public sealed record SetOrderItemQuantityCommand(long OrderId, long OrderDetailId, int Quantity, string? Observations) : IRequest<OrderDto>;
public sealed record RemoveOrderItemCommand(long OrderId, long OrderDetailId) : IRequest<OrderDto>;
public sealed record CancelOrderCommand(long OrderId, long UserId, string Reason, string? CustomReason = null, string? Notes = null) : IRequest<OrderDto>;

public sealed class GetActiveOrdersHandler(IOrderRepository orders)
    : IRequestHandler<GetActiveOrdersQuery, IReadOnlyList<OrderDto>>
{
    public async Task<IReadOnlyList<OrderDto>> Handle(GetActiveOrdersQuery request, CancellationToken cancellationToken)
    {
        var records = await orders.GetOrdersAsync(activeOnly: true, cancellationToken);
        return records.Select(OrderMapping.ToPublicDto).ToArray();
    }
}

public sealed class GetAllOrdersHandler(IOrderRepository orders)
    : IRequestHandler<GetAllOrdersQuery, IReadOnlyList<AdminOrderDto>>
{
    public async Task<IReadOnlyList<AdminOrderDto>> Handle(GetAllOrdersQuery request, CancellationToken cancellationToken)
    {
        var records = await orders.GetOrdersAsync(activeOnly: false, cancellationToken);
        return records.Select(OrderMapping.ToAdminDto).ToArray();
    }
}

public sealed class GetAdminActiveOrdersHandler(IOrderRepository orders)
    : IRequestHandler<GetAdminActiveOrdersQuery, IReadOnlyList<AdminOrderDto>>
{
    public async Task<IReadOnlyList<AdminOrderDto>> Handle(GetAdminActiveOrdersQuery request, CancellationToken cancellationToken)
    {
        var records = await orders.GetOrdersAsync(activeOnly: true, cancellationToken);
        return records.Select(OrderMapping.ToAdminDto).ToArray();
    }
}

public sealed class GetOrderByIdHandler(IOrderRepository orders)
    : IRequestHandler<GetOrderByIdQuery, OrderDto>
{
    public async Task<OrderDto> Handle(GetOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdWithDetailsAsync(request.Id, cancellationToken);
        if (order is null || !OrderStatuses.Active.Contains(order.Status))
            throw new NotFoundException($"Active order {request.Id} was not found.");
        return OrderMapping.ToPublicDto(order);
    }
}

public sealed class GetAdminOrderByIdHandler(IOrderRepository orders)
    : IRequestHandler<GetAdminOrderByIdQuery, AdminOrderDto>
{
    public async Task<AdminOrderDto> Handle(GetAdminOrderByIdQuery request, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdWithDetailsAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException($"Order {request.Id} was not found.");
        return OrderMapping.ToAdminDto(order);
    }
}

public sealed class GetActiveOrderByTableHandler(IOrderRepository orders)
    : IRequestHandler<GetActiveOrderByTableQuery, OrderDto>
{
    public async Task<OrderDto> Handle(GetActiveOrderByTableQuery request, CancellationToken cancellationToken)
    {
        var order = await orders.GetActiveByTableAsync(request.TableId, cancellationToken)
            ?? throw new NotFoundException($"No active order exists for table {request.TableId}.");
        return OrderMapping.ToPublicDto(order);
    }
}

public sealed class GetAdminActiveOrderByTableHandler(IOrderRepository orders)
    : IRequestHandler<GetAdminActiveOrderByTableQuery, AdminOrderDto>
{
    public async Task<AdminOrderDto> Handle(GetAdminActiveOrderByTableQuery request, CancellationToken cancellationToken)
    {
        var order = await orders.GetActiveByTableAsync(request.TableId, cancellationToken)
            ?? throw new NotFoundException($"No active order exists for table {request.TableId}.");
        return OrderMapping.ToAdminDto(order);
    }
}

public sealed class CreateOrderHandler(
    IOrderRepository orders,
    ITableRepository tables,
    ICashSessionRepository cash,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(CreateOrderCommand request, CancellationToken cancellationToken)
    {
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await cash.LockRegisterAsync(cancellationToken);
            var table = await tables.GetByIdForUpdateAsync(request.TableId, cancellationToken)
                ?? throw new NotFoundException($"Table {request.TableId} was not found.");
            if (table.Status != TableStatuses.Available
                || await tables.HasActiveOrderAsync(table.Id, cancellationToken))
                throw new ConflictException("The table already has an active order or is unavailable.");

            var order = new Order
            {
                TableId = table.Id,
                Table = table,
                WaiterId = request.WaiterId,
                OrderedAt = DateTime.UtcNow,
                Status = OrderStatuses.Open,
                Total = 0m
            };
            table.Status = TableStatuses.Occupied;
            await orders.AddAsync(order, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return OrderMapping.ToPublicDto(
                await orders.GetByIdWithDetailsAsync(order.Id, cancellationToken) ?? order);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

public sealed class AddOrderItemHandler(
    IOrderRepository orders,
    IDishRepository dishes,
    IUnitOfWork unitOfWork)
    : IRequestHandler<AddOrderItemCommand, OrderDto>
{
    public async Task<OrderDto> Handle(AddOrderItemCommand request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            throw OrderValidation.InvalidQuantity();
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var order = await OrderCommands.ActiveOrderForUpdateAsync(orders, request.OrderId, cancellationToken);
            var dish = await dishes.GetByIdWithCategoryAsync(request.DishId, cancellationToken)
                ?? throw new NotFoundException($"Dish {request.DishId} was not found.");
            if (!dish.IsAvailable)
                throw new ConflictException("Unavailable dishes cannot be added to an order.");

            var detail = new OrderDetail
            {
                OrderId = order.Id,
                Order = order,
                DishId = dish.Id,
                Dish = dish,
                Quantity = request.Quantity,
                UnitPrice = dish.Price,
                UnitCost = dish.Cost,
                Observations = OrderValidation.NormalizeObservations(request.Observations)
            };
            order.OrderDetails.Add(detail);
            await orders.AddDetailAsync(detail, cancellationToken);

            OrderTotals.Recalculate(order);
            orders.Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return OrderMapping.ToPublicDto(order);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

public sealed class AddMiscellaneousItemHandler(IOrderRepository orders, IUnitOfWork unitOfWork)
    : IRequestHandler<AddMiscellaneousItemCommand, OrderDto>
{
    public async Task<OrderDto> Handle(AddMiscellaneousItemCommand request, CancellationToken cancellationToken)
    {
        OrderValidation.ValidateMiscellaneous(request.Description, request.UnitPrice, request.Quantity, request.Observations);
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var order = await OrderCommands.ActiveOrderForUpdateAsync(orders, request.OrderId, cancellationToken);
            var detail = new OrderDetail
            {
                OrderId = order.Id,
                Order = order,
                CustomDescription = request.Description.Trim(),
                Quantity = request.Quantity,
                UnitPrice = request.UnitPrice,
                UnitCost = null,
                Observations = OrderValidation.NormalizeObservations(request.Observations)
            };
            order.OrderDetails.Add(detail);
            await orders.AddDetailAsync(detail, cancellationToken);
            OrderTotals.Recalculate(order);
            orders.Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return OrderMapping.ToPublicDto(order);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

public sealed class SetOrderItemQuantityHandler(
    IOrderRepository orders,
    IDishRepository dishes,
    IUnitOfWork unitOfWork)
    : IRequestHandler<SetOrderItemQuantityCommand, OrderDto>
{
    public async Task<OrderDto> Handle(SetOrderItemQuantityCommand request, CancellationToken cancellationToken)
    {
        if (request.Quantity <= 0)
            throw OrderValidation.InvalidQuantity();
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var order = await OrderCommands.ActiveOrderForUpdateAsync(orders, request.OrderId, cancellationToken);
            var detail = order.OrderDetails.FirstOrDefault(item => item.Id == request.OrderDetailId)
                ?? throw new NotFoundException("The order line was not found.");
            if (request.Quantity > detail.Quantity && detail.DishId.HasValue)
            {
                var dish = await dishes.GetByIdWithCategoryAsync(detail.DishId.Value, cancellationToken)
                    ?? throw new NotFoundException($"Dish {detail.DishId.Value} was not found.");
                if (!dish.IsAvailable)
                    throw new ConflictException("Unavailable dishes cannot be added to an order.");
            }
            detail.Quantity = request.Quantity;
            detail.Observations = OrderValidation.NormalizeObservations(request.Observations);
            OrderTotals.Recalculate(order);
            orders.Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return OrderMapping.ToPublicDto(order);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

public sealed class RemoveOrderItemHandler(IOrderRepository orders, IUnitOfWork unitOfWork)
    : IRequestHandler<RemoveOrderItemCommand, OrderDto>
{
    public async Task<OrderDto> Handle(RemoveOrderItemCommand request, CancellationToken cancellationToken)
    {
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var order = await OrderCommands.ActiveOrderForUpdateAsync(orders, request.OrderId, cancellationToken);
            var detail = order.OrderDetails.FirstOrDefault(item => item.Id == request.OrderDetailId)
                ?? throw new NotFoundException("The order line was not found.");
            order.OrderDetails.Remove(detail);
            orders.DeleteDetail(detail);
            OrderTotals.Recalculate(order);
            orders.Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return OrderMapping.ToPublicDto(order);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

public sealed class CancelOrderHandler(
    IOrderRepository orders,
    ITableRepository tables,
    IKitchenTicketRepository kitchenTickets,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CancelOrderCommand, OrderDto>
{
    public async Task<OrderDto> Handle(CancelOrderCommand request, CancellationToken cancellationToken)
    {
        var reasonLabel = CancellationValidation.Validate(request.Reason, request.CustomReason, request.Notes);
        var customReason = request.Reason == "Otro" ? request.CustomReason!.Trim() : null;
        var cancellationNotes = string.IsNullOrWhiteSpace(request.Notes) ? null : request.Notes.Trim();
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var order = await OrderCommands.ActiveOrderForUpdateAsync(orders, request.OrderId, cancellationToken);
            var history = await kitchenTickets.GetByOrderAsync(order.Id, cancellationToken);
            var activeLines = KitchenTicketDiff.GetLatestActiveLines(history);
            if (activeLines.Count > 0)
            {
                var ticketReason = string.Join(" · ", new[] { reasonLabel, customReason, cancellationNotes }.Where(value => !string.IsNullOrWhiteSpace(value)));
                if (ticketReason.Length > 250)
                    throw new ValidationException(new Dictionary<string, string[]> { ["notes"] = ["El motivo y las observaciones superan el límite de 250 caracteres de la comanda de anulación."] });
                var cancellationTicket = new KitchenTicket
                {
                    OrderId = order.Id,
                    SequenceNumber = history.Max(ticket => ticket.SequenceNumber) + 1,
                    Type = "Anulacion",
                    CreatedAt = DateTime.UtcNow,
                    CreatedByUserId = request.UserId,
                    IdempotencyKey = Guid.NewGuid(),
                    Reason = ticketReason,
                    Lines = activeLines.Select(item => new KitchenTicketLine
                    {
                        SourceOrderDetailId = item.line.SourceOrderDetailId,
                        Action = "Anulacion",
                        ItemName = item.line.ItemName,
                        Quantity = 0,
                        PreviousQuantity = item.line.Quantity,
                        PreviousObservations = item.line.Observations,
                        ReferenceTicketId = item.ticket.Id
                    }).ToList()
                };
                await kitchenTickets.AddAsync(cancellationTicket, cancellationToken);
            }
            if (order.TableId.HasValue)
            {
                var table = await tables.GetByIdForUpdateAsync(order.TableId.Value, cancellationToken)
                    ?? throw new NotFoundException($"Table {order.TableId.Value} was not found.");
                table.Status = TableStatuses.Available;
            }
            order.Status = OrderStatuses.Cancelled;
            order.ClosedAt = DateTime.UtcNow;
            order.CancelledAt = order.ClosedAt;
            order.CancelledByUserId = request.UserId;
            order.CancellationReason = request.Reason;
            order.CancellationDetails = customReason;
            order.CancellationNotes = cancellationNotes;
            orders.Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return OrderMapping.ToPublicDto(order);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

internal static class OrderMapping
{
    public static OrderDto ToPublicDto(Order order) => new(
        order.Id, order.TableId, order.Table?.TableNumber, order.WaiterId,
        order.Waiter?.Username ?? string.Empty, order.OrderedAt, order.ClosedAt, order.Status,
        order.Total, order.OrderDetails.Select(detail => new OrderDetailDto(
            detail.Id, detail.DishId, detail.CustomDescription ?? detail.Dish?.Name ?? "Misceláneo", detail.Quantity,
            detail.UnitPrice, detail.UnitPrice * detail.Quantity, detail.Observations, detail.DishId is null)).ToArray());

    public static AdminOrderDto ToAdminDto(Order order) => new(
        order.Id, order.TableId, order.Table?.TableNumber, order.WaiterId,
        order.Waiter?.Username ?? string.Empty, order.OrderedAt, order.ClosedAt, order.Status,
        order.Total,
        order.OrderDetails.Any(detail => detail.UnitCost is null) ? null : order.OrderDetails.Sum(detail => detail.UnitCost!.Value * detail.Quantity),
        order.OrderDetails.Select(detail => new AdminOrderDetailDto(
            detail.Id, detail.DishId, detail.CustomDescription ?? detail.Dish?.Name ?? "Misceláneo", detail.Quantity,
            detail.UnitPrice, detail.UnitCost, detail.UnitPrice * detail.Quantity, detail.Observations, detail.DishId is null)).ToArray(),
        order.CancellationReason, order.CancellationDetails, order.CancellationNotes, order.CancelledAt, order.CancelledByUser?.FullName);
}

internal static class OrderTotals
{
    private const decimal MaximumTotal = 9_999_999_999.99m;

    public static void Recalculate(Order order)
    {
        var total = order.OrderDetails.Sum(detail => detail.UnitPrice * detail.Quantity);
        if (total > MaximumTotal)
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["total"] = ["Order total exceeds NUMERIC(12,2)."]
            });
        order.Total = total;
    }
}

internal static class OrderValidation
{
    private const decimal MaximumAmount = 9_999_999_999.99m;

    public static ValidationException InvalidQuantity() =>
        new(new Dictionary<string, string[]> { ["quantity"] = ["La cantidad debe ser mayor que cero."] });

    public static string? NormalizeObservations(string? observations)
    {
        var value = observations?.Trim();
        if (value?.Length > 1000)
            throw new ValidationException(new Dictionary<string, string[]> { ["observations"] = ["Las observaciones no pueden superar 1000 caracteres."] });
        return string.IsNullOrEmpty(value) ? null : value;
    }

    public static void ValidateMiscellaneous(string description, decimal price, int quantity, string? observations)
    {
        if (string.IsNullOrWhiteSpace(description) || description.Trim().Length > 200)
            throw new ValidationException(new Dictionary<string, string[]> { ["description"] = ["La descripción es obligatoria y admite hasta 200 caracteres."] });
        if (price <= 0 || price > MaximumAmount || decimal.Round(price, 2) != price)
            throw new ValidationException(new Dictionary<string, string[]> { ["unitPrice"] = ["El precio debe ser positivo y tener como máximo dos decimales."] });
        if (quantity <= 0)
            throw InvalidQuantity();
        NormalizeObservations(observations);
    }
}

internal static class CancellationValidation
{
    private static readonly IReadOnlyDictionary<string, string> Reasons = new Dictionary<string, string>
    {
        ["ClienteCancelo"] = "El cliente canceló el pedido",
        ["ErrorRegistro"] = "Error al registrar el pedido",
        ["FaltaInsumos"] = "Falta de insumos",
        ["DemoraAtencion"] = "Demora en la atención",
        ["Otro"] = "Otro motivo"
    };

    public static string Validate(string? reason, string? customReason, string? notes)
    {
        if (reason is null || !Reasons.TryGetValue(reason, out var label))
            throw new ValidationException(new Dictionary<string, string[]> { ["reason"] = ["Selecciona un motivo de cancelación válido."] });
        if (reason == "Otro" && string.IsNullOrWhiteSpace(customReason))
            throw new ValidationException(new Dictionary<string, string[]> { ["customReason"] = ["Describe el motivo seleccionado como Otro."] });
        if (customReason?.Trim().Length > 500 || notes?.Trim().Length > 500)
            throw new ValidationException(new Dictionary<string, string[]> { ["notes"] = ["Las descripciones admiten hasta 500 caracteres."] });
        return label;
    }
}

internal static class OrderCommands
{
    public static async Task<Order> ActiveOrderForUpdateAsync(
        IOrderRepository orders,
        long id,
        CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdForUpdateAsync(id, cancellationToken)
            ?? throw new NotFoundException($"Order {id} was not found.");
        if (!OrderStatuses.Active.Contains(order.Status))
            throw new ConflictException("A finalized or cancelled order cannot be modified.");
        return order;
    }
}
