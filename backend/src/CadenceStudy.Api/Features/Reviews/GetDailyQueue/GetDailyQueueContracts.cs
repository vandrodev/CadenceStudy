namespace CadenceStudy.Api.Features.Reviews.GetDailyQueue;

public sealed record DailyQueueItemResponse(
    Guid Id,
    Guid StudyPlanId,
    string Title,
    string Summary,
    int OrderIndex,
    int Repetitions,
    int IntervalDays,
    double EaseFactor,
    DateOnly NextReviewDate,
    DateTimeOffset? LastReviewedAt);

public sealed record GetDailyQueueResponse(
    Guid StudyPlanId,
    string PlanTitle,
    DateOnly TargetDeadline,
    int DailyReviewCap,
    int TotalDueCount,
    int DeferredCount,
    IReadOnlyList<DailyQueueItemResponse> Items);
