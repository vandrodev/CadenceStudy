using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Admin.UpdateGlobalLimits;

public sealed record UpdateGlobalLimitsRequest(
    decimal GlobalDailySpendCapUsd,
    int DefaultUserDailyTokenLimit,
    int DefaultUserDailyAiRequestLimit,
    int DefaultUserMaxConcurrentAiCalls,
    int GlobalMaxConcurrentAiCalls,
    int IpRequestsPerMinuteLimit,
    int UserRequestsPerMinuteLimit,
    int UserQuizAttemptsPerMinuteLimit);

public sealed class UpdateGlobalLimitsHandler(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<SystemSettings> HandleAsync(
        Guid adminUserId,
        UpdateGlobalLimitsRequest request,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var settings = await dbContext.SystemSettings.SingleAsync(s => s.Id == SystemSettings.SingletonId, cancellationToken);

        settings.GlobalDailySpendCapUsd = request.GlobalDailySpendCapUsd;
        settings.DefaultUserDailyTokenLimit = request.DefaultUserDailyTokenLimit;
        settings.DefaultUserDailyAiRequestLimit = request.DefaultUserDailyAiRequestLimit;
        settings.DefaultUserMaxConcurrentAiCalls = request.DefaultUserMaxConcurrentAiCalls;
        settings.GlobalMaxConcurrentAiCalls = request.GlobalMaxConcurrentAiCalls;
        settings.IpRequestsPerMinuteLimit = request.IpRequestsPerMinuteLimit;
        settings.UserRequestsPerMinuteLimit = request.UserRequestsPerMinuteLimit;
        settings.UserQuizAttemptsPerMinuteLimit = request.UserQuizAttemptsPerMinuteLimit;
        settings.UpdatedAt = now;
        settings.UpdatedByUserId = adminUserId;

        dbContext.AdminAuditLogs.Add(AdminAuditWriter.Create(
            adminUserId,
            AdminAuditActions.GlobalLimitsUpdated,
            "SystemSettings",
            SystemSettings.SingletonId.ToString(),
            request,
            now));

        await dbContext.SaveChangesAsync(cancellationToken);
        return settings;
    }
}

public static class UpdateGlobalLimitsEndpoint
{
    public static IEndpointRouteBuilder MapUpdateGlobalLimits(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/admin/limits", async (
            [FromBody] UpdateGlobalLimitsRequest request,
            CurrentUserAccessor currentUserAccessor,
            UpdateGlobalLimitsHandler handler,
            CancellationToken cancellationToken) =>
        {
            if (request.GlobalDailySpendCapUsd < 0m ||
                request.DefaultUserDailyTokenLimit <= 0 ||
                request.DefaultUserDailyAiRequestLimit <= 0 ||
                request.DefaultUserMaxConcurrentAiCalls <= 0 ||
                request.GlobalMaxConcurrentAiCalls <= 0 ||
                request.IpRequestsPerMinuteLimit <= 0 ||
                request.UserRequestsPerMinuteLimit <= 0 ||
                request.UserQuizAttemptsPerMinuteLimit <= 0)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["limits"] = ["Global daily spend cap must be >= 0 and all other limits must be positive integers."]
                });
            }

            var admin = currentUserAccessor.GetRequiredUser();
            await handler.HandleAsync(admin.Id, request, cancellationToken);
            return Results.NoContent();
        })
        .RequireAuthorization()
        .WithName("AdminUpdateGlobalLimits")
        .WithTags("Admin")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem();

        return app;
    }
}
