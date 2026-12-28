using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Tests.Features;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class UserProvisioningServiceTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FixedTimeProvider _timeProvider;

    public UserProvisioningServiceTests()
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
    public async Task Provision_UnverifiedEmail_FailsWithoutCreatingUser()
    {
        await using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var result = await service.ProvisionOrUpdateAsync(
            new OidcIdentityInput("https://accounts.google.com", "sub-1", "a@example.com", false, "Alice"),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.EmailUnverified, result.ErrorCode);
        Assert.Empty(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task Provision_UninvitedEmail_FailsWithoutCreatingUser()
    {
        await using var context = new AppDbContext(_options);
        var service = CreateService(context);

        var result = await service.ProvisionOrUpdateAsync(
            new OidcIdentityInput("https://accounts.google.com", "sub-2", "stranger@example.com", true, "Stranger"),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.InviteRequired, result.ErrorCode);
        Assert.Empty(await context.Users.ToListAsync());
    }

    [Fact]
    public async Task Provision_InitialAdminEmail_CreatesAdminWithoutInvite()
    {
        await using var context = new AppDbContext(_options);
        var service = CreateService(context, initialAdminEmail: "Admin@Example.com");

        var result = await service.ProvisionOrUpdateAsync(
            new OidcIdentityInput("https://accounts.google.com", "sub-admin", "admin@example.com", true, "Admin"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.User);
        Assert.Equal(UserRole.Admin, result.User.Role);
        Assert.Equal("admin@example.com", result.User.Email);
    }

    [Fact]
    public async Task Provision_PendingInvite_CreatesLearnerAndAcceptsInvite()
    {
        await using var context = new AppDbContext(_options);
        var invite = new BetaInvite
        {
            Id = Guid.NewGuid(),
            NormalizedEmail = "learner@example.com",
            Status = InviteStatus.Pending,
            CreatedAt = _timeProvider.GetUtcNow().AddDays(-1)
        };
        context.BetaInvites.Add(invite);
        await context.SaveChangesAsync();

        var service = CreateService(context);
        var result = await service.ProvisionOrUpdateAsync(
            new OidcIdentityInput("https://accounts.google.com", "sub-learner", "Learner@Example.com", true, "Learner"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.NotNull(result.User);
        Assert.Equal(UserRole.Learner, result.User.Role);

        var updatedInvite = await context.BetaInvites.SingleAsync(i => i.Id == invite.Id);
        Assert.Equal(InviteStatus.Accepted, updatedInvite.Status);
        Assert.Equal(result.User.Id, updatedInvite.AcceptedByUserId);
        Assert.Equal(_timeProvider.GetUtcNow(), updatedInvite.AcceptedAt);
    }

    [Fact]
    public async Task Provision_ReturningUserWithChangedEmail_UpdatesEmailWithoutNewInvite()
    {
        await using var context = new AppDbContext(_options);
        var user = new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = "https://accounts.google.com",
            OidcSubject = "sub-ret",
            Email = "old@example.com",
            EmailVerified = true,
            DisplayName = "Old Name",
            Role = UserRole.Learner,
            CreatedAt = _timeProvider.GetUtcNow().AddDays(-10),
            LastLoginAt = _timeProvider.GetUtcNow().AddDays(-1)
        };
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var service = CreateService(context);
        var result = await service.ProvisionOrUpdateAsync(
            new OidcIdentityInput("https://accounts.google.com", "sub-ret", "new@example.com", true, "New Name"),
            CancellationToken.None);

        Assert.True(result.Succeeded);
        Assert.Equal(user.Id, result.User!.Id);
        Assert.Equal("new@example.com", result.User.Email);
        Assert.Equal("New Name", result.User.DisplayName);
    }

    [Fact]
    public async Task Provision_BlockedReturningUser_FailsWithAccountBlocked()
    {
        await using var context = new AppDbContext(_options);
        context.Users.Add(new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = "https://accounts.google.com",
            OidcSubject = "sub-blk",
            Email = "blocked@example.com",
            EmailVerified = true,
            DisplayName = "Blocked",
            Role = UserRole.Learner,
            IsBlocked = true,
            CreatedAt = _timeProvider.GetUtcNow().AddDays(-5),
            LastLoginAt = _timeProvider.GetUtcNow().AddDays(-1)
        });
        await context.SaveChangesAsync();

        var service = CreateService(context);
        var result = await service.ProvisionOrUpdateAsync(
            new OidcIdentityInput("https://accounts.google.com", "sub-blk", "blocked@example.com", true, "Blocked"),
            CancellationToken.None);

        Assert.False(result.Succeeded);
        Assert.Equal(AuthErrorCodes.AccountBlocked, result.ErrorCode);
    }

    private UserProvisioningService CreateService(AppDbContext context, string? initialAdminEmail = null) =>
        new(context, Options.Create(new AuthOptions { InitialAdminEmail = initialAdminEmail }), _timeProvider);

    public void Dispose() => _connection.Dispose();
}
