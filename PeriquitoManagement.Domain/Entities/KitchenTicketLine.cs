namespace PeriquitoManagement.Domain.Entities;

public class KitchenTicketLine
{
    public long Id { get; set; }
    public long KitchenTicketId { get; set; }
    public long SourceOrderDetailId { get; set; }
    public string Action { get; set; } = null!;
    public string ItemName { get; set; } = null!;
    public int Quantity { get; set; }
    public int? PreviousQuantity { get; set; }
    public string? Observations { get; set; }
    public string? PreviousObservations { get; set; }
    public long? ReferenceTicketId { get; set; }
    public virtual KitchenTicket KitchenTicket { get; set; } = null!;
    public virtual KitchenTicket? ReferenceTicket { get; set; }
}
