using CadenceStudy.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Antiforgery;

namespace CadenceStudy.Api.Features.Auth.GetCurrentUser;

public sealed record CurrentUserResponse(Guid Id, string DisplayName, string Email, string Role);

public static class GetCurrentUserEndpoint
{
    public static IEndpointRouteBuilder MapGetCurrentUser(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/me", (
            HttpContext httpContext,
            CurrentUserAccessor currentUserAccessor,
            IAntiforgery antiforgery) =>
        {
            var user = currentUserAccessor.GetRequiredUser();

            var tokens = antiforgery.GetAndStoreTokens(httpContext);
            if (!string.IsNullOrEmpty(tokens.RequestToken))
            {
                httpContext.Response.Cookies.Append(
                    AuthConstants.XsrfCookieName,
                    tokens.RequestToken,
                    new CookieOptions
                    {
                        HttpOnly = false,
                        SameSite = SameSiteMode.Lax,
                        Secure = httpContext.Request.IsHttps
                    });
            }

            return Results.Ok(new CurrentUserResponse(
                user.Id,
                user.DisplayName,
                user.Email,
                user.Role.ToString()));
        })
        .RequireAuthorization()
        .WithName("GetCurrentUser")
        .WithTags("Auth")
        .Produces<CurrentUserResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        return app;
    }
}
