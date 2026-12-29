using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Admin.ListUsers;

public sealed record AdminUserItem(
    Guid Id,
    string Email,
    string DisplayName,
    string Role,
    bool IsBlocked,
    DateTimeOffset? BlockedAt,
    string? BlockedReason,
    int? CustomDailyTokenLimit,
    int? CustomDailyAiRequestLimit,
    int? CustomMaxConcurrentAiCalls,
    int TodayAiRequests,
    long TodayTokensUsed,
    DateTimeOffset CreatedAt,
    DateTimeOffset LastLoginAt);

public sealed class ListUsersHandler(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<IReadOnlyList<AdminUserItem>> HandleAsync(CancellationToken cancellationToken)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var usageByUser = await dbContext.AiUsageLogs
            .AsNoTracking()
            .Where(l => l.UserId != null &&
                        l.UtcDate == today &&
                        (l.Status == AiCallStatus.Completed || l.Status == AiCallStatus.Reserved))
            .GroupBy(l => l.UserId!.Value)
            .Select(g => new
            {
                UserId = g.Key,
                Requests = g.Count(),
                Tokens = g.Sum(x => (long)x.InputTokens + x.OutputTokens)
            })
            .ToDictionaryAsync(x => x.UserId, cancellationToken);

        var users = (await dbContext.Users
            .AsNoTracking()
            .ToListAsync(cancellationToken))
            .OrderByDescending(u => u.CreatedAt)
            .ToList();

        return users.Select(u =>
        {
            usageByUser.TryGetValue(u.Id, out var usage);
            return new AdminUserItem(
                u.Id,
                u.Email,
                u.DisplayName,
                u.Role.ToString(),
                u.IsBlocked,
                u.BlockedAt,
                u.BlockedReason,
                u.CustomDailyTokenLimit,
                u.CustomDailyAiRequestLimit,
                u.CustomMaxConcurrentAiCalls,
                usage?.Requests ?? 0,
                usage?.Tokens ?? 0,
                u.CreatedAt,
                u.LastLoginAt);
        }).ToList();
    }
}

public static class ListUsersEndpoint
{
    public static IEndpointRouteBuilder MapListAdminUsers(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/users", async (
            ListUsersHandler handler,
            CancellationToken cancellationToken) =>
            Results.Ok(await handler.HandleAsync(cancellationToken)))
        .RequireAuthorization()
        .WithName("AdminListUsers")
        .WithTags("Admin")
        .Produces<IReadOnlyList<AdminUserItem>>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status403Forbidden);

        return app;
    }
}
