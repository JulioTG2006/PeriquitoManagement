namespace PeriquitoManagement.Domain.Entities;

public class KitchenTicket
{
    public long Id { get; set; }
    public long OrderId { get; set; }
    public int SequenceNumber { get; set; }
    public string Type { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public long CreatedByUserId { get; set; }
    public Guid IdempotencyKey { get; set; }
    public string? Reason { get; set; }
    public virtual Order Order { get; set; } = null!;
    public virtual User CreatedByUser { get; set; } = null!;
    public virtual ICollection<KitchenTicketLine> Lines { get; set; } = new List<KitchenTicketLine>();
}
