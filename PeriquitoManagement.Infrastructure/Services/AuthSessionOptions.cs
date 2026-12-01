namespace PeriquitoManagement.Infrastructure.Services;

public sealed class AuthSessionOptions
{
    public const string SectionName = "AuthSession";
    public int LifetimeHours { get; set; } = 24;
    public string CookieSameSite { get; set; } = "Lax";
}
