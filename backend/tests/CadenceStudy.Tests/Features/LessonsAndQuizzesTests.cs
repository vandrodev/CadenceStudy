using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Features.Lessons.GenerateConceptLesson;
using CadenceStudy.Api.Features.Lessons.GetConceptLesson;
using CadenceStudy.Api.Features.Quizzes.CompleteQuizSession;
using CadenceStudy.Api.Features.Quizzes.GenerateConceptQuiz;
using CadenceStudy.Api.Features.Quizzes.SubmitQuizAnswer;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests.Features;

public sealed class LessonsAndQuizzesTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FixedTimeProvider _timeProvider;
    private readonly IOptions<AiProviderOptions> _aiOptions;

    public LessonsAndQuizzesTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;

        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));
        _aiOptions = Options.Create(new AiProviderOptions { Model = "mock-study-v1" });

        using var context = new AppDbContext(_options);
        context.Database.Migrate();
    }

    [Fact]
    public async Task GenerateLesson_IsIdempotentWithoutRegenerate_AndIncrementsVersionOnRegenerate()
    {
        var user = await SeedUserAsync("lesson@example.com");
        var conceptId = await SeedPlanAndConceptAsync(user.Id);
        var aiProvider = new CountingMockAiProvider();

        await using var db = new AppDbContext(_options);
        var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
        var getHandler = new GetConceptLessonHandler(db);
        var genHandler = new GenerateConceptLessonHandler(db, aiProvider, quota, _timeProvider);

        Assert.Null(await getHandler.HandleAsync(user.Id, conceptId));

        var first = await genHandler.HandleAsync(user, conceptId, regenerate: false);
        Assert.Equal(GenerateLessonStatus.Ok, first.Status);
        Assert.Equal(1, first.Lesson!.Version);
        Assert.Equal(1, aiProvider.LessonCalls);
        Assert.DoesNotContain("<script>", first.Lesson.Explanation, StringComparison.OrdinalIgnoreCase);

        var second = await genHandler.HandleAsync(user, conceptId, regenerate: false);
        Assert.Equal(GenerateLessonStatus.Ok, second.Status);
        Assert.Equal(first.Lesson.Id, second.Lesson!.Id);
        Assert.Equal(1, second.Lesson.Version);
        Assert.Equal(1, aiProvider.LessonCalls); // Zero extra AI calls!

        var regenerated = await genHandler.HandleAsync(user, conceptId, regenerate: true);
        Assert.Equal(GenerateLessonStatus.Ok, regenerated.Status);
        Assert.Equal(first.Lesson.Id, regenerated.Lesson!.Id);
        Assert.Equal(2, regenerated.Lesson.Version);
        Assert.Equal(2, aiProvider.LessonCalls);

        Assert.Equal(2, await db.AiUsageLogs.CountAsync());
    }

    [Fact]
    public async Task GenerateLesson_WhenAiPaused_ReturnsAiPaused()
    {
        var user = await SeedUserAsync("paused@example.com");
        var conceptId = await SeedPlanAndConceptAsync(user.Id);

        await using (var setup = new AppDbContext(_options))
        {
            var settings = await setup.SystemSettings.SingleAsync(s => s.Id == SystemSettings.SingletonId);
            settings.IsAiGenerationPaused = true;
            settings.AiPauseReason = "Maintenance";
            await setup.SaveChangesAsync();
        }

        await using var db = new AppDbContext(_options);
        var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
        var genHandler = new GenerateConceptLessonHandler(db, new MockAiStudyProvider(), quota, _timeProvider);

        var result = await genHandler.HandleAsync(user, conceptId, regenerate: false);
        Assert.Equal(GenerateLessonStatus.AiPaused, result.Status);
    }

    [Fact]
    public async Task QuizLifecycle_EnforcesGroundingAntiReplayContestedProtectionAndSm2Scheduling()
    {
        var user = await SeedUserAsync("quiz@example.com");
        var other = await SeedUserAsync("intruder@example.com");
        var conceptId = await SeedPlanAndConceptAsync(user.Id);

        await using var db = new AppDbContext(_options);
        var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
        var lessonHandler = new GenerateConceptLessonHandler(db, new MockAiStudyProvider(), quota, _timeProvider);
        var quizHandler = new GenerateConceptQuizHandler(db, new ParaphrasingAiProvider(), quota, _timeProvider);
        var answerHandler = new SubmitQuizAnswerHandler(db, _timeProvider);
        var completeHandler = new CompleteQuizSessionHandler(db, _timeProvider);

        // Quiz requires a saved lesson first.
        var noLesson = await quizHandler.HandleAsync(user, conceptId, 3);
        Assert.Equal(GenerateQuizStatus.ValidationError, noLesson.Status);

        var lessonResult = await lessonHandler.HandleAsync(user, conceptId, regenerate: false);
        Assert.Equal(GenerateLessonStatus.Ok, lessonResult.Status);

        // Generate 3 grounded questions.
        var quizResult = await quizHandler.HandleAsync(user, conceptId, 3);
        Assert.Equal(GenerateQuizStatus.Ok, quizResult.Status);
        var quiz = quizResult.Quiz!;
        Assert.Equal(3, quiz.Questions.Count);
        Assert.Equal(1, quiz.LessonVersion);

        // Owner isolation.
        var hijackAnswer = await answerHandler.HandleAsync(
            other,
            conceptId,
            quiz.QuizSessionId,
            new SubmitQuizAnswerRequest(quiz.Questions[0].Id, SelectedOptionIndex: 0));
        Assert.Equal(SubmitQuizAnswerStatus.NotFound, hijackAnswer.Status);

        // Cannot complete before all questions are answered.
        var earlyComplete = await completeHandler.HandleAsync(user.Id, conceptId, quiz.QuizSessionId);
        Assert.Equal(CompleteQuizSessionStatus.ValidationError, earlyComplete.Status);

        // Q1: Correct answer omits CorrectOptionIndex & RelatedExcerpt.
        var q1Answer = await answerHandler.HandleAsync(
            user,
            conceptId,
            quiz.QuizSessionId,
            new SubmitQuizAnswerRequest(quiz.Questions[0].Id, SelectedOptionIndex: 0));
        Assert.Equal(SubmitQuizAnswerStatus.Ok, q1Answer.Status);
        Assert.True(q1Answer.Response!.IsCorrect);
        Assert.True(q1Answer.Response.NewMastery > q1Answer.Response.PreviousMastery);
        Assert.Null(q1Answer.Response.CorrectOptionIndex);
        Assert.Null(q1Answer.Response.RelatedExcerpt);

        // Anti-replay: answering Q1 again returns Conflict.
        var replay = await answerHandler.HandleAsync(
            user,
            conceptId,
            quiz.QuizSessionId,
            new SubmitQuizAnswerRequest(quiz.Questions[0].Id, SelectedOptionIndex: 1));
        Assert.Equal(SubmitQuizAnswerStatus.Conflict, replay.Status);

        // Q2: DontKnow updates BKT downward and returns grounded fallback RelatedExcerpt.
        var q2Answer = await answerHandler.HandleAsync(
            user,
            conceptId,
            quiz.QuizSessionId,
            new SubmitQuizAnswerRequest(quiz.Questions[1].Id, DontKnow: true));
        Assert.Equal(SubmitQuizAnswerStatus.Ok, q2Answer.Status);
        Assert.Equal("DontKnow", q2Answer.Response!.Outcome);
        Assert.True(q2Answer.Response.NewMastery < q2Answer.Response.PreviousMastery);
        Assert.Equal(0, q2Answer.Response.CorrectOptionIndex);
        Assert.NotNull(q2Answer.Response.RelatedExcerpt);
        // Paraphrased AI excerpt must fall back to literal lesson content.
        Assert.Contains(q2Answer.Response.RelatedExcerpt!, lessonResult.Lesson!.Example, StringComparison.OrdinalIgnoreCase);

        // Q3: Contested leaves mastery unchanged and flags IsContested on question.
        var masteryBeforeContest = q2Answer.Response.NewMastery;
        var q3Answer = await answerHandler.HandleAsync(
            user,
            conceptId,
            quiz.QuizSessionId,
            new SubmitQuizAnswerRequest(quiz.Questions[2].Id, Contested: true, ContestedReason: "Ambiguous wording"));
        Assert.Equal(SubmitQuizAnswerStatus.Ok, q3Answer.Status);
        Assert.Equal("Contested", q3Answer.Response!.Outcome);
        Assert.Equal(masteryBeforeContest, q3Answer.Response.NewMastery);
        Assert.True((await db.QuizQuestions.SingleAsync(q => q.Id == quiz.Questions[2].Id)).IsContested);

        // Complete session -> schedules SM-2 and writes ConceptReviewLog.
        var completed = await completeHandler.HandleAsync(user.Id, conceptId, quiz.QuizSessionId);
        Assert.Equal(CompleteQuizSessionStatus.Ok, completed.Status);
        Assert.True(completed.Response!.SchedulingUpdated);
        Assert.Equal(1, completed.Response.CorrectCount);
        Assert.Equal(1, completed.Response.DontKnowCount);
        Assert.Equal(1, completed.Response.ContestedCount);
        Assert.NotNull(completed.Response.NextReviewDate);
        Assert.Single(await db.ConceptReviewLogs.ToListAsync());

        // Duplicate complete returns Conflict.
        var duplicateComplete = await completeHandler.HandleAsync(user.Id, conceptId, quiz.QuizSessionId);
        Assert.Equal(CompleteQuizSessionStatus.Conflict, duplicateComplete.Status);
    }

    [Fact]
    public async Task AllContestedQuizSession_CompletesWithoutMutatingScheduleOrReviewLog()
    {
        var user = await SeedUserAsync("contested@example.com");
        var conceptId = await SeedPlanAndConceptAsync(user.Id);

        await using var db = new AppDbContext(_options);
        var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
        var lessonHandler = new GenerateConceptLessonHandler(db, new MockAiStudyProvider(), quota, _timeProvider);
        var quizHandler = new GenerateConceptQuizHandler(db, new MockAiStudyProvider(), quota, _timeProvider);
        var answerHandler = new SubmitQuizAnswerHandler(db, _timeProvider);
        var completeHandler = new CompleteQuizSessionHandler(db, _timeProvider);

        await lessonHandler.HandleAsync(user, conceptId, regenerate: false);
        var quiz = (await quizHandler.HandleAsync(user, conceptId, 1)).Quiz!;

        var contest = await answerHandler.HandleAsync(
            user,
            conceptId,
            quiz.QuizSessionId,
            new SubmitQuizAnswerRequest(quiz.Questions[0].Id, Contested: true, ContestedReason: "Wrong answer key"));
        Assert.Equal(SubmitQuizAnswerStatus.Ok, contest.Status);

        var completed = await completeHandler.HandleAsync(user.Id, conceptId, quiz.QuizSessionId);
        Assert.Equal(CompleteQuizSessionStatus.Ok, completed.Status);
        Assert.False(completed.Response!.SchedulingUpdated);
        Assert.Null(completed.Response.NextReviewDate);
        Assert.Empty(await db.ConceptReviewLogs.ToListAsync());
    }

    [Fact]
    public async Task SubmitQuizAnswer_RespectsUserQuizAttemptsPerMinuteLimit()
    {
        var user = await SeedUserAsync("ratelimit@example.com");
        var conceptId = await SeedPlanAndConceptAsync(user.Id);

        await using (var setup = new AppDbContext(_options))
        {
            var settings = await setup.SystemSettings.SingleAsync(s => s.Id == SystemSettings.SingletonId);
            settings.UserQuizAttemptsPerMinuteLimit = 1;
            await setup.SaveChangesAsync();
        }

        await using var db = new AppDbContext(_options);
        var quota = new AiQuotaService(db, _aiOptions, _timeProvider);
        var lessonHandler = new GenerateConceptLessonHandler(db, new MockAiStudyProvider(), quota, _timeProvider);
        var quizHandler = new GenerateConceptQuizHandler(db, new MockAiStudyProvider(), quota, _timeProvider);
        var answerHandler = new SubmitQuizAnswerHandler(db, _timeProvider);

        await lessonHandler.HandleAsync(user, conceptId, regenerate: false);
        var quiz = (await quizHandler.HandleAsync(user, conceptId, 2)).Quiz!;

        var first = await answerHandler.HandleAsync(
            user,
            conceptId,
            quiz.QuizSessionId,
            new SubmitQuizAnswerRequest(quiz.Questions[0].Id, SelectedOptionIndex: 0));
        Assert.Equal(SubmitQuizAnswerStatus.Ok, first.Status);

        var second = await answerHandler.HandleAsync(
            user,
            conceptId,
            quiz.QuizSessionId,
            new SubmitQuizAnswerRequest(quiz.Questions[1].Id, SelectedOptionIndex: 1));
        Assert.Equal(SubmitQuizAnswerStatus.RateLimited, second.Status);
        Assert.Equal(LimitTypes.QuizAttemptRateLimit, second.RateLimit!.LimitType);
    }

    private async Task<User> SeedUserAsync(string email)
    {
        var user = new User
        {
            Id = Guid.NewGuid(),
            OidcIssuer = "https://accounts.google.com",
            OidcSubject = Guid.NewGuid().ToString("N"),
            Email = email,
            EmailVerified = true,
            DisplayName = email,
            Role = UserRole.Learner,
            SessionVersion = 1,
            CreatedAt = _timeProvider.GetUtcNow(),
            LastLoginAt = _timeProvider.GetUtcNow()
        };

        await using var db = new AppDbContext(_options);
        db.Users.Add(user);
        await db.SaveChangesAsync();
        return user;
    }

    private async Task<Guid> SeedPlanAndConceptAsync(Guid userId)
    {
        var now = _timeProvider.GetUtcNow();
        var planId = Guid.NewGuid();
        var conceptId = Guid.NewGuid();

        await using var db = new AppDbContext(_options);
        db.StudyPlans.Add(new StudyPlan
        {
            Id = planId,
            UserId = userId,
            Title = "Distributed Systems",
            Subject = "Distributed Systems",
            Goal = "Understand consensus",
            DailyMinutes = 30,
            CreatedAt = now,
            UpdatedAt = now
        });
        db.StudyConcepts.Add(new StudyConcept
        {
            Id = conceptId,
            StudyPlanId = planId,
            Title = "Raft Consensus",
            Description = "Leader election and log replication",
            OrderIndex = 1,
            EstimatedMinutes = 15,
            MasteryProbability = 0.50,
            NextReviewDate = null
        });
        await db.SaveChangesAsync();
        return conceptId;
    }

    public void Dispose() => _connection.Dispose();

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }

    private sealed class CountingMockAiProvider : IAiStudyProvider
    {
        private readonly MockAiStudyProvider _inner = new();
        public int LessonCalls { get; private set; }

        public Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(string subject, string goal, int dailyMinutes, CancellationToken ct = default) =>
            _inner.GeneratePlanAsync(subject, goal, dailyMinutes, ct);

        public Task<IReadOnlyList<GeneratedTopic>> GenerateTopicsAsync(string subjectPrompt, DateOnly targetDeadline, int maxTopics, CancellationToken ct = default) =>
            _inner.GenerateTopicsAsync(subjectPrompt, targetDeadline, maxTopics, ct);

        public Task<IReadOnlyList<QuizQuestion>> GenerateQuizAsync(string topicTitle, string topicSummary, int questionCount, CancellationToken ct = default) =>
            _inner.GenerateQuizAsync(topicTitle, topicSummary, questionCount, ct);

        public async Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(string subject, string goal, string conceptTitle, string conceptDescription, CancellationToken ct = default)
        {
            LessonCalls++;
            var res = await _inner.GenerateLessonAsync(subject, goal, conceptTitle, conceptDescription, ct);
            return res with
            {
                Data = res.Data with
                {
                    Explanation = $"<script>alert(1)</script>{res.Data.Explanation}"
                }
            };
        }

        public Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(string conceptTitle, ConceptLesson lesson, int questionCount, IReadOnlyCollection<string> excludedQuestionHashes, CancellationToken ct = default) =>
            _inner.GenerateGroundedQuizAsync(conceptTitle, lesson, questionCount, excludedQuestionHashes, ct);
    }

    private sealed class ParaphrasingAiProvider : IAiStudyProvider
    {
        private readonly MockAiStudyProvider _inner = new();

        public Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(string subject, string goal, int dailyMinutes, CancellationToken ct = default) =>
            _inner.GeneratePlanAsync(subject, goal, dailyMinutes, ct);

        public Task<IReadOnlyList<GeneratedTopic>> GenerateTopicsAsync(string subjectPrompt, DateOnly targetDeadline, int maxTopics, CancellationToken ct = default) =>
            _inner.GenerateTopicsAsync(subjectPrompt, targetDeadline, maxTopics, ct);

        public Task<IReadOnlyList<QuizQuestion>> GenerateQuizAsync(string topicTitle, string topicSummary, int questionCount, CancellationToken ct = default) =>
            _inner.GenerateQuizAsync(topicTitle, topicSummary, questionCount, ct);

        public Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(string subject, string goal, string conceptTitle, string conceptDescription, CancellationToken ct = default) =>
            _inner.GenerateLessonAsync(subject, goal, conceptTitle, conceptDescription, ct);

        public Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(string conceptTitle, ConceptLesson lesson, int questionCount, IReadOnlyCollection<string> excludedQuestionHashes, CancellationToken ct = default)
        {
            var drafts = new List<GeneratedQuizQuestionDraft>
            {
                new("Q1 text?", ["Opt A", "Opt B", "Opt C", "Opt D"], 0, "Exp 1", LessonSection.Explanation, lesson.Explanation[..Math.Min(40, lesson.Explanation.Length)]),
                new("Q2 text?", ["Opt A", "Opt B", "Opt C", "Opt D"], 0, "Exp 2", LessonSection.Example, "COMPLETELY PARAPHRASED EXCERPT NOT IN LESSON"),
                new("Q3 text?", ["Opt A", "Opt B", "Opt C", "Opt D"], 0, "Exp 3", LessonSection.Summary, lesson.Summary[..Math.Min(40, lesson.Summary.Length)])
            };
            return Task.FromResult(new AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>(drafts, 100, 150, "mock-study-v1"));
        }
    }
}
