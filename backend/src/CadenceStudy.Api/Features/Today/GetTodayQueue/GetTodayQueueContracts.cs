namespace CadenceStudy.Api.Features.Today.GetTodayQueue;

public sealed record TodayQueueItemDto(
    Guid ConceptId,
    Guid StudyPlanId,
    string PlanTitle,
    string Title,
    string Description,
    int OrderIndex,
    int EstimatedDurationMinutes,
    bool IsReview,
    double MasteryProbability,
    bool IsMastered,
    DateOnly? NextReviewDate,
    double EaseFactor,
    bool HasLesson);

public sealed record TodayQueueResponse(
    DateOnly Date,
    Guid? PlanId,
    IReadOnlyList<TodayQueueItemDto> DueReviews,
    IReadOnlyList<TodayQueueItemDto> NewConcepts,
    int TotalDueReviewsCount,
    int DeferredReviewsCount,
    int EstimatedTotalMinutes,
    int RemainingDailyMinutes);
