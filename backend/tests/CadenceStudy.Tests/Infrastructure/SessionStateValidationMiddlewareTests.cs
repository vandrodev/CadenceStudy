using System.Security.Claims;
using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Tests.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class SessionStateValidationMiddlewareTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FixedTimeProvider _timeProvider;

    public SessionStateValidationMiddlewareTests()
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

    [Theory]
    [InlineData("GET", "/api/study-plans", false)]
    [InlineData("POST", "/api/auth/logout", true)]
    [InlineData("DELETE", "/api/account", true)]
    public async Task BlockedUser_DeniedExceptLogoutAndDeleteAccount(string method, string path, bool shouldAllow)
    {
        var user = CreateUser(isBlocked: true, role: UserRole.Learner);
        await using var context = new AppDbContext(_options);
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var called = false;
        var middleware = new SessionStateValidationMiddleware(
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            _timeProvider,
            Options.Create(new AuthOptions()));

        var httpContext = CreateAuthenticatedContext(user, method, path);
        await middleware.InvokeAsync(httpContext, context);

        Assert.Equal(shouldAllow, called);
        if (!shouldAllow)
        {
            Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
            httpContext.Response.Body.Position = 0;
            var body = await new StreamReader(httpContext.Response.Body).ReadToEndAsync();
            Assert.Contains(AuthErrorCodes.AccountBlocked, body, StringComparison.Ordinal);
        }
    }

    [Fact]
    public async Task Learner_OnAdminRoute_Returns403()
    {
        var user = CreateUser(isBlocked: false, role: UserRole.Learner);
        await using var context = new AppDbContext(_options);
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var called = false;
        var middleware = new SessionStateValidationMiddleware(
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            _timeProvider,
            Options.Create(new AuthOptions()));

        var httpContext = CreateAuthenticatedContext(user, "GET", "/api/admin/users");
        await middleware.InvokeAsync(httpContext, context);

        Assert.False(called);
        Assert.Equal(StatusCodes.Status403Forbidden, httpContext.Response.StatusCode);
    }

    [Fact]
    public async Task Admin_OnAdminRoute_Allowed()
    {
        var user = CreateUser(isBlocked: false, role: UserRole.Admin);
        await using var context = new AppDbContext(_options);
        context.Users.Add(user);
        await context.SaveChangesAsync();

        var called = false;
        var middleware = new SessionStateValidationMiddleware(
            _ =>
            {
                called = true;
                return Task.CompletedTask;
            },
            _timeProvider,
            Options.Create(new AuthOptions()));

        var httpContext = CreateAuthenticatedContext(user, "GET", "/api/admin/users");
        await middleware.InvokeAsync(httpContext, context);

        Assert.True(called);
        Assert.Equal(user.Id, ((User)httpContext.Items[AuthConstants.ValidatedUserItemKey]!).Id);
    }

    private User CreateUser(bool isBlocked, UserRole role) => new()
    {
        Id = Guid.NewGuid(),
        OidcIssuer = "https://accounts.google.com",
        OidcSubject = $"sub-{Guid.NewGuid():N}",
        Email = "user@example.com",
        EmailVerified = true,
        DisplayName = "User",
        Role = role,
        IsBlocked = isBlocked,
        SessionVersion = 2,
        CreatedAt = _timeProvider.GetUtcNow().AddDays(-1),
        LastLoginAt = _timeProvider.GetUtcNow()
    };

    private DefaultHttpContext CreateAuthenticatedContext(User user, string method, string path)
    {
        var httpContext = new DefaultHttpContext();
        httpContext.Response.Body = new MemoryStream();
        httpContext.Request.Method = method;
        httpContext.Request.Path = path;
        var claims = new[]
        {
            new Claim(AuthConstants.UserIdClaim, user.Id.ToString()),
            new Claim(AuthConstants.SessionVersionClaim, user.SessionVersion.ToString()),
            new Claim(AuthConstants.RoleClaim, user.Role.ToString()),
            new Claim(AuthConstants.IssuedAtUnixClaim, _timeProvider.GetUtcNow().ToUnixTimeSeconds().ToString())
        };
        httpContext.User = new ClaimsPrincipal(new ClaimsIdentity(claims, AuthConstants.CookieScheme));
        return httpContext;
    }

    public void Dispose() => _connection.Dispose();
}
