using System.Text.Json;
using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests.Features;

public sealed class CreateStudyPlanHandlerTests : IDisposable
{
    private readonly string _databasePath;
    private readonly DbContextOptions<AppDbContext> _dbOptions;
    private readonly FixedTimeProvider _timeProvider;
    private readonly IOptions<AiProviderOptions> _aiOptions;

    public CreateStudyPlanHandlerTests()
    {
        _databasePath = Path.Combine(Path.GetTempPath(), $"cadence-create-plan-{Guid.NewGuid():N}.db");
        _dbOptions = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite($"Data Source={_databasePath}")
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;

        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 29, 12, 0, 0, TimeSpan.Zero));
        _aiOptions = Options.Create(new AiProviderOptions
        {
            ApiKey = "test-key",
            BaseUrl = "https://example.test/v1",
            Model = "test-model"
        });

        using var db = new AppDbContext(_dbOptions);
        db.Database.Migrate();
    }

    public void Dispose()
    {
        Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
        if (File.Exists(_databasePath))
        {
            File.Delete(_databasePath);
        }
    }

    [Fact]
    public void RequestDeserialization_RejectsLegacyFields()
    {
        var legacyJson = """
            {
              "title": "Legacy Plan",
              "subjectPrompt": "Distributed Systems",
              "targetDeadline": "2027-03-01",
              "dailyReviewCap": 10,
              "maxTopics": 5
            }
            """;

        Assert.Throws<JsonException>(() =>
            JsonSerializer.Deserialize<CreateStudyPlanRequest>(
                legacyJson,
                new JsonSerializerOptions { PropertyNameCaseInsensitive = true }));
    }

    [Fact]
    public async Task HandleAsync_CreatesConceptsAndPrerequisitesOnly_HonorsDailyMinutes_AndReconcilesQuota()
    {
        var user = await SeedUserAsync("alice@example.com", "alice");
        var provider = new MockAiStudyProvider();

        CreateStudyPlanResult result;
        await using (var db = new AppDbContext(_dbOptions))
        {
            var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
            var handler = new CreateStudyPlanHandler(db, provider, quota, _timeProvider);
            result = await handler.HandleAsync(
                new CreateStudyPlanRequest(
                    Subject: "Distributed Systems",
                    Goal: "Master consensus and fault tolerance",
                    DailyMinutes: 45,
                    Title: null),
                user);
        }

        Assert.Equal(CreateStudyPlanStatus.Created, result.Status);
        var response = result.Response!;
        Assert.Equal("Distributed Systems", response.Title);
        Assert.Equal("Distributed Systems", response.Subject);
        Assert.Equal("Master consensus and fault tolerance", response.Goal);
        Assert.Equal(45, response.DailyMinutes);
        Assert.Equal(5, response.Concepts.Count);
        Assert.Empty(response.Concepts[0].PrerequisiteIds);
        Assert.Contains(response.Concepts[0].Id, response.Concepts[1].PrerequisiteIds);
        Assert.All(response.Concepts, c =>
        {
            Assert.Equal(StudyConcept.DefaultInitialMastery, c.MasteryProbability);
            Assert.Null(c.NextReviewDate);
            Assert.False(c.HasLesson);
            Assert.Null(c.LessonVersion);
        });

        await using var verify = new AppDbContext(_dbOptions);
        Assert.Single(await verify.StudyPlans.ToListAsync());
        Assert.Empty(await verify.StudyTopics.ToListAsync());
        Assert.Equal(5, await verify.StudyConcepts.CountAsync());
        Assert.Equal(5, await verify.Set<ConceptPrerequisite>().CountAsync());

        var usageLog = await verify.AiUsageLogs.SingleAsync();
        Assert.Equal(AiOperationType.GeneratePlan, usageLog.Operation);
        Assert.Equal(AiCallStatus.Completed, usageLog.Status);
        Assert.Equal(user.Id, usageLog.UserId);
        Assert.Equal("mock-study-v1", usageLog.Model);
    }

    [Fact]
    public async Task HandleAsync_WithInvalidValidationFields_ReturnsValidationErrorsWithoutQuotaUsage()
    {
        var user = await SeedUserAsync("bob@example.com", "bob");
        var provider = new MockAiStudyProvider();

        await using var db = new AppDbContext(_dbOptions);
        var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
        var handler = new CreateStudyPlanHandler(db, provider, quota, _timeProvider);

        var result = await handler.HandleAsync(
            new CreateStudyPlanRequest(
                Subject: " ",
                Goal: "",
                DailyMinutes: 5,
                Title: new string('T', StudyPlan.MaxTitleLength + 1)),
            user);

        Assert.Equal(CreateStudyPlanStatus.ValidationFailed, result.Status);
        Assert.Contains(nameof(CreateStudyPlanRequest.Subject), result.ValidationErrors!.Keys);
        Assert.Contains(nameof(CreateStudyPlanRequest.Goal), result.ValidationErrors.Keys);
        Assert.Contains(nameof(CreateStudyPlanRequest.DailyMinutes), result.ValidationErrors.Keys);
        Assert.Contains(nameof(CreateStudyPlanRequest.Title), result.ValidationErrors.Keys);
        Assert.Empty(await db.StudyPlans.ToListAsync());
        Assert.Empty(await db.AiUsageLogs.ToListAsync());
    }

    [Fact]
    public async Task HandleAsync_WhenAiReturnsInvalidDag_RollsBackQuotaAndPersistsNothing()
    {
        var user = await SeedUserAsync("carol@example.com", "carol");
        var badDagProvider = new StubPlanAiProvider([
            new GeneratedConceptDraft("First", "First desc", 15, [1]),
            new GeneratedConceptDraft("Second", "Second desc", 15, [0])
        ]);

        CreateStudyPlanResult result;
        await using (var db = new AppDbContext(_dbOptions))
        {
            var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
            var handler = new CreateStudyPlanHandler(db, badDagProvider, quota, _timeProvider);
            result = await handler.HandleAsync(
                new CreateStudyPlanRequest("Graphs", "Learn DAGs", 30, "Graphs Plan"),
                user);
        }

        Assert.Equal(CreateStudyPlanStatus.InvalidAiOutput, result.Status);

        await using var verify = new AppDbContext(_dbOptions);
        Assert.Empty(await verify.StudyPlans.ToListAsync());
        Assert.Empty(await verify.StudyConcepts.ToListAsync());
        Assert.Empty(await verify.Set<ConceptPrerequisite>().ToListAsync());

        var usageLog = await verify.AiUsageLogs.SingleAsync();
        Assert.Equal(AiCallStatus.Failed, usageLog.Status);
    }

    [Fact]
    public async Task HandleAsync_WhenAiThrows_RollsBackQuotaAndPersistsNothing()
    {
        var user = await SeedUserAsync("dave@example.com", "dave");
        var failingProvider = new ThrowingPlanAiProvider();

        CreateStudyPlanResult result;
        await using (var db = new AppDbContext(_dbOptions))
        {
            var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
            var handler = new CreateStudyPlanHandler(db, failingProvider, quota, _timeProvider);
            result = await handler.HandleAsync(
                new CreateStudyPlanRequest("Rust", "Learn ownership", 30),
                user);
        }

        Assert.Equal(CreateStudyPlanStatus.AiFailed, result.Status);

        await using var verify = new AppDbContext(_dbOptions);
        Assert.Empty(await verify.StudyPlans.ToListAsync());
        Assert.Empty(await verify.StudyConcepts.ToListAsync());
        var usageLog = await verify.AiUsageLogs.SingleAsync();
        Assert.Equal(AiCallStatus.Failed, usageLog.Status);
    }

    [Fact]
    public async Task HandleAsync_WhenAiIsPaused_ReturnsAiPausedWithoutPersistingOrCallingAi()
    {
        var user = await SeedUserAsync("eve@example.com", "eve");
        await using (var setup = new AppDbContext(_dbOptions))
        {
            var settings = await setup.SystemSettings.SingleAsync(s => s.Id == SystemSettings.SingletonId);
            settings.IsAiGenerationPaused = true;
            settings.AiPauseReason = "Maintenance";
            await setup.SaveChangesAsync();
        }

        var provider = new ThrowingPlanAiProvider();
        await using var db = new AppDbContext(_dbOptions);
        var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
        var handler = new CreateStudyPlanHandler(db, provider, quota, _timeProvider);

        var result = await handler.HandleAsync(
            new CreateStudyPlanRequest("SQL", "Learn indexing", 20),
            user);

        Assert.Equal(CreateStudyPlanStatus.AiPaused, result.Status);
        Assert.Equal("Maintenance", result.Reservation?.Reason);
        Assert.Empty(await db.StudyPlans.ToListAsync());
    }

    [Fact]
    public async Task HandleAsync_EnforcesActivePlanLimitPerOwner()
    {
        var userA = await SeedUserAsync("a@example.com", "sub-a");
        var userB = await SeedUserAsync("b@example.com", "sub-b");

        await using (var seed = new AppDbContext(_dbOptions))
        {
            var now = _timeProvider.GetUtcNow();
            for (var i = 0; i < StudyPlan.MaxActivePlansPerUser; i++)
            {
                seed.StudyPlans.Add(new StudyPlan
                {
                    Id = Guid.NewGuid(),
                    UserId = userA.Id,
                    Title = $"Plan {i + 1}",
                    Subject = "Subject",
                    Goal = "Goal",
                    DailyMinutes = 30,
                    CreatedAt = now,
                    UpdatedAt = now,
                    SubjectPrompt = string.Empty,
                    TargetDeadline = DateOnly.FromDateTime(now.UtcDateTime),
                    DailyReviewCap = StudyPlan.DefaultDailyReviewCap
                });
            }
            await seed.SaveChangesAsync();
        }

        var provider = new MockAiStudyProvider();
        await using var db = new AppDbContext(_dbOptions);
        var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
        var handler = new CreateStudyPlanHandler(db, provider, quota, _timeProvider);

        var blocked = await handler.HandleAsync(
            new CreateStudyPlanRequest("Extra", "Should fail", 30),
            userA);
        Assert.Equal(CreateStudyPlanStatus.PlanLimitExceeded, blocked.Status);

        var allowed = await handler.HandleAsync(
            new CreateStudyPlanRequest("First Plan for B", "Should succeed", 30),
            userB);
        Assert.Equal(CreateStudyPlanStatus.Created, allowed.Status);
    }

    private async Task<User> SeedUserAsync(string email, string subject)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = "https://accounts.google.com",
            OidcSubject = subject,
            Email = email,
            EmailVerified = true,
            DisplayName = subject,
            Role = UserRole.Learner,
            CreatedAt = _timeProvider.GetUtcNow(),
            LastLoginAt = _timeProvider.GetUtcNow()
        };

        await using var db = new AppDbContext(_dbOptions);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class StubPlanAiProvider(IReadOnlyList<GeneratedConceptDraft> concepts) : IAiStudyProvider
    {
        private readonly MockAiStudyProvider _inner = new();

        public Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(
            string subject, string goal, int dailyMinutes, CancellationToken ct = default) =>
            Task.FromResult(new AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>(concepts, 100, 200, "stub-model"));

        public Task<IReadOnlyList<GeneratedTopic>> GenerateTopicsAsync(string s, DateOnly d, int m, CancellationToken ct = default) =>
            _inner.GenerateTopicsAsync(s, d, m, ct);
        public Task<IReadOnlyList<QuizQuestion>> GenerateQuizAsync(string t, string s, int c, CancellationToken ct = default) =>
            _inner.GenerateQuizAsync(t, s, c, ct);
        public Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(string s, string g, string t, string d, CancellationToken ct = default) =>
            _inner.GenerateLessonAsync(s, g, t, d, ct);
        public Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(string t, ConceptLesson l, int c, IReadOnlyCollection<string> e, CancellationToken ct = default) =>
            _inner.GenerateGroundedQuizAsync(t, l, c, e, ct);
    }

    private sealed class ThrowingPlanAiProvider : IAiStudyProvider
    {
        private readonly MockAiStudyProvider _inner = new();

        public Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(
            string subject, string goal, int dailyMinutes, CancellationToken ct = default) =>
            throw new HttpRequestException("Simulated upstream AI outage");

        public Task<IReadOnlyList<GeneratedTopic>> GenerateTopicsAsync(string s, DateOnly d, int m, CancellationToken ct = default) =>
            _inner.GenerateTopicsAsync(s, d, m, ct);
        public Task<IReadOnlyList<QuizQuestion>> GenerateQuizAsync(string t, string s, int c, CancellationToken ct = default) =>
            _inner.GenerateQuizAsync(t, s, c, ct);
        public Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(string s, string g, string t, string d, CancellationToken ct = default) =>
            _inner.GenerateLessonAsync(s, g, t, d, ct);
        public Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(string t, ConceptLesson l, int c, IReadOnlyCollection<string> e, CancellationToken ct = default) =>
            _inner.GenerateGroundedQuizAsync(t, l, c, e, ct);
    }
}
