using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Admin.ListAuditLogs;

public sealed record AdminAuditLogItem(
    Guid Id,
    Guid? AdminUserId,
    string Action,
    string TargetType,
    string TargetId,
    string DetailsJson,
    DateTimeOffset CreatedAt);

public sealed class ListAuditLogsHandler(AppDbContext dbContext)
{
    private const int DefaultLimit = 100;
    private const int MaxLimit = 500;

    public async Task<IReadOnlyList<AdminAuditLogItem>> HandleAsync(int? limit, CancellationToken cancellationToken)
    {
        var take = Math.Clamp(limit ?? DefaultLimit, 1, MaxLimit);

        return (await dbContext.AdminAuditLogs
            .AsNoTracking()
            .Select(l => new AdminAuditLogItem(
                l.Id,
                l.AdminUserId,
                l.Action,
                l.TargetType,
                l.TargetId,
                l.DetailsJson,
                l.CreatedAt))
            .ToListAsync(cancellationToken))
            .OrderByDescending(l => l.CreatedAt)
            .Take(take)
            .ToList();
    }
}

public static class ListAuditLogsEndpoint
{
    public static IEndpointRouteBuilder MapListAuditLogs(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/audit-logs", async (
            int? limit,
            ListAuditLogsHandler handler,
            CancellationToken cancellationToken) =>
            Results.Ok(await handler.HandleAsync(limit, cancellationToken)))
        .RequireAuthorization()
        .WithName("AdminListAuditLogs")
        .WithTags("Admin")
        .Produces<IReadOnlyList<AdminAuditLogItem>>(StatusCodes.Status200OK);

        return app;
    }
}
