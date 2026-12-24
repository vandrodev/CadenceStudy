using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

public sealed record ManualTopicRequest(
    string Title,
    string Summary);

public sealed record CreateStudyPlanRequest(
    string Title,
    string SubjectPrompt,
    DateOnly TargetDeadline,
    int DailyReviewCap = StudyPlan.DefaultDailyReviewCap,
    int MaxTopics = CreateStudyPlanValidator.DefaultMaxTopics,
    IReadOnlyList<ManualTopicRequest>? ManualTopics = null);

public sealed record CreatedStudyTopicResponse(
    Guid Id,
    string Title,
    string Summary,
    int OrderIndex,
    int Repetitions,
    int IntervalDays,
    double EaseFactor,
    DateOnly NextReviewDate);

public sealed record CreateStudyPlanResponse(
    Guid Id,
    string Title,
    string SubjectPrompt,
    DateOnly TargetDeadline,
    int DailyReviewCap,
    DateTimeOffset CreatedAt,
    IReadOnlyList<CreatedStudyTopicResponse> Topics);

public sealed record CreateStudyPlanResult(
    CreateStudyPlanResponse? Response,
    Dictionary<string, string[]>? ValidationErrors)
{
    public bool IsValid => ValidationErrors is null || ValidationErrors.Count == 0;

    public static CreateStudyPlanResult Success(CreateStudyPlanResponse response) =>
        new(response, null);

    public static CreateStudyPlanResult ValidationFailed(Dictionary<string, string[]> errors) =>
        new(null, errors);
}
