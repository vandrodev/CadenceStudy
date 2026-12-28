using CadenceStudy.Api.Infrastructure.Auth;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;

namespace CadenceStudy.Api.Features.Account.DeleteAccount;

public static class DeleteAccountEndpoint
{
    public static IEndpointRouteBuilder MapDeleteAccount(this IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/account", async (
            [FromBody] DeleteAccountRequest? request,
            HttpContext httpContext,
            CurrentUserAccessor currentUserAccessor,
            DeleteAccountHandler handler,
            CancellationToken cancellationToken) =>
        {
            if (request is null || !request.Confirm)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["confirm"] = ["Explicit account deletion confirmation is required."]
                });
            }

            var user = currentUserAccessor.GetRequiredUser();
            var deleted = await handler.HandleAsync(user.Id, cancellationToken);

            await httpContext.SignOutAsync(AuthConstants.CookieScheme);

            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .RequireAuthorization()
        .WithName("DeleteAccount")
        .WithTags("Account")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        return app;
    }
}
