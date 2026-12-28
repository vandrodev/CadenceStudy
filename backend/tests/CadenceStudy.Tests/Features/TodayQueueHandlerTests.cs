using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Features.Today.GetTodayQueue;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Features;

public sealed class TodayQueueHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly FixedTimeProvider _timeProvider;
    private readonly DateOnly _today = new(2026, 12, 28);

    public TodayQueueHandlerTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .AddInterceptors(new SqlitePragmaInterceptor())
            .Options;

        _timeProvider = new FixedTimeProvider(new DateTimeOffset(2026, 12, 28, 12, 0, 0, TimeSpan.Zero));

        using var context = new AppDbContext(_options);
        context.Database.Migrate();
    }

    [Fact]
    public async Task GetTodayQueue_ReturnsDueReviewsIncludingMasteredBeforeUnlockedNewConcepts()
    {
        var user = await SeedUserAsync("learner@example.com");
        var now = _timeProvider.GetUtcNow();

        Guid masteredDueId;
        Guid prereqId;
        Guid lockedNewId;
        Guid unlockedNewId;
        Guid planId;

        await using (var db = new AppDbContext(_options))
        {
            planId = Guid.NewGuid();
            masteredDueId = Guid.NewGuid();
            prereqId = Guid.NewGuid();
            lockedNewId = Guid.NewGuid();
            unlockedNewId = Guid.NewGuid();

            db.StudyPlans.Add(new StudyPlan
            {
                Id = planId,
                UserId = user.Id,
                Title = "Algorithms",
                Subject = "Algorithms",
                Goal = "Master fundamentals",
                DailyMinutes = 60,
                CreatedAt = now,
                UpdatedAt = now
            });

            db.StudyConcepts.AddRange(
                new StudyConcept
                {
                    Id = masteredDueId,
                    StudyPlanId = planId,
                    Title = "Big-O Maintenance",
                    Description = "Due mastered concept",
                    OrderIndex = 1,
                    EstimatedMinutes = 10,
                    MasteryProbability = 0.97,
                    IsMastered = true,
                    MasteredAt = now.AddDays(-7),
                    NextReviewDate = _today,
                    LastReviewedAt = now.AddDays(-7),
                    EaseFactor = 2.5
                },
                new StudyConcept
                {
                    Id = prereqId,
                    StudyPlanId = planId,
                    Title = "Recursion Basics",
                    Description = "Low mastery prereq not yet due",
                    OrderIndex = 2,
                    EstimatedMinutes = 15,
                    MasteryProbability = 0.55,
                    NextReviewDate = _today.AddDays(1),
                    LastReviewedAt = now.AddDays(-1)
                },
                new StudyConcept
                {
                    Id = lockedNewId,
                    StudyPlanId = planId,
                    Title = "Backtracking",
                    Description = "Locked behind prereq < 0.60",
                    OrderIndex = 3,
                    EstimatedMinutes = 15,
                    MasteryProbability = 0.50,
                    NextReviewDate = null,
                    Prerequisites = [new ConceptPrerequisite { ConceptId = lockedNewId, PrerequisiteConceptId = prereqId }]
                },
                new StudyConcept
                {
                    Id = unlockedNewId,
                    StudyPlanId = planId,
                    Title = "Hash Maps",
                    Description = "No prerequisites, ready now",
                    OrderIndex = 4,
                    EstimatedMinutes = 15,
                    MasteryProbability = 0.50,
                    NextReviewDate = null
                });

            db.ConceptLessons.Add(new ConceptLesson
            {
                Id = Guid.NewGuid(),
                StudyConceptId = masteredDueId,
                Version = 1,
                Explanation = "Explanation",
                Example = "Example",
                CommonMistakes = ["Mistake 1", "Mistake 2"],
                Summary = "Summary",
                ModelUsed = "mock-study-v1",
                GeneratedAt = now
            });

            await db.SaveChangesAsync();
        }

        await using var context = new AppDbContext(_options);
        var handler = new GetTodayQueueHandler(context, _timeProvider);

        var result = await handler.HandleAsync(user.Id, null);

        Assert.NotNull(result);
        Assert.Equal(_today, result.Date);
        Assert.Single(result.DueReviews);
        Assert.Equal(masteredDueId, result.DueReviews[0].ConceptId);
        Assert.True(result.DueReviews[0].IsMastered);
        Assert.True(result.DueReviews[0].HasLesson);
        Assert.Single(result.NewConcepts);
        Assert.Equal(unlockedNewId, result.NewConcepts[0].ConceptId);
        Assert.False(result.NewConcepts[0].HasLesson);
    }

    [Fact]
    public async Task GetTodayQueue_OtherUsersPlanId_ReturnsNull()
    {
        var owner = await SeedUserAsync("owner@example.com");
        var other = await SeedUserAsync("other@example.com");
        var now = _timeProvider.GetUtcNow();

        var planId = Guid.NewGuid();
        await using (var db = new AppDbContext(_options))
        {
            db.StudyPlans.Add(new StudyPlan
            {
                Id = planId,
                UserId = owner.Id,
                Title = "Private Plan",
                Subject = "Rust",
                Goal = "Learn ownership",
                DailyMinutes = 30,
                CreatedAt = now,
                UpdatedAt = now
            });
            await db.SaveChangesAsync();
        }

        await using var context = new AppDbContext(_options);
        var handler = new GetTodayQueueHandler(context, _timeProvider);

        Assert.Null(await handler.HandleAsync(other.Id, planId));
        Assert.NotNull(await handler.HandleAsync(owner.Id, planId));
    }

    [Fact]
    public async Task GetTodayQueue_ConsolidatesMultiplePlansIndependently()
    {
        var user = await SeedUserAsync("multi@example.com");
        var now = _timeProvider.GetUtcNow();

        await using (var db = new AppDbContext(_options))
        {
            var planA = new StudyPlan
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Title = "Plan A",
                Subject = "A",
                Goal = "Goal A",
                DailyMinutes = 15,
                CreatedAt = now.AddDays(-2),
                UpdatedAt = now.AddDays(-2)
            };
            var planB = new StudyPlan
            {
                Id = Guid.NewGuid(),
                UserId = user.Id,
                Title = "Plan B",
                Subject = "B",
                Goal = "Goal B",
                DailyMinutes = 15,
                CreatedAt = now.AddDays(-1),
                UpdatedAt = now.AddDays(-1)
            };
            db.StudyPlans.AddRange(planA, planB);
            db.StudyConcepts.AddRange(
                new StudyConcept
                {
                    Id = Guid.NewGuid(),
                    StudyPlanId = planA.Id,
                    Title = "A New",
                    Description = "Desc",
                    OrderIndex = 1,
                    EstimatedMinutes = 15,
                    NextReviewDate = null
                },
                new StudyConcept
                {
                    Id = Guid.NewGuid(),
                    StudyPlanId = planB.Id,
                    Title = "B Due Review",
                    Description = "Desc",
                    OrderIndex = 1,
                    EstimatedMinutes = 10,
                    MasteryProbability = 0.45,
                    NextReviewDate = _today.AddDays(-1),
                    LastReviewedAt = now.AddDays(-2)
                });
            await db.SaveChangesAsync();
        }

        await using var context = new AppDbContext(_options);
        var handler = new GetTodayQueueHandler(context, _timeProvider);

        var result = await handler.HandleAsync(user.Id, null);

        Assert.NotNull(result);
        Assert.Single(result.DueReviews);
        Assert.Equal("B Due Review", result.DueReviews[0].Title);
        Assert.Single(result.NewConcepts);
        Assert.Equal("A New", result.NewConcepts[0].Title);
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

    public void Dispose() => _connection.Dispose();

    private sealed class FixedTimeProvider(DateTimeOffset utcNow) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => utcNow;
    }
}
