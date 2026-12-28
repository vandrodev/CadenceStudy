using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Admin.SetAiGenerationStatus;

public sealed record SetAiGenerationStatusRequest(bool IsPaused, string? Reason);

public sealed class SetAiGenerationStatusHandler(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<(bool IsPaused, string? Reason)> HandleAsync(
        Guid adminUserId,
        bool isPaused,
        string? reason,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var settings = await dbContext.SystemSettings.SingleAsync(s => s.Id == SystemSettings.SingletonId, cancellationToken);

        var trimmedReason = string.IsNullOrWhiteSpace(reason) ? null : reason.Trim();
        if (trimmedReason is not null && trimmedReason.Length > SystemSettings.MaxAiPauseReasonLength)
        {
            trimmedReason = trimmedReason[..SystemSettings.MaxAiPauseReasonLength];
        }

        settings.IsAiGenerationPaused = isPaused;
        settings.AiPauseReason = isPaused ? trimmedReason : null;
        settings.UpdatedAt = now;
        settings.UpdatedByUserId = adminUserId;

        dbContext.AdminAuditLogs.Add(AdminAuditWriter.Create(
            adminUserId,
            isPaused ? AdminAuditActions.AiGenerationPaused : AdminAuditActions.AiGenerationResumed,
            "SystemSettings",
            SystemSettings.SingletonId.ToString(),
            new { isPaused, hasReason = settings.AiPauseReason is not null },
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return (settings.IsAiGenerationPaused, settings.AiPauseReason);
    }
}

public static class SetAiGenerationStatusEndpoint
{
    public static IEndpointRouteBuilder MapSetAiGenerationStatus(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/admin/ai-status", async (
            [FromBody] SetAiGenerationStatusRequest request,
            CurrentUserAccessor currentUserAccessor,
            SetAiGenerationStatusHandler handler,
            CancellationToken cancellationToken) =>
        {
            var admin = currentUserAccessor.GetRequiredUser();
            var (isPaused, reason) = await handler.HandleAsync(admin.Id, request.IsPaused, request.Reason, cancellationToken);
            return Results.Ok(new { isAiGenerationPaused = isPaused, aiPauseReason = reason });
        })
        .RequireAuthorization()
        .WithName("AdminSetAiGenerationStatus")
        .WithTags("Admin")
        .Produces(StatusCodes.Status200OK);

        return app;
    }
}
