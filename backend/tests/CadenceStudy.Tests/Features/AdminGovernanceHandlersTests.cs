using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Features.Admin.GetUsageSummary;
using CadenceStudy.Api.Features.Admin.ManageInvites;
using CadenceStudy.Api.Features.Admin.SetAiGenerationStatus;
using CadenceStudy.Api.Features.Admin.SetUserBlockStatus;
using CadenceStudy.Api.Features.Admin.UpdateGlobalLimits;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Features;

public sealed class AdminGovernanceHandlersTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FixedTimeProvider _timeProvider;

    public AdminGovernanceHandlersTests()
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
    public async Task SetUserBlockStatus_ForbidsSelfBlocking_AndAuditsOtherUserBlock()
    {
        var admin = await SeedUserAsync("admin@example.com", UserRole.Admin);
        var learner = await SeedUserAsync("learner@example.com", UserRole.Learner);

        await using var context = new AppDbContext(_options);
        var handler = new SetUserBlockStatusHandler(context, _timeProvider);

        var selfResult = await handler.HandleAsync(admin.Id, admin.Id, true, "Oops", CancellationToken.None);
        Assert.Equal(SetUserBlockResultStatus.CannotBlockSelf, selfResult.Status);

        var blockResult = await handler.HandleAsync(admin.Id, learner.Id, true, "Abuse", CancellationToken.None);
        Assert.Equal(SetUserBlockResultStatus.Success, blockResult.Status);
        Assert.True(blockResult.IsBlocked);

        var audit = await context.AdminAuditLogs.SingleAsync();
        Assert.Equal(AdminAuditActions.UserBlocked, audit.Action);
        Assert.Equal(learner.Id.ToString(), audit.TargetId);
    }

    [Fact]
    public async Task ManageInvites_CreatesRevokesPending_AndRejectsAcceptedRevocation()
    {
        var admin = await SeedUserAsync("admin@example.com", UserRole.Admin);

        await using var context = new AppDbContext(_options);
        var handler = new ManageInvitesHandler(context, _timeProvider);

        var (createStatus, invite) = await handler.CreateAsync(admin.Id, "NewUser@Example.com", CancellationToken.None);
        Assert.Equal(CreateInviteStatus.Created, createStatus);
        Assert.NotNull(invite);
        Assert.Equal("newuser@example.com", invite!.NormalizedEmail);

        var revokePending = await handler.RevokeAsync(admin.Id, invite.Id, CancellationToken.None);
        Assert.Equal(RevokeInviteStatus.Revoked, revokePending);

        var acceptedInvite = new BetaInvite
        {
            Id = Guid.NewGuid(),
            NormalizedEmail = "accepted@example.com",
            Status = InviteStatus.Accepted,
            CreatedAt = _timeProvider.GetUtcNow(),
            AcceptedAt = _timeProvider.GetUtcNow()
        };
        context.BetaInvites.Add(acceptedInvite);
        await context.SaveChangesAsync();

        var revokeAccepted = await handler.RevokeAsync(admin.Id, acceptedInvite.Id, CancellationToken.None);
        Assert.Equal(RevokeInviteStatus.AlreadyAccepted, revokeAccepted);

        Assert.Equal(2, await context.AdminAuditLogs.CountAsync());
    }

    [Fact]
    public async Task UpdateGlobalLimits_AndAiStatus_UpdatesSettingsAndComputesUsageSummary()
    {
        var admin = await SeedUserAsync("admin@example.com", UserRole.Admin);
        var today = DateOnly.FromDateTime(_timeProvider.GetUtcNow().UtcDateTime);

        await using var context = new AppDbContext(_options);
        var limitsHandler = new UpdateGlobalLimitsHandler(context, _timeProvider);
        await limitsHandler.HandleAsync(
            admin.Id,
            new UpdateGlobalLimitsRequest(10.00m, 100_000, 80, 2, 20, 120, 60, 30),
            CancellationToken.None);

        var statusHandler = new SetAiGenerationStatusHandler(context, _timeProvider);
        var (paused, reason) = await statusHandler.HandleAsync(admin.Id, true, "Budget review", CancellationToken.None);
        Assert.True(paused);
        Assert.Equal("Budget review", reason);

        context.AiUsageLogs.Add(new AiUsageLog
        {
            Id = Guid.NewGuid(),
            UserId = admin.Id,
            Operation = AiOperationType.GenerateLesson,
            Model = "gpt-4o-mini",
            InputTokens = 1000,
            OutputTokens = 2000,
            EstimatedCostUsd = 2.50m,
            Status = AiCallStatus.Completed,
            UtcDate = today,
            CreatedAt = _timeProvider.GetUtcNow(),
            CompletedAt = _timeProvider.GetUtcNow()
        });
        await context.SaveChangesAsync();

        var summaryHandler = new GetUsageSummaryHandler(
            context,
            _timeProvider,
            Microsoft.Extensions.Options.Options.Create(new CadenceStudy.Api.Infrastructure.Ai.AiProviderOptions
            {
                InputCostPerMillionTokensUsd = 0.50m,
                OutputCostPerMillionTokensUsd = 1.50m
            }));
        var summary = await summaryHandler.HandleAsync(CancellationToken.None);

        Assert.True(summary.IsAiGenerationPaused);
        Assert.Equal("Budget review", summary.AiPauseReason);
        Assert.Equal(1, summary.CompletedCallsToday);
        Assert.Equal(1000, summary.InputTokensToday);
        Assert.Equal(2000, summary.OutputTokensToday);
        Assert.Equal(2.50m, summary.EstimatedSpendTodayUsd);
        Assert.Equal(7.50m, summary.RemainingDailySpendCapUsd);
        Assert.True(summary.IsTokenPricingConfigured);
        Assert.True(summary.IsSpendCapEffective);
        Assert.Equal("active", summary.SpendCapStatus);
        Assert.Equal(2, await context.AdminAuditLogs.CountAsync());
    }

    private async Task<User> SeedUserAsync(string email, UserRole role)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = "https://accounts.google.com",
            OidcSubject = $"sub-{Guid.NewGuid():N}",
            Email = email,
            EmailVerified = true,
            DisplayName = email,
            Role = role,
            CreatedAt = _timeProvider.GetUtcNow(),
            LastLoginAt = _timeProvider.GetUtcNow()
        };

        await using var context = new AppDbContext(_options);
        context.Users.Add(user);
        await context.SaveChangesAsync();
        return user;
    }

    public void Dispose() => _connection.Dispose();
}
