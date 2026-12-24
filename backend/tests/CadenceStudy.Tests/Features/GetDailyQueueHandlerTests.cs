using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Features.Reviews.GetDailyQueue;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Features;

public sealed class GetDailyQueueHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly DateTimeOffset _now = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private readonly FixedTimeProvider _timeProvider;

    public GetDailyQueueHandlerTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new AppDbContext(_options);
        context.Database.EnsureCreated();

        _timeProvider = new FixedTimeProvider(_now);
    }

    [Fact]
    public async Task HandleAsync_WhenPlanDoesNotExist_ReturnsNull()
    {
        await using var dbContext = new AppDbContext(_options);
        var handler = new GetDailyQueueHandler(dbContext, _timeProvider);

        var result = await handler.HandleAsync(Guid.NewGuid());

        Assert.Null(result);
    }

    [Fact]
    public async Task HandleAsync_AppliesDailyCapReportsDeferredCountAndDoesNotMutateTopics()
    {
        var today = DateOnly.FromDateTime(_now.UtcDateTime);
        var planId = Guid.NewGuid();
        var hardestTopicId = Guid.NewGuid();
        var overdueTopicId = Guid.NewGuid();
        var deferredTopicId = Guid.NewGuid();
        var futureTopicId = Guid.NewGuid();

        await using (var seedContext = new AppDbContext(_options))
        {
            seedContext.StudyPlans.Add(new StudyPlan
            {
                Id = planId,
                Title = "Algorithms",
                SubjectPrompt = "Core algorithms",
                TargetDeadline = today.AddDays(20),
                DailyReviewCap = 2,
                CreatedAt = _now.AddDays(-5),
                Topics =
                [
                    new StudyTopic
                    {
                        Id = deferredTopicId,
                        StudyPlanId = planId,
                        Title = "Dynamic Programming",
                        Summary = "Memoization and tabulation.",
                        OrderIndex = 1,
                        EaseFactor = 2.5,
                        NextReviewDate = today
                    },
                    new StudyTopic
                    {
                        Id = hardestTopicId,
                        StudyPlanId = planId,
                        Title = "Graph Coloring",
                        Summary = "Chromatic numbers and backtracking.",
                        OrderIndex = 2,
                        EaseFactor = 1.6,
                        NextReviewDate = today
                    },
                    new StudyTopic
                    {
                        Id = overdueTopicId,
                        StudyPlanId = planId,
                        Title = "Shortest Paths",
                        Summary = "Dijkstra and Bellman-Ford.",
                        OrderIndex = 3,
                        EaseFactor = 2.5,
                        NextReviewDate = today.AddDays(-2)
                    },
                    new StudyTopic
                    {
                        Id = futureTopicId,
                        StudyPlanId = planId,
                        Title = "Network Flow",
                        Summary = "Max-flow min-cut theorem.",
                        OrderIndex = 4,
                        EaseFactor = 1.4,
                        NextReviewDate = today.AddDays(3)
                    }
                ]
            });

            await seedContext.SaveChangesAsync();
        }

        GetDailyQueueResponse? response;
        await using (var readContext = new AppDbContext(_options))
        {
            var handler = new GetDailyQueueHandler(readContext, _timeProvider);
            response = await handler.HandleAsync(planId);
        }

        Assert.NotNull(response);
        Assert.Equal(planId, response.StudyPlanId);
        Assert.Equal("Algorithms", response.PlanTitle);
        Assert.Equal(2, response.DailyReviewCap);
        Assert.Equal(3, response.TotalDueCount);
        Assert.Equal(1, response.DeferredCount);
        Assert.Equal(2, response.Items.Count);
        Assert.Equal(hardestTopicId, response.Items[0].Id);
        Assert.Equal(overdueTopicId, response.Items[1].Id);

        await using (var verifyContext = new AppDbContext(_options))
        {
            var persistedTopics = await verifyContext.StudyTopics
                .Where(t => t.StudyPlanId == planId)
                .ToListAsync();

            Assert.All(persistedTopics, topic => Assert.Null(topic.LastReviewedAt));
            Assert.Equal(today, persistedTopics.Single(t => t.Id == deferredTopicId).NextReviewDate);
            Assert.Equal(today, persistedTopics.Single(t => t.Id == hardestTopicId).NextReviewDate);
            Assert.Equal(today.AddDays(-2), persistedTopics.Single(t => t.Id == overdueTopicId).NextReviewDate);
            Assert.Equal(today.AddDays(3), persistedTopics.Single(t => t.Id == futureTopicId).NextReviewDate);
        }
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
