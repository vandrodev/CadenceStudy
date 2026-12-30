using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class MvpPersistenceTests : IDisposable
{
    private readonly string _dbPath;
    private readonly DbContextOptions<AppDbContext> _options;

    public MvpPersistenceTests()
    {
        _dbPath = Path.Combine(Path.GetTempPath(), $"cadencestudy-test-{Guid.NewGuid():N}.db");
        var connectionString = new SqliteConnectionStringBuilder
        {
            DataSource = _dbPath,
            Pooling = false
        }.ToString();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(connectionString)
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;

        using var context = new AppDbContext(_options);
        context.Database.Migrate();
    }

    [Fact]
    public async Task Migrate_ConfiguresSqlitePragmas_AndSeedsSystemSettings()
    {
        await using var context = new AppDbContext(_options);
        await context.Database.OpenConnectionAsync();

        var journalMode = await ExecuteScalarStringAsync(context, "PRAGMA journal_mode;");
        var foreignKeys = await ExecuteScalarLongAsync(context, "PRAGMA foreign_keys;");
        var busyTimeout = await ExecuteScalarLongAsync(context, "PRAGMA busy_timeout;");

        Assert.Equal("wal", journalMode);
        Assert.Equal(1, foreignKeys);
        Assert.Equal(5000, busyTimeout);

        var settings = await context.SystemSettings.SingleAsync();
        Assert.Equal(SystemSettings.SingletonId, settings.Id);
        Assert.False(settings.IsAiGenerationPaused);
        Assert.Equal(SystemSettings.DefaultGlobalDailySpendCapUsd, settings.GlobalDailySpendCapUsd);
        Assert.Equal(SystemSettings.DefaultUserDailyTokenLimitValue, settings.DefaultUserDailyTokenLimit);
        Assert.Equal(SystemSettings.DefaultUserDailyAiRequestLimitValue, settings.DefaultUserDailyAiRequestLimit);
        Assert.Equal(SystemSettings.DefaultUserMaxConcurrentAiCallsValue, settings.DefaultUserMaxConcurrentAiCalls);
        Assert.Equal(SystemSettings.DefaultGlobalMaxConcurrentAiCallsValue, settings.GlobalMaxConcurrentAiCalls);
        Assert.Equal(SystemSettings.DefaultIpRequestsPerMinuteLimitValue, settings.IpRequestsPerMinuteLimit);
        Assert.Equal(SystemSettings.DefaultUserRequestsPerMinuteLimitValue, settings.UserRequestsPerMinuteLimit);
        Assert.Equal(SystemSettings.DefaultUserQuizAttemptsPerMinuteLimitValue, settings.UserQuizAttemptsPerMinuteLimit);
    }

    [Fact]
    public async Task User_UniqueOidcIdentity_RejectsDuplicate()
    {
        var now = new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);

        await using var context = new AppDbContext(_options);
        context.Users.Add(CreateUser("https://accounts.google.com", "sub-123", "alice@example.com", now));
        await context.SaveChangesAsync();

        context.Users.Add(CreateUser("https://accounts.google.com", "sub-123", "alice2@example.com", now));
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task BetaInvite_PartialUniqueIndex_AllowsReinviteOnlyAfterRevoke()
    {
        var now = new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);

        await using (var context = new AppDbContext(_options))
        {
            context.BetaInvites.Add(new BetaInvite
            {
                Id = Guid.NewGuid(),
                NormalizedEmail = "learner@example.com",
                Status = InviteStatus.Pending,
                CreatedAt = now
            });
            await context.SaveChangesAsync();

            context.BetaInvites.Add(new BetaInvite
            {
                Id = Guid.NewGuid(),
                NormalizedEmail = "learner@example.com",
                Status = InviteStatus.Pending,
                CreatedAt = now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }

        await using (var context = new AppDbContext(_options))
        {
            var invite = await context.BetaInvites.SingleAsync();
            invite.Status = InviteStatus.Revoked;
            invite.RevokedAt = now.AddMinutes(5);
            await context.SaveChangesAsync();

            context.BetaInvites.Add(new BetaInvite
            {
                Id = Guid.NewGuid(),
                NormalizedEmail = "learner@example.com",
                Status = InviteStatus.Pending,
                CreatedAt = now.AddMinutes(10)
            });
            await context.SaveChangesAsync();

            Assert.Equal(2, await context.BetaInvites.CountAsync());
        }
    }

    [Fact]
    public async Task ConceptLesson_UniquePerConcept_AndPersistsJsonLists()
    {
        var now = new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);
        var planId = Guid.NewGuid();
        var conceptId = Guid.NewGuid();

        await using (var context = new AppDbContext(_options))
        {
            context.StudyPlans.Add(CreatePlan(planId, now));
            context.StudyConcepts.Add(CreateConcept(conceptId, planId, 1));
            context.ConceptLessons.Add(new ConceptLesson
            {
                Id = Guid.NewGuid(),
                StudyConceptId = conceptId,
                Version = 1,
                Explanation = "Clear explanation.",
                Example = "Concrete example.",
                CommonMistakes = ["Mistake one", "Mistake two"],
                Summary = "Key takeaway.",
                ModelUsed = "gpt-4o-mini",
                GeneratedAt = now
            });
            await context.SaveChangesAsync();
        }

        await using (var context = new AppDbContext(_options))
        {
            var lesson = await context.ConceptLessons.SingleAsync(l => l.StudyConceptId == conceptId);
            Assert.Equal(["Mistake one", "Mistake two"], lesson.CommonMistakes);

            context.ConceptLessons.Add(new ConceptLesson
            {
                Id = Guid.NewGuid(),
                StudyConceptId = conceptId,
                Version = 2,
                Explanation = "Duplicate lesson.",
                Example = "Duplicate example.",
                CommonMistakes = ["Mistake A", "Mistake B"],
                Summary = "Summary.",
                ModelUsed = "gpt-4o-mini",
                GeneratedAt = now
            });
            await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
        }
    }

    [Fact]
    public async Task QuizAttempt_UniquePerSessionAndQuestion_PreventsReplay()
    {
        var now = new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var user = CreateUser("https://accounts.google.com", "sub-quiz", "quiz@example.com", now);
        var planId = Guid.NewGuid();
        var conceptId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        await using var context = new AppDbContext(_options);
        context.Users.Add(user);
        context.StudyPlans.Add(CreatePlan(planId, now));
        context.StudyConcepts.Add(CreateConcept(conceptId, planId, 1));
        context.ConceptLessons.Add(CreateLesson(lessonId, conceptId, now));
        context.QuizQuestions.Add(CreateQuizQuestion(questionId, conceptId, lessonId, now));
        context.QuizSessions.Add(new QuizSession
        {
            Id = sessionId,
            UserId = user.Id,
            StudyConceptId = conceptId,
            ConceptLessonId = lessonId,
            LessonVersion = 1,
            Status = QuizSessionStatus.InProgress,
            CreatedAt = now,
            Questions = [new QuizSessionQuestion { QuizSessionId = sessionId, QuizQuestionId = questionId, OrderIndex = 1 }]
        });
        context.QuizAttempts.Add(new QuizAttempt
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            StudyConceptId = conceptId,
            QuizQuestionId = questionId,
            QuizSessionId = sessionId,
            QuestionHash = "abc123",
            SelectedOptionIndex = 1,
            Outcome = QuizAttemptOutcome.Correct,
            PreviousMastery = 0.50,
            NewMastery = 0.72,
            AttemptDate = today,
            AttemptedAt = now
        });
        await context.SaveChangesAsync();

        context.QuizAttempts.Add(new QuizAttempt
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            StudyConceptId = conceptId,
            QuizQuestionId = questionId,
            QuizSessionId = sessionId,
            QuestionHash = "abc123",
            SelectedOptionIndex = 0,
            Outcome = QuizAttemptOutcome.Incorrect,
            PreviousMastery = 0.72,
            NewMastery = 0.40,
            AttemptDate = today,
            AttemptedAt = now.AddSeconds(5)
        });
        await Assert.ThrowsAsync<DbUpdateException>(() => context.SaveChangesAsync());
    }

    [Fact]
    public async Task DeleteUser_CascadesSessionsAndAttempts_AndDetachesGovernanceLogs()
    {
        var now = new DateTimeOffset(2026, 12, 28, 18, 0, 0, TimeSpan.Zero);
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        var user = CreateUser("https://accounts.google.com", "sub-del", "del@example.com", now);
        var planId = Guid.NewGuid();
        var conceptId = Guid.NewGuid();
        var lessonId = Guid.NewGuid();
        var questionId = Guid.NewGuid();
        var sessionId = Guid.NewGuid();

        await using (var context = new AppDbContext(_options))
        {
            context.Users.Add(user);
            context.BetaInvites.Add(new BetaInvite
            {
                Id = Guid.NewGuid(),
                NormalizedEmail = user.Email,
                Status = InviteStatus.Accepted,
                InvitedByUserId = user.Id,
                AcceptedByUserId = user.Id,
                CreatedAt = now,
                AcceptedAt = now
            });
            context.StudyPlans.Add(CreatePlan(planId, now));
            context.StudyConcepts.Add(CreateConcept(conceptId, planId, 1));
            context.ConceptLessons.Add(CreateLesson(lessonId, conceptId, now));
            context.QuizQuestions.Add(CreateQuizQuestion(questionId, conceptId, lessonId, now));
            context.QuizSessions.Add(new QuizSession
            {
                Id = sessionId,
                UserId = user.Id,
                StudyConceptId = conceptId,
                ConceptLessonId = lessonId,
                LessonVersion = 1,
                Status = QuizSessionStatus.InProgress,
                CreatedAt = now
            });
            context.QuizAttempts.Add(new QuizAttempt
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                StudyConceptId = conceptId,
                QuizQuestionId = questionId,
                QuizSessionId = sessionId,
                QuestionHash = "hash-1",
                SelectedOptionIndex = 1,
                Outcome = QuizAttemptOutcome.Correct,
                PreviousMastery = 0.50,
                NewMastery = 0.72,
                AttemptDate = today,
                AttemptedAt = now
            });
            context.AiUsageLogs.Add(new AiUsageLog
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Operation = AiOperationType.GenerateLesson,
                Model = "gpt-4o-mini",
                InputTokens = 100,
                OutputTokens = 200,
                EstimatedCostUsd = 0.001m,
                Status = AiCallStatus.Completed,
                UtcDate = today,
                CreatedAt = now,
                CompletedAt = now.AddSeconds(1)
            });
            context.AdminAuditLogs.Add(new AdminAuditLog
            {
                Id = Guid.NewGuid(),
                AdminUserId = user.Id,
                Action = AdminAuditActions.UserBlocked,
                TargetType = "User",
                TargetId = user.Id.ToString(),
                DetailsJson = "{}",
                CreatedAt = now
            });
            var settings = await context.SystemSettings.SingleAsync();
            settings.UpdatedByUserId = user.Id;
            await context.SaveChangesAsync();
        }

        await using (var context = new AppDbContext(_options))
        {
            var storedUser = await context.Users.SingleAsync(u => u.Id == user.Id);
            context.Users.Remove(storedUser);
            await context.SaveChangesAsync();
        }

        await using (var verify = new AppDbContext(_options))
        {
            Assert.Empty(await verify.Users.ToListAsync());
            Assert.Empty(await verify.QuizSessions.ToListAsync());
            Assert.Empty(await verify.QuizAttempts.ToListAsync());

            var invite = await verify.BetaInvites.SingleAsync();
            Assert.Null(invite.InvitedByUserId);
            Assert.Null(invite.AcceptedByUserId);

            var usageLog = await verify.AiUsageLogs.SingleAsync();
            Assert.Null(usageLog.UserId);

            var auditLog = await verify.AdminAuditLogs.SingleAsync();
            Assert.Null(auditLog.AdminUserId);

            var settings = await verify.SystemSettings.SingleAsync();
            Assert.Null(settings.UpdatedByUserId);
        }
    }

    private static User CreateUser(string issuer, string subject, string email, DateTimeOffset now) => new()
    {
        Id = Guid.NewGuid(),
        OidcIssuer = issuer,
        OidcSubject = subject,
        Email = email,
        EmailVerified = true,
        DisplayName = "Test Learner",
        Role = UserRole.Learner,
        CreatedAt = now,
        LastLoginAt = now
    };

    private static StudyPlan CreatePlan(Guid id, DateTimeOffset now) => new()
    {
        Id = id,
        Title = "Test Plan",
        Subject = "EF Core Migrations",
        Goal = "Verify MVP schema constraints",
        DailyMinutes = 30,
        CreatedAt = now,
        UpdatedAt = now
    };

    private static StudyConcept CreateConcept(Guid id, Guid planId, int orderIndex) => new()
    {
        Id = id,
        StudyPlanId = planId,
        Title = $"Concept {orderIndex}",
        Description = "Concept description",
        OrderIndex = orderIndex
    };

    private static ConceptLesson CreateLesson(Guid id, Guid conceptId, DateTimeOffset now) => new()
    {
        Id = id,
        StudyConceptId = conceptId,
        Version = 1,
        Explanation = "Explanation text",
        Example = "Example text",
        CommonMistakes = ["First mistake", "Second mistake"],
        Summary = "Summary text",
        ModelUsed = "gpt-4o-mini",
        GeneratedAt = now
    };

    private static ConceptQuizQuestion CreateQuizQuestion(
        Guid id,
        Guid conceptId,
        Guid lessonId,
        DateTimeOffset now) => new()
    {
        Id = id,
        StudyConceptId = conceptId,
        ConceptLessonId = lessonId,
        LessonVersion = 1,
        QuestionText = "Which statement is correct?",
        QuestionHash = "abc123",
        Options = ["Option A", "Option B", "Option C", "Option D"],
        CorrectOptionIndex = 1,
        Explanation = "Because Option B matches the lesson.",
        RelatedSection = LessonSection.Explanation,
        RelatedExcerpt = "Explanation text",
        CreatedAt = now
    };

    private static async Task<string?> ExecuteScalarStringAsync(AppDbContext context, string sql)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return Convert.ToString(await command.ExecuteScalarAsync());
    }

    private static async Task<long> ExecuteScalarLongAsync(AppDbContext context, string sql)
    {
        await using var command = context.Database.GetDbConnection().CreateCommand();
        command.CommandText = sql;
        return Convert.ToInt64(await command.ExecuteScalarAsync());
    }

    public void Dispose()
    {
        SqliteConnection.ClearAllPools();
        foreach (var suffix in new[] { "", "-wal", "-shm" })
        {
            var path = _dbPath + suffix;
            if (File.Exists(path))
            {
                File.Delete(path);
            }
        }
    }
}
