using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Api.Infrastructure.Limits;

public enum AiReservationStatus
{
    Allowed,
    Paused,
    LimitExceeded
}

public sealed record AiReservationResult(
    AiReservationStatus Status,
    Guid? ReservationId,
    string? LimitType,
    int RetryAfterSeconds,
    DateTimeOffset? RetryAt,
    string? Reason)
{
    public static AiReservationResult Allow(Guid reservationId) =>
        new(AiReservationStatus.Allowed, reservationId, null, 0, null, null);

    public static AiReservationResult Pause(string? reason) =>
        new(AiReservationStatus.Paused, null, null, 0, null, reason);

    public static AiReservationResult Exceeded(string limitType, int retryAfterSeconds, DateTimeOffset retryAt, string reason) =>
        new(AiReservationStatus.LimitExceeded, null, limitType, Math.Max(1, retryAfterSeconds), retryAt, reason);
}

public sealed class AiQuotaService(
    AppDbContext dbContext,
    IOptions<AiProviderOptions> aiProviderOptions,
    TimeProvider timeProvider)
{
    public static readonly TimeSpan StaleReservationTtl = TimeSpan.FromMinutes(2);
    private const int ConcurrencyRetryAfterSeconds = 5;

    public int GetEstimatedOutputTokens(AiOperationType operation) => operation switch
    {
        AiOperationType.GeneratePlan => Math.Max(1, aiProviderOptions.Value.MaxOutputTokensPlan),
        AiOperationType.GenerateLesson => Math.Max(1, aiProviderOptions.Value.MaxOutputTokensLesson),
        AiOperationType.GenerateQuiz => Math.Max(1, aiProviderOptions.Value.MaxOutputTokensQuiz),
        _ => Math.Max(1, aiProviderOptions.Value.MaxOutputTokensQuiz)
    };

    public async Task<AiReservationResult> TryReserveAsync(
        User user,
        AiOperationType operation,
        int estimatedInputTokens,
        int estimatedOutputTokens,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var staleCutoff = now - StaleReservationTtl;
        var nextUtcMidnight = new DateTimeOffset(today.AddDays(1).ToDateTime(TimeOnly.MinValue, DateTimeKind.Utc));
        var secondsUntilMidnight = Math.Max(1, (int)Math.Ceiling((nextUtcMidnight - now).TotalSeconds));

        var options = aiProviderOptions.Value;
        var clampedInput = Math.Max(0, estimatedInputTokens);
        var clampedOutput = Math.Max(0, estimatedOutputTokens);
        var estimatedCostUsd = options.EstimateCostUsd(clampedInput, clampedOutput);

        await using var transaction = await dbContext.Database.BeginTransactionAsync(cancellationToken);

        // Expire stale Reserved leases so crashes never permanently leak slots or spend budget.
        // SQLite does not translate DateTimeOffset comparisons in SQL WHERE clauses; Reserved rows are bounded by concurrency limits.
        var reservedLogs = await dbContext.AiUsageLogs
            .Where(l => l.Status == AiCallStatus.Reserved)
            .ToListAsync(cancellationToken);

        var staleLogs = reservedLogs.Where(l => l.CreatedAt <= staleCutoff).ToList();
        if (staleLogs.Count > 0)
        {
            foreach (var stale in staleLogs)
            {
                stale.Status = AiCallStatus.Failed;
                stale.CompletedAt = now;
            }
            await dbContext.SaveChangesAsync(cancellationToken);
        }

        var activeReservedLogs = reservedLogs.Where(l => l.CreatedAt > staleCutoff).ToList();

        var settings = await dbContext.SystemSettings
            .AsNoTracking()
            .SingleAsync(s => s.Id == SystemSettings.SingletonId, cancellationToken);

        if (settings.IsAiGenerationPaused)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AiReservationResult.Pause(
                string.IsNullOrWhiteSpace(settings.AiPauseReason)
                    ? "AI generation is temporarily paused by an administrator."
                    : settings.AiPauseReason);
        }

        if (activeReservedLogs.Count >= settings.GlobalMaxConcurrentAiCalls)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AiReservationResult.Exceeded(
                LimitTypes.GlobalConcurrencyLimit,
                ConcurrencyRetryAfterSeconds,
                now.AddSeconds(ConcurrencyRetryAfterSeconds),
                "Global concurrent AI request limit reached. Please retry shortly.");
        }

        var userConcurrencyLimit = user.CustomMaxConcurrentAiCalls ?? settings.DefaultUserMaxConcurrentAiCalls;
        var userActiveReserved = activeReservedLogs.Count(l => l.UserId == user.Id);

        if (userActiveReserved >= userConcurrencyLimit)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AiReservationResult.Exceeded(
                LimitTypes.UserConcurrencyLimit,
                ConcurrencyRetryAfterSeconds,
                now.AddSeconds(ConcurrencyRetryAfterSeconds),
                "You already have an AI request in progress. Please wait for it to finish.");
        }

        var userTodayLogs = await dbContext.AiUsageLogs
            .AsNoTracking()
            .Where(l => l.UserId == user.Id &&
                        l.UtcDate == today &&
                        (l.Status == AiCallStatus.Completed || l.Status == AiCallStatus.Reserved))
            .Select(l => new { l.InputTokens, l.OutputTokens })
            .ToListAsync(cancellationToken);

        var userDailyRequestLimit = user.CustomDailyAiRequestLimit ?? settings.DefaultUserDailyAiRequestLimit;
        if (userTodayLogs.Count >= userDailyRequestLimit)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AiReservationResult.Exceeded(
                LimitTypes.UserDailyRequests,
                secondsUntilMidnight,
                nextUtcMidnight,
                "Daily AI request quota reached.");
        }

        var userDailyTokenLimit = user.CustomDailyTokenLimit ?? settings.DefaultUserDailyTokenLimit;
        var userUsedTokens = userTodayLogs.Sum(l => (long)l.InputTokens + l.OutputTokens);
        if (userUsedTokens + clampedInput + clampedOutput > userDailyTokenLimit)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AiReservationResult.Exceeded(
                LimitTypes.UserDailyTokens,
                secondsUntilMidnight,
                nextUtcMidnight,
                "Daily AI token quota reached.");
        }

        var globalTodaySpend = await dbContext.AiUsageLogs
            .AsNoTracking()
            .Where(l => l.UtcDate == today &&
                        (l.Status == AiCallStatus.Completed || l.Status == AiCallStatus.Reserved))
            .Select(l => l.EstimatedCostUsd)
            .ToListAsync(cancellationToken);

        if (globalTodaySpend.Sum() + estimatedCostUsd > settings.GlobalDailySpendCapUsd)
        {
            await transaction.RollbackAsync(cancellationToken);
            return AiReservationResult.Exceeded(
                LimitTypes.GlobalDailySpendCap,
                secondsUntilMidnight,
                nextUtcMidnight,
                "Global daily AI spend cap reached.");
        }

        var reservation = new AiUsageLog
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            Operation = operation,
            Model = options.Model,
            InputTokens = clampedInput,
            OutputTokens = clampedOutput,
            EstimatedCostUsd = estimatedCostUsd,
            Status = AiCallStatus.Reserved,
            UtcDate = today,
            CreatedAt = now
        };

        dbContext.AiUsageLogs.Add(reservation);
        await dbContext.SaveChangesAsync(cancellationToken);
        await transaction.CommitAsync(cancellationToken);

        return AiReservationResult.Allow(reservation.Id);
    }

    public async Task ReconcileSuccessAsync(
        Guid reservationId,
        int actualInputTokens,
        int actualOutputTokens,
        string? modelUsed,
        CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();
        var options = aiProviderOptions.Value;
        var input = Math.Max(0, actualInputTokens);
        var output = Math.Max(0, actualOutputTokens);
        var cost = options.EstimateCostUsd(input, output);
        var model = string.IsNullOrWhiteSpace(modelUsed) ? options.Model : modelUsed.Trim();
        if (model.Length > AiUsageLog.MaxModelLength)
        {
            model = model[..AiUsageLog.MaxModelLength];
        }

        await dbContext.AiUsageLogs
            .Where(l => l.Id == reservationId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(l => l.Model, model)
                    .SetProperty(l => l.InputTokens, input)
                    .SetProperty(l => l.OutputTokens, output)
                    .SetProperty(l => l.EstimatedCostUsd, cost)
                    .SetProperty(l => l.Status, AiCallStatus.Completed)
                    .SetProperty(l => l.CompletedAt, now),
                cancellationToken);
    }

    public async Task ReconcileFailureAsync(Guid reservationId, CancellationToken cancellationToken)
    {
        var now = timeProvider.GetUtcNow();

        await dbContext.AiUsageLogs
            .Where(l => l.Id == reservationId)
            .ExecuteUpdateAsync(
                setters => setters
                    .SetProperty(l => l.InputTokens, 0)
                    .SetProperty(l => l.OutputTokens, 0)
                    .SetProperty(l => l.EstimatedCostUsd, 0m)
                    .SetProperty(l => l.Status, AiCallStatus.Failed)
                    .SetProperty(l => l.CompletedAt, now),
                cancellationToken);
    }
}
