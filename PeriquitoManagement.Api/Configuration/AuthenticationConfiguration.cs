using System.Security.Claims;
using System.Text;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.IdentityModel.Tokens;
using PeriquitoManagement.Infrastructure.Services;
using PeriquitoManagement.Domain.Interfaces;

namespace PeriquitoManagement.Api.Configuration;

public static class AuthenticationConfiguration
{
    private const string SessionValidationUnavailableKey = "SessionValidationUnavailable";

    public static IServiceCollection AddAuthenticationConfiguration(
        this IServiceCollection services,
        IConfiguration configuration)
    {
        services.AddOptions<JwtOptions>()
            .Bind(configuration.GetSection(JwtOptions.SectionName))
            .Validate(options => Encoding.UTF8.GetByteCount(options.Key) >= 32,
                "Jwt:Key must contain at least 32 UTF-8 bytes.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Issuer), "Jwt:Issuer is required.")
            .Validate(options => !string.IsNullOrWhiteSpace(options.Audience), "Jwt:Audience is required.")
            .Validate(options => options.ExpirationMinutes is >= 5 and <= 60,
                "Jwt:ExpirationMinutes must be between 5 and 60.")
            .ValidateOnStart();
        services.AddOptions<AuthSessionOptions>()
            .Bind(configuration.GetSection(AuthSessionOptions.SectionName))
            .Validate(options => options.LifetimeHours is >= 1 and <= 24,
                "AuthSession:LifetimeHours must be between 1 and 24.")
            .Validate(options => options.CookieSameSite is "Lax" or "Strict" or "None",
                "AuthSession:CookieSameSite must be Lax, Strict or None.")
            .ValidateOnStart();
        services.Configure<BootstrapUserOptions>(
            configuration.GetSection(BootstrapUserOptions.SectionName));

        services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme)
            .AddJwtBearer(options =>
            {
                options.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = configuration[$"{JwtOptions.SectionName}:Issuer"],
                    ValidateAudience = true,
                    ValidAudience = configuration[$"{JwtOptions.SectionName}:Audience"],
                    ValidateIssuerSigningKey = true,
                    IssuerSigningKey = new SymmetricSecurityKey(Encoding.UTF8.GetBytes(
                        configuration[$"{JwtOptions.SectionName}:Key"] ?? string.Empty)),
                    ValidateLifetime = true,
                    ClockSkew = TimeSpan.FromSeconds(30),
                    RoleClaimType = ClaimTypes.Role,
                    NameClaimType = ClaimTypes.Name,
                    ValidAlgorithms = [SecurityAlgorithms.HmacSha256]
                };
                options.Events = new JwtBearerEvents
                {
                    OnTokenValidated = async context =>
                    {
                        var principal = context.Principal;
                        if (!Guid.TryParseExact(principal?.FindFirst("auth_session_id")?.Value, "N", out var sessionId)
                            || !long.TryParse(principal?.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var userId)
                            || string.IsNullOrWhiteSpace(principal?.FindFirst(ClaimTypes.Role)?.Value))
                        {
                            context.Fail("The authentication session is invalid.");
                            return;
                        }

                        try
                        {
                            var sessions = context.HttpContext.RequestServices.GetRequiredService<IUserSessionRepository>();
                            var valid = await sessions.IsActiveAsync(sessionId, userId,
                                principal!.FindFirst(ClaimTypes.Role)!.Value, context.HttpContext.RequestAborted);
                            if (!valid) context.Fail("The authentication session is no longer active.");
                        }
                        catch
                        {
                            context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                            context.HttpContext.Items[SessionValidationUnavailableKey] = true;
                            context.Fail("Authentication session validation is temporarily unavailable.");
                        }
                    },
                    OnChallenge = async context =>
                    {
                        if (!context.HttpContext.Items.ContainsKey(SessionValidationUnavailableKey)) return;
                        context.HandleResponse();
                        context.Response.StatusCode = StatusCodes.Status503ServiceUnavailable;
                        context.Response.ContentType = "application/problem+json";
                        await context.Response.WriteAsJsonAsync(new ProblemDetails
                        {
                            Status = StatusCodes.Status503ServiceUnavailable,
                            Title = "Session validation is temporarily unavailable.",
                            Detail = "The session could not be verified. Retry when the server is available."
                        }, context.HttpContext.RequestAborted);
                    }
                };
            });

        services.AddAuthorization(options =>
        {
            options.FallbackPolicy = new AuthorizationPolicyBuilder()
                .RequireAuthenticatedUser()
                .Build();
        });

        return services;
    }

    public static WebApplication UseAuthenticationConfiguration(this WebApplication app)
    {
        app.UseAuthentication();
        app.UseAuthorization();
        return app;
    }
}
