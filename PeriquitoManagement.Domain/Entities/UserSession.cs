namespace PeriquitoManagement.Domain.Entities;

public sealed class UserSession
{
    public Guid Id { get; set; }
    public long UserId { get; set; }
    public string RefreshTokenHash { get; set; } = null!;
    public string RoleName { get; set; } = null!;
    public DateTime CreatedAt { get; set; }
    public DateTime ExpiresAt { get; set; }
    public DateTime? LastRefreshedAt { get; set; }
    public DateTime? RevokedAt { get; set; }
    public User User { get; set; } = null!;
}
