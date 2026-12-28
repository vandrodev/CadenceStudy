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
    public static IEndpointRouteBuilder MapAuthConfig(this IEndpointRouteBuilder app, bool isDevelopment)
    {
        app.MapGet("/api/auth/config", (IOptions<AuthOptions> authOptions) =>
        {
            var googleConfigured =
                !string.IsNullOrWhiteSpace(authOptions.Value.Google.ClientId) &&
                !string.IsNullOrWhiteSpace(authOptions.Value.Google.ClientSecret);

            return Results.Ok(new AuthConfigResponse(googleConfigured, isDevelopment));
        })
        .AllowAnonymous()
        .WithName("GetAuthConfig")
        .WithTags("Auth")
        .Produces<AuthConfigResponse>(StatusCodes.Status200OK);

        return app;
    }

    /// <summary>
    /// Development-only local login endpoint that provisions/signs in as the seeded Dev Admin
    /// with fake sample data so local developers can test all screens without Google OAuth.
    /// Never mapped outside Development.
    /// </summary>
    public static IEndpointRouteBuilder MapDevLogin(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/dev-login", async (
            string? returnUrl,
            HttpContext httpContext,
            AppDbContext dbContext,
            TimeProvider timeProvider) =>
        {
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
        .Produces(StatusCodes.Status302Found);

        return app;
    }
}
