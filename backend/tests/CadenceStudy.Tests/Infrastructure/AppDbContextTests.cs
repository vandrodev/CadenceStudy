using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class AppDbContextTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;

    public AppDbContextTests()
    {
        _connection = new SqliteConnection("Data Source=:memory:");
        _connection.Open();

        _options = new DbContextOptionsBuilder<AppDbContext>()
            .UseSqlite(_connection)
            .Options;

        using var context = new AppDbContext(_options);
        context.Database.EnsureCreated();
    }

    [Fact]
    public async Task SaveAndLoad_StudyPlanWithTopicAndReviewLog_PersistsCorrectly()
    {
        var createdAt = new DateTimeOffset(2026, 12, 23, 12, 0, 0, TimeSpan.Zero);
        var targetDeadline = new DateOnly(2027, 2, 1);
        var nextReviewDate = new DateOnly(2026, 12, 24);
        var reviewedAt = createdAt.AddHours(2);

        var planId = Guid.NewGuid();
        var topicId = Guid.NewGuid();
        var logId = Guid.NewGuid();

        await using (var writeContext = new AppDbContext(_options))
        {
            var topic = new StudyTopic
            {
                Id = topicId,
                StudyPlanId = planId,
                Title = "EF Core Fluent Configurations",
                Summary = "Configure entities without polluting the domain model.",
                OrderIndex = 1,
                Repetitions = 1,
                IntervalDays = 1,
                EaseFactor = 2.6,
                NextReviewDate = nextReviewDate,
                LastReviewedAt = reviewedAt
            };

            var plan = new StudyPlan
            {
                Id = planId,
                Title = "Backend Architecture",
                SubjectPrompt = "Learn ASP.NET Core and EF Core SQLite",
                TargetDeadline = targetDeadline,
                DailyReviewCap = 12,
                CreatedAt = createdAt,
                Topics = [topic]
            };

            var log = new ReviewLog
            {
                Id = logId,
                StudyTopicId = topicId,
                QualityScore = 5,
                ReviewedAt = reviewedAt,
                PreviousIntervalDays = 0,
                NewIntervalDays = 1,
                PreviousEaseFactor = 2.5,
                NewEaseFactor = 2.6
            };

            writeContext.StudyPlans.Add(plan);
            writeContext.ReviewLogs.Add(log);
            await writeContext.SaveChangesAsync();
        }

        await using (var readContext = new AppDbContext(_options))
        {
            var loadedPlan = await readContext.StudyPlans
                .Include(p => p.Topics)
                .SingleAsync(p => p.Id == planId);

            Assert.Equal("Backend Architecture", loadedPlan.Title);
            Assert.Equal(targetDeadline, loadedPlan.TargetDeadline);
            Assert.Equal(12, loadedPlan.DailyReviewCap);
            var loadedTopic = Assert.Single(loadedPlan.Topics);
            Assert.Equal(topicId, loadedTopic.Id);
            Assert.Equal(nextReviewDate, loadedTopic.NextReviewDate);
            Assert.Equal(2.6, loadedTopic.EaseFactor);

            var loadedLog = await readContext.ReviewLogs.SingleAsync(r => r.Id == logId);
            Assert.Equal(topicId, loadedLog.StudyTopicId);
            Assert.Equal(5, loadedLog.QualityScore);
            Assert.Equal(0, loadedLog.PreviousIntervalDays);
            Assert.Equal(1, loadedLog.NewIntervalDays);
        }
    }

    [Fact]
    public async Task DeleteStudyPlan_CascadesToTopicsAndReviewLogs()
    {
        var planId = Guid.NewGuid();
        var topicId = Guid.NewGuid();
        var logId = Guid.NewGuid();

        await using (var context = new AppDbContext(_options))
        {
            var plan = new StudyPlan
            {
                Id = planId,
                Title = "Cascade Test Plan",
                SubjectPrompt = "Test cascade delete behavior",
                TargetDeadline = new DateOnly(2027, 1, 15),
                CreatedAt = DateTimeOffset.UtcNow,
                Topics =
                [
                    new StudyTopic
                    {
                        Id = topicId,
                        StudyPlanId = planId,
                        Title = "Topic 1",
                        Summary = "Summary 1",
                        OrderIndex = 1,
                        NextReviewDate = new DateOnly(2026, 12, 23)
                    }
                ]
            };

            context.StudyPlans.Add(plan);
            context.ReviewLogs.Add(new ReviewLog
            {
                Id = logId,
                StudyTopicId = topicId,
                QualityScore = 4,
                ReviewedAt = DateTimeOffset.UtcNow,
                PreviousIntervalDays = 0,
                NewIntervalDays = 1,
                PreviousEaseFactor = 2.5,
                NewEaseFactor = 2.5
            });

            await context.SaveChangesAsync();

            context.StudyPlans.Remove(plan);
            await context.SaveChangesAsync();
        }

        await using (var verifyContext = new AppDbContext(_options))
        {
            Assert.Empty(await verifyContext.StudyPlans.ToListAsync());
            Assert.Empty(await verifyContext.StudyTopics.ToListAsync());
            Assert.Empty(await verifyContext.ReviewLogs.ToListAsync());
        }
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
