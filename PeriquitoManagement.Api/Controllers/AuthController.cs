using System.IdentityModel.Tokens.Jwt;
using System.Security.Claims;
using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;
using PeriquitoManagement.Application.DTOs;
using PeriquitoManagement.Application.Exceptions;
using PeriquitoManagement.Application.UseCases.Auth;
using PeriquitoManagement.Infrastructure.Services;

namespace PeriquitoManagement.Api.Controllers;

[ApiController]
[Route("api/auth")]
public sealed class AuthController(
    ISender sender,
    IConfiguration configuration,
    IHostEnvironment environment,
    IOptions<AuthSessionOptions> sessionOptions) : ControllerBase
{
    private const string RefreshCookieName = "periquito_refresh";

    [AllowAnonymous]
    [HttpPost("login")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> Login(
        [FromBody] LoginRequest request,
        CancellationToken cancellationToken)
    {
        var issue = await sender.Send(new LoginCommand(request.Username, request.Password), cancellationToken);
        SetRefreshCookie(issue.RefreshToken, issue.SessionExpiresAtUtc);
        Response.Headers.CacheControl = "no-store";
        return Ok(issue.Token);
    }

    [AllowAnonymous]
    [HttpPost("refresh")]
    [ProducesResponseType<TokenResponse>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status401Unauthorized)]
    public async Task<ActionResult<TokenResponse>> Refresh(CancellationToken cancellationToken)
    {
        if (!HasTrustedOrigin()) return Forbid();
        var refreshToken = Request.Cookies[RefreshCookieName];
        try
        {
            var issue = await sender.Send(new RefreshSessionCommand(refreshToken), cancellationToken);
            SetRefreshCookie(issue.RefreshToken, issue.SessionExpiresAtUtc);
            Response.Headers.CacheControl = "no-store";
            return Ok(issue.Token);
        }
        catch (UnauthorizedException)
        {
            ClearRefreshCookie();
            throw;
        }
    }

    [AllowAnonymous]
    [HttpPost("logout")]
    public async Task<IActionResult> Logout(CancellationToken cancellationToken)
    {
        if (!HasTrustedOrigin()) return Forbid();
        await sender.Send(new LogoutSessionCommand(Request.Cookies[RefreshCookieName]), cancellationToken);
        ClearRefreshCookie();
        return NoContent();
    }

    [Authorize]
    [HttpGet("me")]
    [ProducesResponseType<CurrentUserDto>(StatusCodes.Status200OK)]
    public ActionResult<CurrentUserDto> Me()
    {
        var id = User.FindFirstValue(ClaimTypes.NameIdentifier)
            ?? User.FindFirstValue(JwtRegisteredClaimNames.Sub);
        var username = User.Identity?.Name;
        var role = User.FindFirstValue(ClaimTypes.Role);
        if (!long.TryParse(id, out var userId) || username is null || role is null)
            return Unauthorized();

        return Ok(new CurrentUserDto(userId, username, role));
    }

    private void SetRefreshCookie(string token, DateTime expiresAtUtc)
    {
        var sameSite = Enum.Parse<SameSiteMode>(sessionOptions.Value.CookieSameSite, ignoreCase: true);
        var secure = environment.IsProduction() || Request.IsHttps;
        if (sameSite == SameSiteMode.None && !secure)
            throw new InvalidOperationException("A SameSite=None refresh cookie must use HTTPS.");

        Response.Cookies.Append(RefreshCookieName, token, new CookieOptions
        {
            HttpOnly = true,
            Secure = secure,
            SameSite = sameSite,
            Path = "/api/auth",
            Expires = new DateTimeOffset(DateTime.SpecifyKind(expiresAtUtc, DateTimeKind.Utc)),
            IsEssential = true
        });
    }

    private void ClearRefreshCookie() => Response.Cookies.Delete(RefreshCookieName, new CookieOptions
    {
        HttpOnly = true,
        Secure = environment.IsProduction() || Request.IsHttps,
        SameSite = Enum.Parse<SameSiteMode>(sessionOptions.Value.CookieSameSite, ignoreCase: true),
        Path = "/api/auth",
        IsEssential = true
    });

    private bool HasTrustedOrigin()
    {
        var origin = Request.Headers.Origin.ToString().TrimEnd('/');
        if (!Uri.TryCreate(origin, UriKind.Absolute, out var uri)) return false;

        var configuredOrigins = configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [];
        if (configuredOrigins.Any(allowed => string.Equals(allowed.TrimEnd('/'), origin, StringComparison.OrdinalIgnoreCase)))
            return true;

        return environment.IsDevelopment() && uri.Scheme == Uri.UriSchemeHttp
            && (uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase)
                || uri.Host.Equals("127.0.0.1", StringComparison.OrdinalIgnoreCase));
    }
}
