using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Features.Account.DeleteAccount;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Features;

public sealed class DeleteAccountHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FixedTimeProvider _timeProvider;

    public DeleteAccountHandlerTests()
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
    public async Task HandleAsync_RevokesAcceptedInvite_DetachesGovernanceLogs_AndDeletesUser()
    {
        var now = _timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var userId = Guid.NewGuid();
        var inviteId = Guid.NewGuid();

        await using (var setup = new AppDbContext(_options))
        {
            setup.Users.Add(new User
            {
                Id = userId,
                OidcIssuer = "https://accounts.google.com",
                OidcSubject = "sub-delete",
                Email = "delete@example.com",
                EmailVerified = true,
                DisplayName = "To Delete",
                Role = UserRole.Learner,
                CreatedAt = now.AddDays(-2),
                LastLoginAt = now
            });
            setup.BetaInvites.Add(new BetaInvite
            {
                Id = inviteId,
                NormalizedEmail = "delete@example.com",
                Status = InviteStatus.Accepted,
                InvitedByUserId = userId,
                AcceptedByUserId = userId,
                CreatedAt = now.AddDays(-3),
                AcceptedAt = now.AddDays(-2)
            });
            setup.AiUsageLogs.Add(new AiUsageLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                Operation = AiOperationType.GeneratePlan,
                Model = "gpt-4o-mini",
                InputTokens = 100,
                OutputTokens = 250,
                EstimatedCostUsd = 0.002m,
                Status = AiCallStatus.Completed,
                UtcDate = today,
                CreatedAt = now,
                CompletedAt = now.AddSeconds(1)
            });
            setup.AdminAuditLogs.Add(new AdminAuditLog
            {
                Id = Guid.NewGuid(),
                AdminUserId = userId,
                Action = AdminAuditActions.InviteCreated,
                TargetType = "BetaInvite",
                TargetId = inviteId.ToString(),
                DetailsJson = "{}",
                CreatedAt = now
            });
            var settings = await setup.SystemSettings.SingleAsync();
            settings.UpdatedByUserId = userId;
            await setup.SaveChangesAsync();
        }

        await using (var context = new AppDbContext(_options))
        {
            var handler = new DeleteAccountHandler(context, _timeProvider);
            var deleted = await handler.HandleAsync(userId, CancellationToken.None);
            Assert.True(deleted);
        }

        await using (var verify = new AppDbContext(_options))
        {
            Assert.Empty(await verify.Users.ToListAsync());

            var invite = await verify.BetaInvites.SingleAsync(i => i.Id == inviteId);
            Assert.Equal(InviteStatus.Revoked, invite.Status);
            Assert.Null(invite.AcceptedByUserId);
            Assert.Null(invite.InvitedByUserId);
            Assert.Equal(now, invite.RevokedAt);

            var usageLog = await verify.AiUsageLogs.SingleAsync();
            Assert.Null(usageLog.UserId);

            var auditLog = await verify.AdminAuditLogs.SingleAsync();
            Assert.Null(auditLog.AdminUserId);

            var settings = await verify.SystemSettings.SingleAsync();
            Assert.Null(settings.UpdatedByUserId);
        }
    }

    public void Dispose() => _connection.Dispose();
}
