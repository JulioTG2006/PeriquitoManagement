using MediatR;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Domain.Constants;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Application.UseCases.KitchenTickets;

public sealed record GetKitchenTicketsQuery(long OrderId) : IRequest<IReadOnlyList<KitchenTicketDto>>;
public sealed record CreateKitchenTicketCommand(long OrderId, long UserId, Guid IdempotencyKey, string? Reason)
    : IRequest<KitchenTicketDto>;

public sealed class GetKitchenTicketsHandler(
    IOrderRepository orders,
    IKitchenTicketRepository tickets)
    : IRequestHandler<GetKitchenTicketsQuery, IReadOnlyList<KitchenTicketDto>>
{
    public async Task<IReadOnlyList<KitchenTicketDto>> Handle(GetKitchenTicketsQuery request, CancellationToken cancellationToken)
    {
        var order = await orders.GetByIdWithDetailsAsync(request.OrderId, cancellationToken)
            ?? throw new NotFoundException($"Order {request.OrderId} was not found.");
        var records = await tickets.GetByOrderAsync(order.Id, cancellationToken);
        return records.Select(record => KitchenTicketMapping.ToDto(record, order)).ToArray();
    }
}

public sealed class CreateKitchenTicketHandler(
    IOrderRepository orders,
    IKitchenTicketRepository tickets,
    IUnitOfWork unitOfWork)
    : IRequestHandler<CreateKitchenTicketCommand, KitchenTicketDto>
{
    public async Task<KitchenTicketDto> Handle(CreateKitchenTicketCommand request, CancellationToken cancellationToken)
    {
        if (request.IdempotencyKey == Guid.Empty)
            throw new ValidationException(new Dictionary<string, string[]> { ["idempotencyKey"] = ["Se requiere una clave de solicitud válida."] });
        if (request.UserId <= 0)
            throw new ValidationException(new Dictionary<string, string[]> { ["userId"] = ["El usuario autenticado no es válido."] });
        var reason = NormalizeReason(request.Reason);

        await unitOfWork.BeginTransactionAsync(cancellationToken);
        try
        {
            var order = await orders.GetByIdForUpdateAsync(request.OrderId, cancellationToken)
                ?? throw new NotFoundException($"Order {request.OrderId} was not found.");

            var priorRequest = await tickets.GetByIdempotencyKeyAsync(request.IdempotencyKey, cancellationToken);
            if (priorRequest is not null)
            {
                if (priorRequest.OrderId != order.Id)
                    throw new ConflictException("La clave de idempotencia ya pertenece a otra comanda.");
                await unitOfWork.CommitTransactionAsync(cancellationToken);
                return KitchenTicketMapping.ToDto(priorRequest, order) with { IsReplay = true };
            }
            if (!OrderStatuses.Active.Contains(order.Status))
                throw new ConflictException("Solo se pueden enviar comandas de pedidos activos.");

            var history = await tickets.GetByOrderAsync(order.Id, cancellationToken);
            var changes = KitchenTicketDiff.Build(order, history);
            if (changes.Count == 0)
                throw new ConflictException("No hay platos pendientes ni cambios por enviar a cocina.");

            var ticket = new KitchenTicket
            {
                OrderId = order.Id,
                SequenceNumber = history.Count == 0 ? 1 : history.Max(item => item.SequenceNumber) + 1,
                Type = history.Count == 0 ? "Inicial" : changes.All(line => line.Action == "Preparar") ? "Adicional" : "Correccion",
                CreatedAt = DateTime.UtcNow,
                CreatedByUserId = request.UserId,
                IdempotencyKey = request.IdempotencyKey,
                Reason = reason,
                Lines = changes
            };
            await tickets.AddAsync(ticket, cancellationToken);
            await unitOfWork.SaveChangesAsync(cancellationToken);
            var saved = await tickets.GetByIdempotencyKeyAsync(ticket.IdempotencyKey, cancellationToken) ?? ticket;
            await unitOfWork.CommitTransactionAsync(cancellationToken);
            return KitchenTicketMapping.ToDto(saved, order);
        }
        catch
        {
            await unitOfWork.RollbackTransactionAsync(CancellationToken.None);
            throw;
        }
    }

    private static string? NormalizeReason(string? reason)
    {
        var value = reason?.Trim();
        if (value?.Length > 250)
            throw new ValidationException(new Dictionary<string, string[]> { ["reason"] = ["El motivo admite hasta 250 caracteres."] });
        return string.IsNullOrWhiteSpace(value) ? null : value;
    }
}

