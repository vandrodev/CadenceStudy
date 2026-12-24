using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Features.Reviews.SubmitReview;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Features;

public sealed class SubmitReviewHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly DateTimeOffset _now = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private readonly FixedTimeProvider _timeProvider;

    public SubmitReviewHandlerTests()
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
    public async Task HandleAsync_WhenTopicDoesNotExist_ReturnsNotFound()
    {
        await using var dbContext = new AppDbContext(_options);
        var handler = new SubmitReviewHandler(dbContext, _timeProvider);

        var result = await handler.HandleAsync(Guid.NewGuid(), new SubmitReviewRequest(QualityScore: 4));

        Assert.True(result.IsValid);
        Assert.True(result.IsNotFound);
        Assert.Null(result.Response);
    }

    [Fact]
    public async Task HandleAsync_ValidReview_UpdatesTopicAndAppendsReviewLogAtomically()
    {
        var today = DateOnly.FromDateTime(_now.UtcDateTime);
        var planId = Guid.NewGuid();
        var topicId = Guid.NewGuid();

        await using (var seedContext = new AppDbContext(_options))
        {
            seedContext.StudyPlans.Add(new StudyPlan
            {
                Id = planId,
                Title = "Compilers",
                SubjectPrompt = "Lexing and parsing",
                TargetDeadline = today.AddDays(30),
                DailyReviewCap = 10,
                CreatedAt = _now.AddDays(-2),
                Topics =
                [
                    new StudyTopic
                    {
                        Id = topicId,
                        StudyPlanId = planId,
                        Title = "LL(1) Parsing",
                        Summary = "Predictive top-down parsing tables.",
                        OrderIndex = 1,
                        Repetitions = 1,
                        IntervalDays = 1,
                        EaseFactor = 2.5,
                        NextReviewDate = today
                    }
                ]
            });

            await seedContext.SaveChangesAsync();
        }

        SubmitReviewResult result;
        await using (var writeContext = new AppDbContext(_options))
        {
            var handler = new SubmitReviewHandler(writeContext, _timeProvider);
            result = await handler.HandleAsync(topicId, new SubmitReviewRequest(QualityScore: 5));
        }

        Assert.True(result.IsValid);
        Assert.False(result.IsNotFound);
        Assert.NotNull(result.Response);
        Assert.Equal(2, result.Response.Repetitions);
        Assert.Equal(6, result.Response.IntervalDays);
        Assert.Equal(2.6, result.Response.EaseFactor);
        Assert.Equal(today.AddDays(6), result.Response.NextReviewDate);
        Assert.Equal(_now, result.Response.ReviewedAt);
        Assert.False(result.Response.WasClampedToDeadline);

        await using (var verifyContext = new AppDbContext(_options))
        {
            var topic = await verifyContext.StudyTopics.SingleAsync(t => t.Id == topicId);
            Assert.Equal(2, topic.Repetitions);
            Assert.Equal(6, topic.IntervalDays);
            Assert.Equal(2.6, topic.EaseFactor);
            Assert.Equal(today.AddDays(6), topic.NextReviewDate);
            Assert.Equal(_now, topic.LastReviewedAt);

            var log = await verifyContext.ReviewLogs.SingleAsync(r => r.Id == result.Response.ReviewLogId);
            Assert.Equal(topicId, log.StudyTopicId);
            Assert.Equal(5, log.QualityScore);
            Assert.Equal(_now, log.ReviewedAt);
            Assert.Equal(1, log.PreviousIntervalDays);
            Assert.Equal(6, log.NewIntervalDays);
            Assert.Equal(2.5, log.PreviousEaseFactor);
            Assert.Equal(2.6, log.NewEaseFactor);
        }
    }

    [Fact]
    public async Task HandleAsync_WhenCalculatedDateExceedsDeadline_ClampsToTargetDeadline()
    {
        var today = DateOnly.FromDateTime(_now.UtcDateTime);
        var deadline = today.AddDays(3);
        var planId = Guid.NewGuid();
        var topicId = Guid.NewGuid();

        await using (var seedContext = new AppDbContext(_options))
        {
            seedContext.StudyPlans.Add(new StudyPlan
            {
                Id = planId,
                Title = "Exam Prep",
                SubjectPrompt = "Final exam review",
                TargetDeadline = deadline,
                DailyReviewCap = 10,
                CreatedAt = _now.AddDays(-7),
                Topics =
                [
                    new StudyTopic
                    {
                        Id = topicId,
                        StudyPlanId = planId,
                        Title = "Operating Systems Scheduling",
                        Summary = "Preemptive and non-preemptive schedulers.",
                        OrderIndex = 1,
                        Repetitions = 1,
                        IntervalDays = 1,
                        EaseFactor = 2.5,
                        NextReviewDate = today
                    }
                ]
            });

            await seedContext.SaveChangesAsync();
        }

        SubmitReviewResult result;
        await using (var writeContext = new AppDbContext(_options))
        {
            var handler = new SubmitReviewHandler(writeContext, _timeProvider);
            result = await handler.HandleAsync(topicId, new SubmitReviewRequest(QualityScore: 4));
        }

        Assert.True(result.IsValid);
        Assert.NotNull(result.Response);
        Assert.Equal(6, result.Response.IntervalDays);
        Assert.Equal(deadline, result.Response.NextReviewDate);
        Assert.True(result.Response.WasClampedToDeadline);

        await using (var verifyContext = new AppDbContext(_options))
        {
            var topic = await verifyContext.StudyTopics.SingleAsync(t => t.Id == topicId);
            Assert.Equal(deadline, topic.NextReviewDate);
            Assert.Single(await verifyContext.ReviewLogs.ToListAsync());
        }
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
