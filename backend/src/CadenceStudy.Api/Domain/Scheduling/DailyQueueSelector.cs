using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Domain.Scheduling;

public sealed record DailyQueueResult(
    IReadOnlyList<StudyTopic> Items,
    int TotalDueCount,
    int DeferredCount);

public static class DailyQueueSelector
{
    public static DailyQueueResult Select(
        IEnumerable<StudyTopic> topics,
        int dailyReviewCap,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(topics);
        ArgumentOutOfRangeException.ThrowIfLessThan(dailyReviewCap, StudyPlan.MinDailyReviewCap);

        var dueTopics = topics
            .Where(topic => topic.NextReviewDate <= today)
            .OrderBy(topic => topic.EaseFactor)
            .ThenBy(topic => topic.NextReviewDate)
            .ThenBy(topic => topic.OrderIndex)
            .ToList();

        var totalDueCount = dueTopics.Count;
        var items = dueTopics.Take(dailyReviewCap).ToList();
        var deferredCount = Math.Max(0, totalDueCount - dailyReviewCap);

        return new DailyQueueResult(items, totalDueCount, deferredCount);
    }
}
