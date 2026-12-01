namespace PeriquitoManagement.Domain.Entities;

public sealed class CashMovement
{
    public long Id { get; set; }
    public long CashSessionId { get; set; }
    public string MovementType { get; set; } = null!;
    public decimal Amount { get; set; }
    public string Reason { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public long CreatedByUserId { get; set; }
    public User CreatedByUser { get; set; } = null!;
    public CashSession CashSession { get; set; } = null!;
}
