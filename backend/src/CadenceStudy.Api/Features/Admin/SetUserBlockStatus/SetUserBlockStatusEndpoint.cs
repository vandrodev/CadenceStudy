using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Admin.SetUserBlockStatus;

public sealed record BlockUserRequest(string? Reason);

public enum SetUserBlockResultStatus
{
    Success,
    NotFound,
    CannotBlockSelf
}

public sealed record SetUserBlockResult(SetUserBlockResultStatus Status, bool IsBlocked);

public sealed class SetUserBlockStatusHandler(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<SetUserBlockResult> HandleAsync(
        Guid adminUserId,
        Guid targetUserId,
        bool block,
        string? reason,
        CancellationToken cancellationToken)
    {
        if (block && adminUserId == targetUserId)
        {
            return new SetUserBlockResult(SetUserBlockResultStatus.CannotBlockSelf, false);
        }

        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == targetUserId, cancellationToken);
        if (user is null)
        {
            return new SetUserBlockResult(SetUserBlockResultStatus.NotFound, false);
        }

        var now = timeProvider.GetUtcNow();
        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmedReason is not null && trimmedReason.Length > User.MaxBlockedReasonLength)
        {
            trimmedReason = trimmedReason[..User.MaxBlockedReasonLength];
        }

        user.IsBlocked = block;
        user.BlockedAt = block ? now : null;
        user.BlockedReason = block ? trimmedReason : null;

        dbContext.AdminAuditLogs.Add(AdminAuditWriter.Create(
            adminUserId,
            block ? AdminAuditActions.UserBlocked : AdminAuditActions.UserUnblocked,
            "User",
            user.Id.ToString(),
            new { blocked = block, hasReason = trimmedReason is not null },
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return new SetUserBlockResult(SetUserBlockResultStatus.Success, user.IsBlocked);
    }
}

public static class SetUserBlockStatusEndpoint
{
    public static IEndpointRouteBuilder MapSetUserBlockStatus(this IEndpointRouteBuilder app)
    {
        app.MapPost("/api/admin/users/{userId:guid}/block", async (
            Guid userId,
            [FromBody] BlockUserRequest? request,
            CurrentUserAccessor currentUserAccessor,
            SetUserBlockStatusHandler handler,
            CancellationToken cancellationToken) =>
        {
            var admin = currentUserAccessor.GetRequiredUser();
            var result = await handler.HandleAsync(admin.Id, userId, true, request?.Reason, cancellationToken);
            return result.Status switch
            {
                SetUserBlockResultStatus.NotFound => Results.NotFound(),
                SetUserBlockResultStatus.CannotBlockSelf => Results.Problem(
                    statusCode: StatusCodes.Status409Conflict,
                    title: "Cannot block own account",
                    detail: "Administrators cannot block their own account."),
                _ => Results.Ok(new { userId, isBlocked = result.IsBlocked })
            };
        })
        .RequireAuthorization()
        .WithName("AdminBlockUser")
        .WithTags("Admin")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        app.MapPost("/api/admin/users/{userId:guid}/unblock", async (
            Guid userId,
            CurrentUserAccessor currentUserAccessor,
            SetUserBlockStatusHandler handler,
            CancellationToken cancellationToken) =>
        {
            var admin = currentUserAccessor.GetRequiredUser();
            var result = await handler.HandleAsync(admin.Id, userId, false, null, cancellationToken);
            return result.Status == SetUserBlockResultStatus.NotFound
                ? Results.NotFound()
                : Results.Ok(new { userId, isBlocked = result.IsBlocked });
        })
        .RequireAuthorization()
        .WithName("AdminUnblockUser")
        .WithTags("Admin")
        .Produces(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
