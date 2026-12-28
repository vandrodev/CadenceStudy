using Microsoft.AspNetCore.Antiforgery;
using Microsoft.AspNetCore.Mvc;

namespace CadenceStudy.Api.Infrastructure.Security;

/// <summary>
/// Enforces antiforgery double-submit token and Origin/Referer verification on mutating API calls.
/// </summary>
public sealed class CsrfValidationMiddleware(RequestDelegate next, IConfiguration configuration)
{
    private readonly HashSet<string> _allowedOrigins = (configuration
            .GetSection("Cors:AllowedOrigins")
            .Get<string[]>() ?? [])
        .Select(o => o.TrimEnd('/'))
        .ToHashSet(StringComparer.OrdinalIgnoreCase);

    public async Task InvokeAsync(HttpContext context, IAntiforgery antiforgery)
    {
        if (!IsProtectedMutation(context.Request))
        {
            await next(context);
            return;
        }

        if (!IsTrustedOrigin(context.Request))
        {
            await ProblemDetailsWriter.WriteAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Invalid request origin",
                "The request origin is not allowed for state-changing operations.",
                code: "invalid_origin");
            return;
        }

        try
        {
            await antiforgery.ValidateRequestAsync(context);
        }
        catch (AntiforgeryValidationException)
        {
            await ProblemDetailsWriter.WriteAsync(
                context,
                StatusCodes.Status403Forbidden,
                "CSRF validation failed",
                "A valid antiforgery token is required for this request.",
                code: "csrf_invalid");
            return;
        }

        await next(context);
    }

    private static bool IsProtectedMutation(HttpRequest request) =>
        request.Path.StartsWithSegments("/api") &&
        (HttpMethods.IsPost(request.Method) ||
         HttpMethods.IsPut(request.Method) ||
         HttpMethods.IsPatch(request.Method) ||
         HttpMethods.IsDelete(request.Method));

    private bool IsTrustedOrigin(HttpRequest request)
    {
        var origin = request.Headers.Origin.ToString();
        if (string.IsNullOrWhiteSpace(origin))
        {
            var referer = request.Headers.Referer.ToString();
            if (string.IsNullOrWhiteSpace(referer))
            {
                return true;
            }

            if (!Uri.TryCreate(referer, UriKind.Absolute, out var refererUri))
            {
                return false;
            }

            origin = $"{refererUri.Scheme}://{refererUri.Authority}";
        }

        var normalizedOrigin = origin.TrimEnd('/');
        var selfOrigin = $"{request.Scheme}://{request.Host}".TrimEnd('/');

        return string.Equals(normalizedOrigin, selfOrigin, StringComparison.OrdinalIgnoreCase) ||
               _allowedOrigins.Contains(normalizedOrigin);
    }
}
