namespace CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;

public sealed record StudyPlanSummaryResponse(
    Guid Id,
    string Title,
    string SubjectPrompt,
    DateOnly TargetDeadline,
    int DailyReviewCap,
    DateTimeOffset CreatedAt,
    int TotalTopics,
    int DueTodayCount);

public sealed record ListStudyPlansResponse(
    IReadOnlyList<StudyPlanSummaryResponse> Items);
