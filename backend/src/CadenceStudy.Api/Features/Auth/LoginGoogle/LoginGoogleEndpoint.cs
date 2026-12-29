using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Api.Features.Auth.LoginGoogle;

public static class LoginGoogleEndpoint
{
    public static IEndpointRouteBuilder MapLoginGoogle(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/auth/login/google", (
            string? returnUrl,
            HttpRequest request,
            IOptions<AuthOptions> authOptions) =>
        {
            if (string.IsNullOrWhiteSpace(authOptions.Value.Google.ClientId) ||
                string.IsNullOrWhiteSpace(authOptions.Value.Google.ClientSecret))
            {
                var accept = request.Headers.Accept.ToString();
                if (accept.Contains("text/html", StringComparison.OrdinalIgnoreCase))
                {
                    return Results.Redirect("/login?error=google_not_configured");
                }

                return Results.Problem(
                    statusCode: StatusCodes.Status503ServiceUnavailable,
                    title: "Google sign-in is not configured",
                    detail: "Server-side Google OIDC credentials are missing.");
            }

            var safeReturnUrl = ReturnUrlValidator.Sanitize(returnUrl);
            var properties = new AuthenticationProperties
            {
                RedirectUri = safeReturnUrl
            };

            return Results.Challenge(properties, [AuthConstants.GoogleOidcScheme]);
        })
        .AllowAnonymous()
        .WithName("LoginGoogle")
        .WithTags("Auth")
        .Produces(StatusCodes.Status302Found)
        .Produces<ProblemDetails>(StatusCodes.Status503ServiceUnavailable);

        return app;
    }
}
