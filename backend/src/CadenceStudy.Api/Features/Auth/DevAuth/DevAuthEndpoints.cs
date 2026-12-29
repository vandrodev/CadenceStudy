using System.Net;
using System.Security.Claims;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Api.Features.Auth.DevAuth;

public sealed record AuthConfigResponse(bool GoogleConfigured, bool DevLoginEnabled);

public static class DevAuthEndpoints
{
    public static bool IsLoopbackAddress(IPAddress? remoteIp)
    {
        if (remoteIp is null)
        {
            return false;
        }

        if (remoteIp.IsIPv4MappedToIPv6)
        {
            remoteIp = remoteIp.MapToIPv4();
        }

        return IPAddress.IsLoopback(remoteIp);
    }

    public static bool IsDevLoginEnabledForRequest(
        bool isDevelopment,
        bool devLoginConfigured,
        IPAddress? remoteIp) =>
        isDevelopment && devLoginConfigured && IsLoopbackAddress(remoteIp);

    public static IEndpointRouteBuilder MapAuthConfig(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/config", (
            HttpContext httpContext,
            IHostEnvironment environment,
            IOptions<AuthOptions> authOptions) =>
        {
            var googleConfigured =
                !string.IsNullOrWhiteSpace(authOptions.Value.Google.ClientId) &&
                !string.IsNullOrWhiteSpace(authOptions.Value.Google.ClientSecret);

            var devLoginEnabled = IsDevLoginEnabledForRequest(
                environment.IsDevelopment(),
                authOptions.Value.DevLoginEnabled,
                httpContext.Connection.RemoteIpAddress);

            return Results.Ok(new AuthConfigResponse(googleConfigured, devLoginEnabled));
        })
        .AllowAnonymous()
        .WithName("GetAuthConfig")
        .WithTags("Auth")
        .Produces<AuthConfigResponse>(StatusCodes.Status200OK);

        return app;
    }

    /// <summary>
    /// Development-only local login endpoint that provisions/signs in as the seeded Dev Admin
    /// with sample data so local developers can test all screens without Google OAuth.
    /// Requires all three locks: Development environment, Auth:DevLoginEnabled=true, and loopback remote IP.
    /// </summary>
    public static IEndpointRouteBuilder MapDevLogin(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/dev-login", async (
            string? returnUrl,
            HttpContext httpContext,
            IHostEnvironment environment,
            IOptions<AuthOptions> authOptions,
            AppDbContext dbContext,
            TimeProvider timeProvider) =>
        {
            if (!IsDevLoginEnabledForRequest(
                    environment.IsDevelopment(),
                    authOptions.Value.DevLoginEnabled,
                    httpContext.Connection.RemoteIpAddress))
            {
                await ProblemDetailsWriter.WriteAsync(
                    httpContext,
                    StatusCodes.Status403Forbidden,
                    "Forbidden",
                    "Development login is disabled for this environment, configuration, or remote address.",
                    code: "dev_login_forbidden");
                return Results.Empty;
            }

            var admin = await DevelopmentDataSeeder.EnsureDevAdminAndSeedAsync(
                dbContext,
                timeProvider,
                httpContext.RequestAborted);

            var issuedAtUnix = timeProvider.GetUtcNow().ToUnixTimeSeconds().ToString();
            var claims = new[]
            {
                new Claim(AuthConstants.UserIdClaim, admin.Id.ToString()),
                new Claim(AuthConstants.SessionVersionClaim, admin.SessionVersion.ToString()),
                new Claim(AuthConstants.RoleClaim, admin.Role.ToString()),
                new Claim(AuthConstants.IssuedAtUnixClaim, issuedAtUnix)
            };

            var identity = new ClaimsIdentity(claims, AuthConstants.CookieScheme);
            var principal = new ClaimsPrincipal(identity);
            var properties = new AuthenticationProperties
            {
                IsPersistent = true
            };

            await httpContext.SignInAsync(AuthConstants.CookieScheme, principal, properties);
            return Results.Redirect(ReturnUrlValidator.Sanitize(returnUrl));
        })
        .AllowAnonymous()
        .WithName("DevLogin")
        .WithTags("Auth")
        .Produces(StatusCodes.Status302Found)
        .Produces(StatusCodes.Status403Forbidden);

        return app;
    }
}
