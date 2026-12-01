using Microsoft.EntityFrameworkCore;
using PeriquitoManagement.Domain.Entities;
using PeriquitoManagement.Domain.Interfaces;
using PeriquitoManagement.Infrastructure.Persistence;

namespace PeriquitoManagement.Infrastructure.Repositories;

public sealed class KitchenTicketRepository(PeriquitoDbContext context) : IKitchenTicketRepository
{
    public async Task<IReadOnlyList<KitchenTicket>> GetByOrderAsync(long orderId, CancellationToken cancellationToken = default) =>
        await context.KitchenTickets.AsNoTracking()
            .Where(ticket => ticket.OrderId == orderId)
            .Include(ticket => ticket.CreatedByUser)
            .Include(ticket => ticket.Lines)
                .ThenInclude(line => line.ReferenceTicket)
            .OrderBy(ticket => ticket.SequenceNumber)
            .ToListAsync(cancellationToken);

    public Task<KitchenTicket?> GetByIdempotencyKeyAsync(Guid key, CancellationToken cancellationToken = default) =>
        context.KitchenTickets.Include(ticket => ticket.CreatedByUser)
            .Include(ticket => ticket.Lines).ThenInclude(line => line.ReferenceTicket)
            .FirstOrDefaultAsync(ticket => ticket.IdempotencyKey == key, cancellationToken);

    public Task AddAsync(KitchenTicket ticket, CancellationToken cancellationToken = default) =>
        context.KitchenTickets.AddAsync(ticket, cancellationToken).AsTask();
}
