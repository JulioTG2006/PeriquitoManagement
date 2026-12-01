namespace PeriquitoManagement.Application.Interfaces;

public interface IRefreshTokenService
{
    string Create(Guid sessionId);
    bool Matches(string token, Guid sessionId, string tokenHash);
    string Hash(string token);
    DateTime GetSessionExpiry(DateTime createdAtUtc);
}