internal static class KitchenTicketDiff
{
    public static List<(KitchenTicket ticket, KitchenTicketLine line)> GetLatestActiveLines(IReadOnlyList<KitchenTicket> history) =>
        history.SelectMany(ticket => ticket.Lines.Select(line => (ticket, line)))
            .GroupBy(pair => pair.line.SourceOrderDetailId)
            .Select(group => group.OrderBy(pair => pair.ticket.SequenceNumber).Last())
            .Where(pair => pair.line.Action != "Anulacion")
            .ToList();

    public static List<KitchenTicketLine> Build(Order order, IReadOnlyList<KitchenTicket> history)
    {
        var latest = history.SelectMany(ticket => ticket.Lines.Select(line => (ticket, line)))
            .GroupBy(pair => pair.line.SourceOrderDetailId)
            .ToDictionary(group => group.Key, group => group.OrderBy(pair => pair.ticket.SequenceNumber).Last());
        var current = order.OrderDetails.ToDictionary(line => line.Id);
        var changes = new List<KitchenTicketLine>();

        foreach (var detail in current.Values.OrderBy(line => line.Id))
        {
            var name = detail.CustomDescription ?? detail.Dish?.Name ?? "Plato";
            if (!latest.TryGetValue(detail.Id, out var prior) || prior.line.Action == "Anulacion")
            {
                changes.Add(new KitchenTicketLine
                {
                    SourceOrderDetailId = detail.Id,
                    Action = "Preparar",
                    ItemName = name,
                    Quantity = detail.Quantity,
                    Observations = detail.Observations
                });
                continue;
            }

            if (prior.line.Quantity != detail.Quantity
                || !string.Equals(prior.line.Observations, detail.Observations, StringComparison.Ordinal))
            {
                changes.Add(new KitchenTicketLine
                {
                    SourceOrderDetailId = detail.Id,
                    Action = "Correccion",
                    ItemName = name,
                    Quantity = detail.Quantity,
                    PreviousQuantity = prior.line.Quantity,
                    Observations = detail.Observations,
                    PreviousObservations = prior.line.Observations,
                    ReferenceTicketId = prior.ticket.Id
                });
            }
        }

        foreach (var (ticket, line) in latest.Values)
        {
            if (line.Action == "Anulacion" || current.ContainsKey(line.SourceOrderDetailId))
                continue;
            changes.Add(new KitchenTicketLine
            {
                SourceOrderDetailId = line.SourceOrderDetailId,
                Action = "Anulacion",
                ItemName = line.ItemName,
                Quantity = 0,
                PreviousQuantity = line.Quantity,
                PreviousObservations = line.Observations,
                ReferenceTicketId = ticket.Id
            });
        }

        return changes;
    }
}

internal static class KitchenTicketMapping
{
    public static KitchenTicketDto ToDto(KitchenTicket ticket, Order order) => new(
        ticket.Id,
        ticket.SequenceNumber,
        order.Id,
        order.Table?.TableNumber,
        order.Waiter?.FullName ?? order.Waiter?.Username ?? string.Empty,
        ticket.CreatedAt,
        ticket.Type,
        ticket.CreatedByUser?.FullName ?? ticket.CreatedByUser?.Username ?? "Usuario",
        ticket.Reason,
        ticket.Lines.OrderBy(line => line.Id).Select(line => new KitchenTicketLineDto(
            line.SourceOrderDetailId,
            line.Action,
            line.ItemName,
            line.Quantity,
            line.PreviousQuantity,
            line.Observations,
            line.PreviousObservations,
            line.ReferenceTicket?.SequenceNumber)).ToArray());
}
