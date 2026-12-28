namespace CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;

public sealed record StudyPlanSummaryResponse(
    Guid Id,
    string Title,
    string Subject,
    string Goal,
    int DailyMinutes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    int ConceptCount,
    int MasteredCount,
    int DueReviewCount);

public sealed record ListStudyPlansResponse(
    IReadOnlyList<StudyPlanSummaryResponse> Items);
