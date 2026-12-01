using MediatR;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Domain.Constants;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Application.UseCases.Sales;

public sealed record CompleteOrderCommand(long OrderId, string PaymentMethod, decimal? ReceivedAmount, bool? YapeConfirmed, string? PaymentReference) : IRequest<SaleConfirmationDto>;
public sealed record GetSalesQuery(DateTimeOffset? FromUtc, DateTimeOffset? ToUtc, string? PaymentMethod = null)
    : IRequest<IReadOnlyList<SaleDto>>;
public sealed record GetSaleByIdQuery(long Id) : IRequest<SaleDto>;

public sealed class CompleteOrderHandler(
    IOrderRepository orders,
    ITableRepository tables,
    ISaleRepository sales,
    ICashSessionRepository cash,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CompleteOrderCommand, SaleConfirmationDto>
{
    public async Task<SaleConfirmationDto> Handle(
        CompleteOrderCommand request,
        CancellationToken cancellationToken)
    {
        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            await cash.LockRegisterAsync(cancellationToken);
            var cashSession = await cash.GetOpenAsync(forUpdate: true, cancellationToken)
                ?? throw new ConflictException("No hay una caja abierta. Solicita al administrador que abra la caja antes de cobrar.");
            var order = await orders.GetByIdForUpdateAsync(request.OrderId, cancellationToken)
                ?? throw new NotFoundException($"Order {request.OrderId} was not found.");
            if (!OrderStatuses.Active.Contains(order.Status))
                throw new ConflictException("Only active orders can be completed.");
            if (order.OrderDetails.Count == 0)
                throw new ConflictException("An empty order cannot be completed.");
            if (order.Sale is not null || await sales.ExistsForOrderAsync(order.Id, cancellationToken))
                throw new ConflictException("This order already has a sale.");

            var total = order.OrderDetails.Sum(detail => detail.UnitPrice * detail.Quantity);
            var costKnown = order.OrderDetails.All(detail => detail.UnitCost.HasValue);
            var cost = costKnown ? order.OrderDetails.Sum(detail => detail.UnitCost!.Value * detail.Quantity) : (decimal?)null;
            decimal? profit = cost.HasValue ? total - cost.Value : null;
            if (profit < 0)
                throw new ConflictException("The sale cannot be recorded because its gross profit would be negative.");
            if (total > 9_999_999_999.99m || cost > 9_999_999_999.99m || profit > 9_999_999_999.99m)
                throw new ConflictException("The sale amount exceeds the database numeric limit.");

            var payment = PaymentValidation.Validate(request, total);

            Table? table = null;
            if (order.TableId.HasValue)
            {
                table = await tables.GetByIdForUpdateAsync(order.TableId.Value, cancellationToken)
                    ?? throw new NotFoundException($"Table {order.TableId.Value} was not found.");
            }

            var sale = new Sale
            {
                OrderId = order.Id,
                Order = order,
                SoldAt = DateTime.UtcNow,
                TotalAmount = total,
                GrossProfit = profit,
                PaymentMethod = request.PaymentMethod,
                ReceivedAmount = payment.Received,
                ChangeAmount = payment.Change,
                PaymentReference = payment.Reference,
                YapeConfirmed = request.PaymentMethod == "Yape" ? true : null,
                CashSessionId = cashSession.Id,
                CashSession = cashSession
            };
            order.Status = OrderStatuses.Closed;
            order.ClosedAt = DateTime.UtcNow;
            order.Total = total;
            order.Sale = sale;
            if (table is not null)
                table.Status = TableStatuses.Available;

            await sales.AddAsync(sale, cancellationToken);
            orders.Update(order);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return new SaleConfirmationDto(sale.Id, sale.OrderId, sale.SoldAt, sale.TotalAmount,
                sale.PaymentMethod!, sale.ReceivedAmount!.Value, sale.ChangeAmount!.Value, sale.PaymentReference);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }
}

public sealed class GetSalesHandler(ISaleRepository sales)
    : IRequestHandler<GetSalesQuery, IReadOnlyList<SaleDto>>
{
    public async Task<IReadOnlyList<SaleDto>> Handle(GetSalesQuery request, CancellationToken cancellationToken)
    {
        if (request.FromUtc.HasValue && request.ToUtc.HasValue
            && request.FromUtc.Value > request.ToUtc.Value)
            throw new ValidationException(new Dictionary<string, string[]>
            {
                ["dateRange"] = ["FromUtc must be earlier than or equal to ToUtc."]
            });

        var records = await sales.GetBetweenAsync(
            request.FromUtc?.UtcDateTime,
            request.ToUtc?.UtcDateTime,
            cancellationToken);
        if (!string.IsNullOrWhiteSpace(request.PaymentMethod))
        {
            if (request.PaymentMethod is not ("Efectivo" or "Yape"))
                throw new ValidationException(new Dictionary<string, string[]> { ["paymentMethod"] = ["El método debe ser Efectivo o Yape."] });
            records = records.Where(sale => sale.PaymentMethod == request.PaymentMethod).ToArray();
        }
        return records.Select(SaleMapping.ToDto).ToArray();
    }
}

public sealed class GetSaleByIdHandler(ISaleRepository sales)
    : IRequestHandler<GetSaleByIdQuery, SaleDto>
{
    public async Task<SaleDto> Handle(GetSaleByIdQuery request, CancellationToken cancellationToken)
    {
        var sale = await sales.GetByIdWithOrderAsync(request.Id, cancellationToken)
            ?? throw new NotFoundException($"Sale {request.Id} was not found.");
        return SaleMapping.ToDto(sale);
    }
}

internal static class SaleMapping
{
    public static SaleDto ToDto(Sale sale) => new(
        sale.Id,
        sale.OrderId,
        sale.SoldAt,
        sale.TotalAmount,
        sale.GrossProfit,
        sale.Order.OrderDetails.All(detail => detail.UnitCost.HasValue)
            ? sale.Order.OrderDetails.Sum(detail => detail.UnitCost!.Value * detail.Quantity)
            : null,
        sale.Order.Table?.TableNumber,
        sale.Order.Waiter.FullName,
        sale.Order.OrderDetails.Select(detail => new SaleDetailDto(
            detail.Id,
            detail.DishId,
            detail.CustomDescription ?? detail.Dish?.Name ?? "Misceláneo",
            detail.Quantity,
            detail.UnitPrice,
            detail.UnitCost,
            detail.Subtotal ?? detail.UnitPrice * detail.Quantity,
            detail.Observations,
            detail.DishId is null)).ToArray(), sale.PaymentMethod, sale.ReceivedAmount, sale.ChangeAmount, sale.PaymentReference);
}

internal static class PaymentValidation
{
    public static (decimal Received, decimal Change, string? Reference) Validate(CompleteOrderCommand request, decimal total)
    {
        var reference = request.PaymentReference?.Trim();
        if (reference?.Length > 100)
            throw new ValidationException(new Dictionary<string, string[]> { ["paymentReference"] = ["La referencia admite hasta 100 caracteres."] });
        if (string.IsNullOrEmpty(reference)) reference = null;
        if (request.PaymentMethod == "Efectivo")
        {
            var received = request.ReceivedAmount;
            if (received is null || received <= 0 || decimal.Round(received.Value, 2) != received.Value || received < total)
                throw new ValidationException(new Dictionary<string, string[]> { ["receivedAmount"] = ["El efectivo recibido debe cubrir el total y tener hasta dos decimales."] });
            if (request.YapeConfirmed is not null || reference is not null)
                throw new ValidationException(new Dictionary<string, string[]> { ["paymentMethod"] = ["Los datos de Yape no aplican a un pago en efectivo."] });
            return (received.Value, received.Value - total, null);
        }
        if (request.PaymentMethod == "Yape")
        {
            if (request.YapeConfirmed != true)
                throw new ValidationException(new Dictionary<string, string[]> { ["yapeConfirmed"] = ["Confirma manualmente que recibiste el pago por Yape."] });
            if (request.ReceivedAmount is not null && request.ReceivedAmount != total)
                throw new ValidationException(new Dictionary<string, string[]> { ["receivedAmount"] = ["El importe de Yape debe ser exactamente el total del pedido."] });
            return (total, 0m, reference);
        }
        throw new ValidationException(new Dictionary<string, string[]> { ["paymentMethod"] = ["El método de pago debe ser Efectivo o Yape."] });
    }
}
