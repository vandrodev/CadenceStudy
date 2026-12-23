using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Scheduling;

namespace CadenceStudy.Tests.Domain;

public class DailyQueueSelectorTests
{
    private static readonly DateOnly Today = new(2026, 12, 23);

    [Fact]
    public void Select_FiltersOutFutureTopics()
    {
        var topics = new[]
        {
            CreateTopic("Overdue", easeFactor: 2.5, nextReviewDate: Today.AddDays(-2), orderIndex: 1),
            CreateTopic("Due Today", easeFactor: 2.5, nextReviewDate: Today, orderIndex: 2),
            CreateTopic("Due Tomorrow", easeFactor: 1.3, nextReviewDate: Today.AddDays(1), orderIndex: 3),
            CreateTopic("Due Next Week", easeFactor: 1.5, nextReviewDate: Today.AddDays(7), orderIndex: 4)
        };

        var result = DailyQueueSelector.Select(topics, dailyReviewCap: 10, today: Today);

        Assert.Equal(2, result.TotalDueCount);
        Assert.Equal(0, result.DeferredCount);
        Assert.Equal(["Overdue", "Due Today"], result.Items.Select(t => t.Title));
    }

    [Fact]
    public void Select_SortsByEaseFactorAscThenNextReviewDateAscThenOrderIndexAsc()
    {
        var topics = new[]
        {
            CreateTopic("EF 2.5 Today #2", easeFactor: 2.5, nextReviewDate: Today, orderIndex: 2),
            CreateTopic("EF 2.5 Today #1", easeFactor: 2.5, nextReviewDate: Today, orderIndex: 1),
            CreateTopic("EF 2.5 Overdue", easeFactor: 2.5, nextReviewDate: Today.AddDays(-3), orderIndex: 5),
            CreateTopic("EF 1.4 Today", easeFactor: 1.4, nextReviewDate: Today, orderIndex: 4),
            CreateTopic("EF 1.4 Overdue", easeFactor: 1.4, nextReviewDate: Today.AddDays(-1), orderIndex: 6),
            CreateTopic("EF 1.3 Today", easeFactor: 1.3, nextReviewDate: Today, orderIndex: 3)
        };

        var result = DailyQueueSelector.Select(topics, dailyReviewCap: 10, today: Today);

        Assert.Equal(6, result.TotalDueCount);
        Assert.Equal(0, result.DeferredCount);
        Assert.Equal(
            [
                "EF 1.3 Today",
                "EF 1.4 Overdue",
                "EF 1.4 Today",
                "EF 2.5 Overdue",
                "EF 2.5 Today #1",
                "EF 2.5 Today #2"
            ],
            result.Items.Select(t => t.Title));
    }

    [Fact]
    public void Select_AppliesDailyReviewCapAndReportsDeferredCount()
    {
        var topics = new[]
        {
            CreateTopic("T1", easeFactor: 2.5, nextReviewDate: Today, orderIndex: 1),
            CreateTopic("T2", easeFactor: 2.1, nextReviewDate: Today, orderIndex: 2),
            CreateTopic("T3", easeFactor: 1.8, nextReviewDate: Today, orderIndex: 3),
            CreateTopic("T4", easeFactor: 1.3, nextReviewDate: Today, orderIndex: 4),
            CreateTopic("T5", easeFactor: 2.5, nextReviewDate: Today.AddDays(-1), orderIndex: 5)
        };

        var result = DailyQueueSelector.Select(topics, dailyReviewCap: 3, today: Today);

        Assert.Equal(5, result.TotalDueCount);
        Assert.Equal(2, result.DeferredCount);
        Assert.Equal(["T4", "T3", "T2"], result.Items.Select(t => t.Title));
    }

    [Fact]
    public void Select_DoesNotMutateTopics()
    {
        var overdueTopic = CreateTopic("Overdue", easeFactor: 1.5, nextReviewDate: Today.AddDays(-3), orderIndex: 2);
        var deferredTopic = CreateTopic("Deferred", easeFactor: 2.5, nextReviewDate: Today, orderIndex: 1);
        var topics = new List<StudyTopic> { overdueTopic, deferredTopic };

        var originalOverdueDate = overdueTopic.NextReviewDate;
        var originalDeferredDate = deferredTopic.NextReviewDate;

        _ = DailyQueueSelector.Select(topics, dailyReviewCap: 1, today: Today);

        Assert.Equal(originalOverdueDate, overdueTopic.NextReviewDate);
        Assert.Equal(originalDeferredDate, deferredTopic.NextReviewDate);
        Assert.Equal(2, topics.Count);
        Assert.Same(overdueTopic, topics[0]);
        Assert.Same(deferredTopic, topics[1]);
    }

    [Fact]
    public void Select_EmptyTopics_ReturnsEmptyQueue()
    {
        var result = DailyQueueSelector.Select([], dailyReviewCap: 10, today: Today);

        Assert.Empty(result.Items);
        Assert.Equal(0, result.TotalDueCount);
        Assert.Equal(0, result.DeferredCount);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-1)]
    public void Select_InvalidDailyReviewCap_ThrowsArgumentOutOfRangeException(int invalidCap)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            DailyQueueSelector.Select([], invalidCap, Today));
    }

    private static StudyTopic CreateTopic(
        string title,
        double easeFactor,
        DateOnly nextReviewDate,
        int orderIndex) =>
        new()
        {
            Id = Guid.NewGuid(),
            StudyPlanId = Guid.NewGuid(),
            Title = title,
            Summary = $"Summary for {title}",
            EaseFactor = easeFactor,
            NextReviewDate = nextReviewDate,
            OrderIndex = orderIndex
        };
}
