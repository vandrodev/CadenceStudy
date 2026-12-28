using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Admin.UpdateUserLimits;

public sealed record UpdateUserLimitsRequest(
    int? CustomDailyTokenLimit,
    int? CustomDailyAiRequestLimit,
    int? CustomMaxConcurrentAiCalls);

public sealed class UpdateUserLimitsHandler(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<bool> HandleAsync(
        Guid adminUserId,
        Guid targetUserId,
        UpdateUserLimitsRequest request,
        CancellationToken cancellationToken)
    {
        var user = await dbContext.Users.SingleOrDefaultAsync(u => u.Id == targetUserId, cancellationToken);
        if (user is null)
        {
            return false;
        }

        user.CustomDailyTokenLimit = request.CustomDailyTokenLimit;
        user.CustomDailyAiRequestLimit = request.CustomDailyAiRequestLimit;
        user.CustomMaxConcurrentAiCalls = request.CustomMaxConcurrentAiCalls;

        dbContext.AdminAuditLogs.Add(AdminAuditWriter.Create(
            adminUserId,
            AdminAuditActions.UserLimitsUpdated,
            "User",
            user.Id.ToString(),
            new
            {
                request.CustomDailyTokenLimit,
                request.CustomDailyAiRequestLimit,
                request.CustomMaxConcurrentAiCalls
            },
            timeProvider.GetUtcNow()));

        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public static class UpdateUserLimitsEndpoint
{
    public static IEndpointRouteBuilder MapUpdateUserLimits(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/admin/users/{userId:guid}/limits", async (
            Guid userId,
            [FromBody] UpdateUserLimitsRequest request,
            CurrentUserAccessor currentUserAccessor,
            UpdateUserLimitsHandler handler,
            CancellationToken cancellationToken) =>
        {
            if (request.CustomDailyTokenLimit is <= 0 ||
                request.CustomDailyAiRequestLimit is <= 0 ||
                request.CustomMaxConcurrentAiCalls is <= 0)
            {
                return Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["limits"] = ["Per-user limit overrides must be positive integers or null."]
                });
            }

            var admin = currentUserAccessor.GetRequiredUser();
            var updated = await handler.HandleAsync(admin.Id, userId, request, cancellationToken);
            return updated ? Results.NoContent() : Results.NotFound();
        })
        .RequireAuthorization()
        .WithName("AdminUpdateUserLimits")
        .WithTags("Admin")
        .Produces(StatusCodes.Status204NoContent)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
