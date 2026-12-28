using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Infrastructure.Auth;

/// <summary>
/// Validates persisted User state on every authenticated API request in the exact spec order:
/// 1. User not found -> clear cookie + 401
/// 2. SessionVersion mismatch -> clear cookie + 401
/// 3. IsBlocked == true -> 403 (code: account_blocked), except POST /api/auth/logout and DELETE /api/account
/// 4. On /api/admin/** -> require Role == Admin (403 otherwise)
/// </summary>
public sealed class SessionStateValidationMiddleware(
    RequestDelegate next,
    TimeProvider timeProvider,
    Microsoft.Extensions.Options.IOptions<AuthOptions> authOptions)
{
    public async Task InvokeAsync(HttpContext context, AppDbContext dbContext)
    {
        if (!context.Request.Path.StartsWithSegments("/api") ||
            context.User.Identity?.IsAuthenticated != true)
        {
            await next(context);
            return;
        }

        var userIdClaim = context.User.FindFirst(AuthConstants.UserIdClaim)?.Value;
        var sessionVersionClaim = context.User.FindFirst(AuthConstants.SessionVersionClaim)?.Value;
        var issuedAtClaim = context.User.FindFirst(AuthConstants.IssuedAtUnixClaim)?.Value;

        if (!Guid.TryParse(userIdClaim, out var userId) ||
            !int.TryParse(sessionVersionClaim, out var cookieSessionVersion))
        {
            await SignOutAndWriteUnauthorizedAsync(context);
            return;
        }

        if (long.TryParse(issuedAtClaim, out var issuedAtUnix))
        {
            var issuedAt = DateTimeOffset.FromUnixTimeSeconds(issuedAtUnix);
            var maxDays = Math.Max(1, authOptions.Value.Session.AbsoluteExpirationDays);
            if (timeProvider.GetUtcNow() - issuedAt > TimeSpan.FromDays(maxDays))
            {
                await SignOutAndWriteUnauthorizedAsync(context);
                return;
            }
        }

        var user = await dbContext.Users
            .AsNoTracking()
            .SingleOrDefaultAsync(u => u.Id == userId, context.RequestAborted);

        if (user is null || user.SessionVersion != cookieSessionVersion)
        {
            await SignOutAndWriteUnauthorizedAsync(context);
            return;
        }

        context.Items[AuthConstants.ValidatedUserItemKey] = user;

        if (user.IsBlocked && !IsPermittedForBlockedUser(context.Request))
        {
            await CadenceStudy.Api.Infrastructure.Security.ProblemDetailsWriter.WriteAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Account blocked",
                "Your account has been blocked. You may sign out or delete your account and data.",
                code: AuthErrorCodes.AccountBlocked);
            return;
        }

        if (context.Request.Path.StartsWithSegments("/api/admin") && user.Role != UserRole.Admin)
        {
            await CadenceStudy.Api.Infrastructure.Security.ProblemDetailsWriter.WriteAsync(
                context,
                StatusCodes.Status403Forbidden,
                "Forbidden",
                "Administrator access is required.",
                code: "admin_required");
            return;
        }

        await next(context);
    }

    private static bool IsPermittedForBlockedUser(HttpRequest request) =>
        (HttpMethods.IsPost(request.Method) &&
         request.Path.Equals("/api/auth/logout", StringComparison.OrdinalIgnoreCase)) ||
        (HttpMethods.IsDelete(request.Method) &&
         request.Path.Equals("/api/account", StringComparison.OrdinalIgnoreCase));

    private static async Task SignOutAndWriteUnauthorizedAsync(HttpContext context)
    {
        await context.SignOutAsync(AuthConstants.CookieScheme);
        await CadenceStudy.Api.Infrastructure.Security.ProblemDetailsWriter.WriteAsync(
            context,
            StatusCodes.Status401Unauthorized,
            "Unauthorized",
            "Your session is invalid or has expired.");
    }
}
