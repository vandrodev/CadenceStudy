using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Auth.Logout;

public static class LogoutEndpoint
{
    public static IEndpointRouteBuilder MapLogout(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/auth/logout", async (
            HttpContext httpContext,
            CurrentUserAccessor currentUserAccessor,
            AppDbContext dbContext,
            CancellationToken cancellationToken) =>
        {
            var validatedUser = currentUserAccessor.GetRequiredUser();

            await dbContext.Users
                .Where(u => u.Id == validatedUser.Id)
                .ExecuteUpdateAsync(
                    setters => setters.SetProperty(u => u.SessionVersion, u => u.SessionVersion + 1),
                    cancellationToken);

            await httpContext.SignOutAsync(AuthConstants.CookieScheme);
            return Results.NoContent();
        })
        .RequireAuthorization()
        .WithName("Logout")
        .WithTags("Auth")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        return app;
    }
}
