using System.Net;
using System.Text;
using System.Text.Json;
using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Features.Admin.GetUsageSummary;
using CadenceStudy.Api.Features.Lessons.GenerateConceptLesson;
using CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Tests.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.FileProviders;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class AiSecurityLocksTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _dbOptions;
    private readonly FixedTimeProvider _timeProvider;

    public AiSecurityLocksTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;

        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 30, 9, 0, 0, TimeSpan.Zero));

        using var db = new AppDbContext(_dbOptions);
        db.Database.Migrate();
    }

    [Fact]
    public void UseMockInDevelopment_DefaultsToFalse()
    {
        var options = new AiProviderOptions();
        Assert.False(options.UseMockInDevelopment);
    }

    [Theory]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    [InlineData(true, false, false, false)]
    [InlineData(true, true, true, false)]
    [InlineData(true, true, false, true)]
    public void CanUseMockProvider_RequiresDevelopmentFlagAndNoServerKey(
        bool isDevelopment,
        bool useMockInDevelopment,
        bool hasApiKey,
        bool expected)
    {
        Assert.Equal(
            expected,
            RoutingAiStudyProvider.CanUseMockProvider(isDevelopment, useMockInDevelopment, hasApiKey));
    }

    [Fact]
    public async Task RoutingProvider_InProductionWithoutServerKey_FailsClosed()
    {
        var options = Options.Create(new AiProviderOptions
        {
            ApiKey = string.Empty,
            UseMockInDevelopment = true
        });
        var env = new StubHostEnvironment(Environments.Production);
        var provider = CreateRoutingProvider(options, env);

        await Assert.ThrowsAsync<AiProviderNotConfiguredException>(() =>
            provider.GeneratePlanAsync("Distributed Systems", "Master consensus", 30));
    }

    [Fact]
    public async Task RoutingProvider_InDevelopmentWithoutFlag_FailsClosed()
    {
        var options = Options.Create(new AiProviderOptions
        {
            ApiKey = string.Empty,
            UseMockInDevelopment = false
        });
        var env = new StubHostEnvironment(Environments.Development);
        var provider = CreateRoutingProvider(options, env);

        await Assert.ThrowsAsync<AiProviderNotConfiguredException>(() =>
            provider.GeneratePlanAsync("Distributed Systems", "Master consensus", 30));
    }

    [Fact]
    public async Task RoutingProvider_InDevelopmentWithExplicitFlag_UsesMockProvider()
    {
        var options = Options.Create(new AiProviderOptions
        {
            ApiKey = string.Empty,
            UseMockInDevelopment = true
        });
        var env = new StubHostEnvironment(Environments.Development);
        var provider = CreateRoutingProvider(options, env);

        var result = await provider.GeneratePlanAsync("Distributed Systems", "Master consensus", 30);
        Assert.NotEmpty(result.Data);
    }

    [Fact]
    public async Task ExceptionHandler_MapsNotConfiguredTo503_AndLeavesCancellationUnhandled()
    {
        var handler = new AiProviderExceptionHandler();

        var unconfiguredContext = new DefaultHttpContext();
        unconfiguredContext.Response.Body = new MemoryStream();
        var handledNotConfigured = await handler.TryHandleAsync(
            unconfiguredContext,
            new AiProviderNotConfiguredException("missing key"),
            CancellationToken.None);

        Assert.True(handledNotConfigured);
        Assert.Equal(StatusCodes.Status503ServiceUnavailable, unconfiguredContext.Response.StatusCode);

        var cancelContext = new DefaultHttpContext();
        cancelContext.Response.Body = new MemoryStream();
        var handledCancel = await handler.TryHandleAsync(
            cancelContext,
            new OperationCanceledException("client cancelled"),
            CancellationToken.None);

        Assert.False(handledCancel);
        Assert.Equal(StatusCodes.Status200OK, cancelContext.Response.StatusCode);
    }

    [Fact]
    public void AiRequestContext_HasNoHttpContextDependencyOrHeaderConstants()
    {
        var ctor = Assert.Single(typeof(AiRequestContext).GetConstructors());
        var paramTypes = ctor.GetParameters().Select(p => p.ParameterType).ToList();
        Assert.Single(paramTypes);
        Assert.Equal(typeof(IOptions<AiProviderOptions>), paramTypes[0]);

        var fields = typeof(AiRequestContext).GetFields();
        Assert.Empty(fields);

        var options = Options.Create(new AiProviderOptions
        {
            ApiKey = "server-only-key",
            BaseUrl = "https://server.example/v1",
            Model = "server-model"
        });
        var resolved = new AiRequestContext(options).Resolve();
        Assert.Equal("server-only-key", resolved.ApiKey);
        Assert.Equal("https://server.example/v1", resolved.BaseUrl);
        Assert.Equal("server-model", resolved.Model);
    }

    [Fact]
    public async Task OpenAiProvider_SendsConfiguredMaxOutputTokensPerOperation()
    {
        var handler = new CapturingHttpHandler();
        var options = Options.Create(new AiProviderOptions
        {
            ApiKey = "server-key",
            BaseUrl = "https://example.ai/v1",
            Model = "test-model",
            MaxOutputTokensPlan = 1234,
            MaxOutputTokensLesson = 2345,
            MaxOutputTokensQuiz = 987
        });
        var requestContext = new AiRequestContext(options);
        var provider = new OpenAiCompatibleStudyProvider(
            new FakeHttpClientFactory(new HttpClient(handler)),
            requestContext,
            options);

        handler.ResponseJson = CreateEnvelope("""{"concepts":[{"title":"A","description":"B","estimatedMinutes":15,"prerequisiteIndices":[]}]}""");
        await provider.GeneratePlanAsync("SQL", "Learn joins", 30);
        Assert.Equal(1234, GetLastMaxTokens(handler));

        handler.ResponseJson = CreateEnvelope("""{"explanation":"E","example":"Ex","commonMistakes":["M1","M2"],"summary":"S"}""");
        await provider.GenerateLessonAsync("SQL", "Learn joins", "Inner Join", "Matches rows");
        Assert.Equal(2345, GetLastMaxTokens(handler));

        handler.ResponseJson = CreateEnvelope("""{"questions":[{"questionText":"Q?","options":["A","B","C","D"],"correctOptionIndex":0,"explanation":"E","relatedSection":"Explanation","relatedExcerpt":"E"}]}""");
        await provider.GenerateGroundedQuizAsync("Inner Join", new ConceptLesson { Explanation = "E", Example = "Ex", CommonMistakes = ["M1", "M2"], Summary = "S" }, 1, []);
        Assert.Equal(987, GetLastMaxTokens(handler));
    }

    [Fact]
    public void AiQuotaService_GetEstimatedOutputTokens_MatchesConfiguredCaps()
    {
        using var db = new AppDbContext(_dbOptions);
        var quota = new AiQuotaService(
            db,
            Options.Create(new AiProviderOptions
            {
                MaxOutputTokensPlan = 1111,
                MaxOutputTokensLesson = 2222,
                MaxOutputTokensQuiz = 3333
            }),
            _timeProvider);

        Assert.Equal(1111, quota.GetEstimatedOutputTokens(AiOperationType.GeneratePlan));
        Assert.Equal(2222, quota.GetEstimatedOutputTokens(AiOperationType.GenerateLesson));
        Assert.Equal(3333, quota.GetEstimatedOutputTokens(AiOperationType.GenerateQuiz));
    }

    [Fact]
    public async Task CreateStudyPlanHandler_PropagatesCancellationAndReleasesReservation()
    {
        var user = await SeedUserAsync();
        await using var db = new AppDbContext(_dbOptions);
        var currentUser = await db.Users.SingleAsync(u => u.Id == user.Id);
        var quota = new AiQuotaService(
            db,
            Options.Create(new AiProviderOptions { MaxOutputTokensPlan = 1777 }),
            _timeProvider);

        using var cts = new CancellationTokenSource();
        var handler = new CreateStudyPlanHandler(db, new CancellingAiProvider(cts), quota, _timeProvider);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            handler.HandleAsync(new CreateStudyPlanRequest("SQL", "Learn joins", 30), currentUser, cts.Token));

        var log = await db.AiUsageLogs.AsNoTracking().SingleAsync();
        Assert.Equal(AiCallStatus.Failed, log.Status);
    }

    [Fact]
    public async Task CreateStudyPlanHandler_ReservesConfiguredMaxOutputTokensPlan()
    {
        var user = await SeedUserAsync();
        await using var db = new AppDbContext(_dbOptions);
        var currentUser = await db.Users.SingleAsync(u => u.Id == user.Id);
        var quota = new AiQuotaService(
            db,
            Options.Create(new AiProviderOptions { MaxOutputTokensPlan = 1777 }),
            _timeProvider);

        var handler = new CreateStudyPlanHandler(db, new UnconfiguredAiProvider(), quota, _timeProvider);

        await Assert.ThrowsAsync<AiProviderNotConfiguredException>(() =>
            handler.HandleAsync(new CreateStudyPlanRequest("SQL", "Learn joins", 30), currentUser, CancellationToken.None));

        var log = await db.AiUsageLogs.AsNoTracking().SingleAsync();
        Assert.Equal(AiCallStatus.Failed, log.Status);
    }

    [Fact]
    public async Task GenerateConceptLessonHandler_PropagatesCancellationAndReleasesReservation()
    {
        var user = await SeedUserAsync();
        Guid conceptId;
        await using (var seedDb = new AppDbContext(_dbOptions))
        {
            var plan = new StudyPlan
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Title = "Plan",
                Subject = "SQL",
                Goal = "Learn",
                DailyMinutes = 30,
                CreatedAt = _timeProvider.GetUtcNow(),
                UpdatedAt = _timeProvider.GetUtcNow()
            };
            var concept = new StudyConcept
            {
                Id = Guid.NewGuid(),
                StudyPlanId = plan.Id,
                Title = "Joins",
                Description = "SQL joins",
                OrderIndex = 1
            };
            seedDb.StudyPlans.Add(plan);
            seedDb.StudyConcepts.Add(concept);
            await seedDb.SaveChangesAsync();
            conceptId = concept.Id;
        }

        await using var db = new AppDbContext(_dbOptions);
        var currentUser = await db.Users.SingleAsync(u => u.Id == user.Id);
        var quota = new AiQuotaService(db, Options.Create(new AiProviderOptions()), _timeProvider);
        using var cts = new CancellationTokenSource();
        var handler = new GenerateConceptLessonHandler(db, new CancellingAiProvider(cts), quota, _timeProvider);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() =>
            handler.HandleAsync(currentUser, conceptId, regenerate: false, cts.Token));

        var log = await db.AiUsageLogs.AsNoTracking().SingleAsync();
        Assert.Equal(AiCallStatus.Failed, log.Status);
    }

    [Fact]
    public async Task GetUsageSummaryHandler_ReportsHonestSpendCapStatusWhenPricingIsUnconfigured()
    {
        await using var db = new AppDbContext(_dbOptions);
        var handler = new GetUsageSummaryHandler(
            db,
            _timeProvider,
            Options.Create(new AiProviderOptions
            {
                InputCostPerMillionTokensUsd = 0m,
                OutputCostPerMillionTokensUsd = 0m
            }));

        var summary = await handler.HandleAsync(CancellationToken.None);

        Assert.False(summary.IsTokenPricingConfigured);
        Assert.False(summary.IsSpendCapEffective);
        Assert.Equal("unconfigured_pricing", summary.SpendCapStatus);
    }

    [Theory]
    [InlineData(false, true, "127.0.0.1", UserRole.Admin, false)]
    [InlineData(true, false, "127.0.0.1", UserRole.Admin, false)]
    [InlineData(true, true, "203.0.113.10", UserRole.Admin, false)]
    [InlineData(true, true, null, UserRole.Admin, false)]
    [InlineData(true, true, "127.0.0.1", UserRole.Learner, false)]
    [InlineData(true, true, "127.0.0.1", UserRole.Admin, true)]
    [InlineData(true, true, "::1", UserRole.Admin, true)]
    [InlineData(true, true, "::ffff:127.0.0.1", UserRole.Admin, true)]
    public void ShouldSeedOnGoogleAdminLogin_RequiresAllLocksIncludingLoopback(
        bool isDevelopment,
        bool devLoginConfigured,
        string? remoteIpText,
        UserRole role,
        bool expected)
    {
        var remoteIp = remoteIpText is null ? null : IPAddress.Parse(remoteIpText);
        Assert.Equal(
            expected,
            DevelopmentDataSeeder.ShouldSeedOnGoogleAdminLogin(isDevelopment, devLoginConfigured, remoteIp, role));
    }

    private async Task<User> SeedUserAsync()
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = "https://accounts.google.com",
            OidcSubject = $"sub-{Guid.NewGuid():N}",
            Email = "locks@example.com",
            EmailVerified = true,
            DisplayName = "Locks Test",
            Role = UserRole.Learner,
            CreatedAt = _timeProvider.GetUtcNow(),
            LastLoginAt = _timeProvider.GetUtcNow()
        };

        await using var seedDb = new AppDbContext(_dbOptions);
        seedDb.Users.Add(user);
        await seedDb.SaveChangesAsync();
        return user;
    }

    private static RoutingAiStudyProvider CreateRoutingProvider(
        IOptions<AiProviderOptions> options,
        IHostEnvironment env)
    {
        var requestContext = new AiRequestContext(options);
        var openAi = new OpenAiCompatibleStudyProvider(
            new FakeHttpClientFactory(new HttpClient(new CapturingHttpHandler())),
            requestContext,
            options);
        return new RoutingAiStudyProvider(requestContext, options, env, openAi, new MockAiStudyProvider());
    }

    private static int GetLastMaxTokens(CapturingHttpHandler handler)
    {
        using var doc = JsonDocument.Parse(handler.LastRequestBody!);
        return doc.RootElement.GetProperty("max_tokens").GetInt32();
    }

    private static string CreateEnvelope(string content) =>
        JsonSerializer.Serialize(new
        {
            choices = new[] { new { message = new { content } } }
        });

    public void Dispose() => _connection.Dispose();

    private sealed class StubHostEnvironment(string environmentName) : IHostEnvironment
    {
        public string EnvironmentName { get; set; } = environmentName;
        public string ApplicationName { get; set; } = "CadenceStudy.Tests";
        public string ContentRootPath { get; set; } = AppContext.BaseDirectory;
        public IFileProvider ContentRootFileProvider { get; set; } = new NullFileProvider();
    }

    private sealed class FakeHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class CapturingHttpHandler : HttpMessageHandler
    {
        public string? LastRequestBody { get; private set; }
        public string ResponseJson { get; set; } = "{}";

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            if (request.Content is not null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return new HttpResponseMessage(HttpStatusCode.OK)
            {
                Content = new StringContent(ResponseJson, Encoding.UTF8, "application/json")
            };
        }
    }

    private sealed class CancellingAiProvider(CancellationTokenSource? cts = null) : IAiStudyProvider
    {
        public Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(string subject, string goal, int dailyMinutes, CancellationToken ct = default)
        {
            cts?.Cancel();
            throw new OperationCanceledException(ct);
        }

        public Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(string subject, string goal, string conceptTitle, string conceptDescription, CancellationToken ct = default)
        {
            cts?.Cancel();
            throw new OperationCanceledException(ct);
        }

        public Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(string conceptTitle, ConceptLesson lesson, int questionCount, IReadOnlyCollection<string> excludedQuestionHashes, CancellationToken ct = default)
        {
            cts?.Cancel();
            throw new OperationCanceledException(ct);
        }
    }

    private sealed class UnconfiguredAiProvider : IAiStudyProvider
    {
        public Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(string subject, string goal, int dailyMinutes, CancellationToken ct = default) =>
            throw new AiProviderNotConfiguredException("Not configured");

        public Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(string subject, string goal, string conceptTitle, string conceptDescription, CancellationToken ct = default) =>
            throw new AiProviderNotConfiguredException("Not configured");

        public Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(string conceptTitle, ConceptLesson lesson, int questionCount, IReadOnlyCollection<string> excludedQuestionHashes, CancellationToken ct = default) =>
            throw new AiProviderNotConfiguredException("Not configured");
    }
}
