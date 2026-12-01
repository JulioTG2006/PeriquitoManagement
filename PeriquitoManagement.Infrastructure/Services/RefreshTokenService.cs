using System.Security.Cryptography;
using System.Text;
using Microsoft.Extensions.Options;
using PeriquitoManagement.Application.Interfaces;

namespace PeriquitoManagement.Infrastructure.Services;

public sealed class RefreshTokenService(IOptions<AuthSessionOptions> options) : IRefreshTokenService
{
    private readonly AuthSessionOptions _options = options.Value;

    public string Create(Guid sessionId)
    {
        var bytes = RandomNumberGenerator.GetBytes(48);
        var secret = Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        return $"{sessionId:N}.{secret}";
    }

    public bool Matches(string token, Guid sessionId, string tokenHash)
    {
        if (!TryGetSessionId(token, out var tokenSessionId) || tokenSessionId != sessionId) return false;
        var actual = Convert.FromHexString(Hash(token));
        var expected = Convert.FromHexString(tokenHash);
        return CryptographicOperations.FixedTimeEquals(actual, expected);
    }

    public string Hash(string token) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token)));

    public DateTime GetSessionExpiry(DateTime createdAtUtc) => createdAtUtc.AddHours(_options.LifetimeHours);

    public static bool TryGetSessionId(string? token, out Guid sessionId)
    {
        sessionId = Guid.Empty;
        if (string.IsNullOrWhiteSpace(token)) return false;
        var separator = token.IndexOf('.');
        return separator == 32 && Guid.TryParseExact(token[..separator], "N", out sessionId)
            && token.Length > separator + 1;
    }
}
