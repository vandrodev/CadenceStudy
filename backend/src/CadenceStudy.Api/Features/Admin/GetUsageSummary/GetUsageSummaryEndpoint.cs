using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Api.Features.Admin.GetUsageSummary;

public sealed record AdminUsageSummaryResponse(
    DateOnly UtcDate,
    bool IsAiGenerationPaused,
    string? AiPauseReason,
    int TotalCallsToday,
    int CompletedCallsToday,
    int ActiveReservedCalls,
    long InputTokensToday,
    long OutputTokensToday,
    decimal EstimatedSpendTodayUsd,
    decimal GlobalDailySpendCapUsd,
    decimal RemainingDailySpendCapUsd,
    bool IsTokenPricingConfigured = true,
    bool IsSpendCapEffective = true,
    string SpendCapStatus = "active");

public sealed class GetUsageSummaryHandler(
    AppDbContext dbContext,
    TimeProvider timeProvider,
    IOptions<AiProviderOptions> aiProviderOptions)
{
    public async Task<AdminUsageSummaryResponse> HandleAsync(CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var staleCutoff = now - Infrastructure.Limits.AiQuotaService.StaleReservationTtl;

        var settings = await dbContext.SystemSettings
            .AsNoTracking()
            .SingleAsync(s => s.Id == SystemSettings.SingletonId, cancellationToken);

        var todayLogs = (await dbContext.AiUsageLogs
            .AsNoTracking()
            .Where(l => l.UtcDate == today &&
                        (l.Status == AiCallStatus.Completed || l.Status == AiCallStatus.Reserved))
            .Select(l => new
            {
                l.Status,
                l.CreatedAt,
                l.InputTokens,
                l.OutputTokens,
                l.EstimatedCostUsd
            })
            .ToListAsync(cancellationToken))
            .Where(l => l.Status == AiCallStatus.Completed || l.CreatedAt > staleCutoff)
            .ToList();

        var completedCount = todayLogs.Count(l => l.Status == AiCallStatus.Completed);
        var activeReservedCount = todayLogs.Count(l => l.Status == AiCallStatus.Reserved);
        var inputTokens = todayLogs.Sum(l => (long)l.InputTokens);
        var outputTokens = todayLogs.Sum(l => (long)l.OutputTokens);
        var spendUsd = todayLogs.Sum(l => l.EstimatedCostUsd);
        var remaining = Math.Max(0m, settings.GlobalDailySpendCapUsd - spendUsd);

        var isTokenPricingConfigured = aiProviderOptions.Value.IsPricingConfigured;
        var isSpendCapEffective = isTokenPricingConfigured && settings.GlobalDailySpendCapUsd > 0m;
        var spendCapStatus = !isTokenPricingConfigured
            ? "unconfigured_pricing"
            : settings.GlobalDailySpendCapUsd <= 0m
                ? "zero_cap"
                : spendUsd >= settings.GlobalDailySpendCapUsd
                    ? "reached"
                    : "active";

        return new AdminUsageSummaryResponse(
            today,
            settings.IsAiGenerationPaused,
            settings.AiPauseReason,
            todayLogs.Count,
            completedCount,
            activeReservedCount,
            inputTokens,
            outputTokens,
            spendUsd,
            settings.GlobalDailySpendCapUsd,
            remaining,
            isTokenPricingConfigured,
            isSpendCapEffective,
            spendCapStatus);
    }
}

public static class GetUsageSummaryEndpoint
{
    public static IEndpointRouteBuilder MapGetUsageSummary(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/admin/usage", async (
            GetUsageSummaryHandler handler,
            CancellationToken cancellationToken) =>
            Results.Ok(await handler.HandleAsync(cancellationToken)))
        .RequireAuthorization()
        .WithName("AdminGetUsageSummary")
        .WithTags("Admin")
        .Produces<AdminUsageSummaryResponse>(StatusCodes.Status200OK);

        return app;
    }
}
