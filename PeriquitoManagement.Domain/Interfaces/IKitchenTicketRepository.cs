using PeriquitoManagement.Domain.Entities;

namespace PeriquitoManagement.Domain.Interfaces;

public interface IKitchenTicketRepository
{
    Task<IReadOnlyList<KitchenTicket>> GetByOrderAsync(long orderId, CancellationToken cancellationToken = default);
    Task<KitchenTicket?> GetByIdempotencyKeyAsync(Guid key, CancellationToken cancellationToken = default);
    Task AddAsync(KitchenTicket ticket, CancellationToken cancellationToken = default);
}
