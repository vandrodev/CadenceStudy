using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Tests.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class AiQuotaServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FixedTimeProvider _timeProvider;

    public AiQuotaServiceTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;

        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero));

        using var context = new AppDbContext(_options);
        context.Database.Migrate();
    }

    [Fact]
    public async Task TryReserveAndReconcileSuccess_PersistsCompletedUsageAndCost()
    {
        var user = await SeedUserAsync();
        await using var context = new AppDbContext(_options);
        var service = CreateService(context, inputRate: 1.00m, outputRate: 2.00m);

        var result = await service.TryReserveAsync(user, AiOperationType.GenerateLesson, 500, 1000, CancellationToken.None);
        Assert.Equal(AiReservationStatus.Allowed, result.Status);
        Assert.NotNull(result.ReservationId);

        await service.ReconcileSuccessAsync(result.ReservationId!.Value, 1000, 2000, "gpt-4o-mini", CancellationToken.None);

        var log = await context.AiUsageLogs.AsNoTracking().SingleAsync(l => l.Id == result.ReservationId.Value);
        Assert.Equal(AiCallStatus.Completed, log.Status);
        Assert.Equal(1000, log.InputTokens);
        Assert.Equal(2000, log.OutputTokens);
        Assert.Equal(0.005m, log.EstimatedCostUsd);
        Assert.Equal("gpt-4o-mini", log.Model);
    }

    [Fact]
    public async Task TryReserveAsync_WhenAiPaused_ReturnsPaused()
    {
        var user = await SeedUserAsync();
        await using var context = new AppDbContext(_options);
        var settings = await context.SystemSettings.SingleAsync();
        settings.IsAiGenerationPaused = true;
        settings.AiPauseReason = "Maintenance window";
        await context.SaveChangesAsync();

        var service = CreateService(context);
        var result = await service.TryReserveAsync(user, AiOperationType.GeneratePlan, 200, 500, CancellationToken.None);

        Assert.Equal(AiReservationStatus.Paused, result.Status);
        Assert.Equal("Maintenance window", result.Reason);
    }

    [Fact]
    public async Task TryReserveAsync_EnforcesUserConcurrency_AndExpiresStaleLeases()
    {
        var user = await SeedUserAsync();
        await using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var first = await service.TryReserveAsync(user, AiOperationType.GeneratePlan, 100, 200, CancellationToken.None);
        Assert.Equal(AiReservationStatus.Allowed, first.Status);

        var blocked = await service.TryReserveAsync(user, AiOperationType.GenerateQuiz, 100, 200, CancellationToken.None);
        Assert.Equal(AiReservationStatus.LimitExceeded, blocked.Status);
        Assert.Equal(LimitTypes.UserConcurrencyLimit, blocked.LimitType);
        Assert.True(blocked.RetryAfterSeconds >= 1);

        // Age the first lease beyond the 2-minute stale TTL.
        await context.AiUsageLogs
            .Where(l => l.Id == first.ReservationId!.Value)
            .ExecuteUpdateAsync(
                s => s.SetProperty(l => l.CreatedAt, _timeProvider.GetUtcNow() - AiQuotaService.StaleReservationTtl - TimeSpan.FromSeconds(1)));
        context.ChangeTracker.Clear();

        var afterExpiry = await service.TryReserveAsync(user, AiOperationType.GenerateQuiz, 100, 200, CancellationToken.None);
        Assert.Equal(AiReservationStatus.Allowed, afterExpiry.Status);

        var expiredLog = await context.AiUsageLogs.AsNoTracking().SingleAsync(l => l.Id == first.ReservationId!.Value);
        Assert.Equal(AiCallStatus.Failed, expiredLog.Status);
    }

    [Fact]
    public async Task TryReserveAsync_EnforcesGlobalDailySpendCap()
    {
        var user = await SeedUserAsync();
        await using var context = new AppDbContext(_options);
        var settings = await context.SystemSettings.SingleAsync();
        settings.GlobalDailySpendCapUsd = 0.01m;
        await context.SaveChangesAsync();

        var service = CreateService(context, inputRate: 10.00m, outputRate: 10.00m);
        var result = await service.TryReserveAsync(user, AiOperationType.GenerateLesson, 1000, 1000, CancellationToken.None);

        Assert.Equal(AiReservationStatus.LimitExceeded, result.Status);
        Assert.Equal(LimitTypes.GlobalDailySpendCap, result.LimitType);
        Assert.NotNull(result.RetryAt);
    }

    [Fact]
    public async Task TryReserveAsync_RespectsCustomUserDailyTokenLimit()
    {
        var user = await SeedUserAsync(customDailyTokenLimit: 500);
        await using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var result = await service.TryReserveAsync(user, AiOperationType.GenerateLesson, 300, 300, CancellationToken.None);

        Assert.Equal(AiReservationStatus.LimitExceeded, result.Status);
        Assert.Equal(LimitTypes.UserDailyTokens, result.LimitType);
    }

    [Fact]
    public async Task ReconcileFailureAsync_ReleasesSlotAndZerosCost()
    {
        var user = await SeedUserAsync();
        await using var context = new AppDbContext(_options);
        var service = CreateService(context, inputRate: 5.00m, outputRate: 5.00m);

        var first = await service.TryReserveAsync(user, AiOperationType.GenerateQuiz, 100, 100, CancellationToken.None);
        await service.ReconcileFailureAsync(first.ReservationId!.Value, CancellationToken.None);

        var failed = await context.AiUsageLogs.AsNoTracking().SingleAsync(l => l.Id == first.ReservationId!.Value);
        Assert.Equal(AiCallStatus.Failed, failed.Status);
        Assert.Equal(0m, failed.EstimatedCostUsd);

        var second = await service.TryReserveAsync(user, AiOperationType.GenerateQuiz, 100, 100, CancellationToken.None);
        Assert.Equal(AiReservationStatus.Allowed, second.Status);
    }

    private async Task<User> SeedUserAsync(int? customDailyTokenLimit = null)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = "https://accounts.google.com",
            OidcSubject = $"sub-{Guid.NewGuid():N}",
            Email = "quota@example.com",
            EmailVerified = true,
            DisplayName = "Quota User",
            Role = UserRole.Learner,
            CustomDailyTokenLimit = customDailyTokenLimit,
            CreatedAt = _timeProvider.GetUtcNow(),
            LastLoginAt = _timeProvider.GetUtcNow()
        };

        await using var context = new AppDbContext(_options);
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    private AiQuotaService CreateService(AppDbContext context, decimal inputRate = 0m, decimal outputRate = 0m) =>
        new(
            context,
            Options.Create(new AiProviderOptions
            {
                Model = "gpt-4o-mini",
                InputCostPerMillionTokensUsd = inputRate,
                OutputCostPerMillionTokensUsd = outputRate
            }),
            _timeProvider);

    public void Dispose() => _connection.Dispose();
}
