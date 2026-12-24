using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Tests.Features;

public sealed class CreateStudyPlanHandlerTests : IDisposable
{
    private readonly SqliteConnection _connection;
    private readonly DbContextOptions<AppDbContext> _options;
    private readonly DateTimeOffset _now = new(2026, 12, 23, 14, 0, 0, TimeSpan.Zero);
    private readonly FixedTimeProvider _timeProvider;
    private readonly MockAiStudyProvider _aiProvider = new();

    public CreateStudyPlanHandlerTests()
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
    public async Task HandleAsync_WithoutManualTopics_UsesAiProviderAndPersistsInitialState()
    {
        var today = DateOnly.FromDateTime(_now.UtcDateTime);
        var deadline = today.AddDays(30);
        var request = new CreateStudyPlanRequest(
            Title: "  Distributed Systems  ",
            SubjectPrompt: "  Consensus algorithms and replication  ",
            TargetDeadline: deadline,
            DailyReviewCap: 10,
            MaxTopics: 4);

        CreateStudyPlanResult result;
        await using (var dbContext = new AppDbContext(_options))
        {
            var handler = new CreateStudyPlanHandler(dbContext, _aiProvider, _timeProvider);
            result = await handler.HandleAsync(request);
        }

        Assert.True(result.IsValid);
        Assert.NotNull(result.Response);
        Assert.Equal("Distributed Systems", result.Response.Title);
        Assert.Equal("Consensus algorithms and replication", result.Response.SubjectPrompt);
        Assert.Equal(deadline, result.Response.TargetDeadline);
        Assert.Equal(10, result.Response.DailyReviewCap);
        Assert.Equal(_now, result.Response.CreatedAt);
        Assert.Equal(4, result.Response.Topics.Count);

        for (var i = 0; i < result.Response.Topics.Count; i++)
        {
            var topic = result.Response.Topics[i];
            Assert.Equal(i + 1, topic.OrderIndex);
            Assert.Equal(0, topic.Repetitions);
            Assert.Equal(0, topic.IntervalDays);
            Assert.Equal(StudyTopic.DefaultEaseFactor, topic.EaseFactor);
            Assert.Equal(today, topic.NextReviewDate);
        }

        await using (var verifyContext = new AppDbContext(_options))
        {
            var savedPlan = await verifyContext.StudyPlans
                .Include(p => p.Topics)
                .SingleAsync(p => p.Id == result.Response.Id);

            Assert.Equal(4, savedPlan.Topics.Count);
        }
    }

    [Fact]
    public async Task HandleAsync_WithManualTopics_PersistsManualTopicsInOrder()
    {
        var today = DateOnly.FromDateTime(_now.UtcDateTime);
        var deadline = today.AddDays(14);
        var request = new CreateStudyPlanRequest(
            Title: "SQL Mastery",
            SubjectPrompt: "Indexing and query plans",
            TargetDeadline: deadline,
            DailyReviewCap: 5,
            ManualTopics:
            [
                new ManualTopicRequest("  B-Tree Indexes  ", "  Balanced tree lookup mechanics.  "),
                new ManualTopicRequest("Query Planner", "Cost-based optimization basics.")
            ]);

        CreateStudyPlanResult result;
        await using (var dbContext = new AppDbContext(_options))
        {
            var handler = new CreateStudyPlanHandler(dbContext, _aiProvider, _timeProvider);
            result = await handler.HandleAsync(request);
        }

        Assert.True(result.IsValid);
        Assert.NotNull(result.Response);
        Assert.Equal(2, result.Response.Topics.Count);
        Assert.Equal("B-Tree Indexes", result.Response.Topics[0].Title);
        Assert.Equal("Balanced tree lookup mechanics.", result.Response.Topics[0].Summary);
        Assert.Equal(1, result.Response.Topics[0].OrderIndex);
        Assert.Equal("Query Planner", result.Response.Topics[1].Title);
        Assert.Equal(2, result.Response.Topics[1].OrderIndex);
        Assert.Equal(today, result.Response.Topics[1].NextReviewDate);
    }

    [Fact]
    public async Task HandleAsync_WithPastOrTodayDeadline_ReturnsValidationFailureAndDoesNotPersist()
    {
        var today = DateOnly.FromDateTime(_now.UtcDateTime);
        var request = new CreateStudyPlanRequest(
            Title: "Invalid Deadline Plan",
            SubjectPrompt: "Testing deadline validation",
            TargetDeadline: today,
            DailyReviewCap: 10,
            MaxTopics: 5);

        CreateStudyPlanResult result;
        await using (var dbContext = new AppDbContext(_options))
        {
            var handler = new CreateStudyPlanHandler(dbContext, _aiProvider, _timeProvider);
            result = await handler.HandleAsync(request);
        }

        Assert.False(result.IsValid);
        Assert.Null(result.Response);
        Assert.NotNull(result.ValidationErrors);
        Assert.Contains(nameof(CreateStudyPlanRequest.TargetDeadline), result.ValidationErrors.Keys);

        await using (var verifyContext = new AppDbContext(_options))
        {
            Assert.Empty(await verifyContext.StudyPlans.ToListAsync());
        }
    }

    public void Dispose()
    {
        _connection.Dispose();
    }
}
