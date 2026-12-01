namespace PeriquitoManagement.Domain.Entities;

public sealed class CashSession
{
    public long Id { get; set; }
    public DateTime OpenedAt { get; set; }
    public long OpenedByUserId { get; set; }
    public User OpenedByUser { get; set; } = null!;
    public decimal OpeningCash { get; set; }
    public string? OpeningNotes { get; set; }
    public DateTime? ClosedAt { get; set; }
    public long? ClosedByUserId { get; set; }
    public User? ClosedByUser { get; set; }
    public decimal? CashSales { get; set; }
    public decimal? YapeSales { get; set; }
    public decimal? TotalSales { get; set; }
    public long? SalesCount { get; set; }
    public decimal? CashInflows { get; set; }
    public decimal? CashWithdrawals { get; set; }
    public decimal? ExpectedCash { get; set; }
    public decimal? CountedCash { get; set; }
    public decimal? VerifiedYape { get; set; }
    public decimal? CashDifference { get; set; }
    public decimal? YapeDifference { get; set; }
    public string? ClosingNotes { get; set; }
    public string? DifferenceReason { get; set; }
    public ICollection<CashMovement> Movements { get; set; } = new List<CashMovement>();
    public ICollection<Sale> Sales { get; set; } = new List<Sale>();
}
