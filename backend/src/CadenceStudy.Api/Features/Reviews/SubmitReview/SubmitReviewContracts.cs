namespace CadenceStudy.Api.Features.Reviews.SubmitReview;

public sealed record SubmitReviewRequest(
    int QualityScore);

public sealed record SubmitReviewResponse(
    Guid TopicId,
    Guid StudyPlanId,
    Guid ReviewLogId,
    int QualityScore,
    int Repetitions,
    int IntervalDays,
    double EaseFactor,
    DateOnly NextReviewDate,
    DateTimeOffset ReviewedAt,
    bool WasClampedToDeadline);

public sealed record SubmitReviewResult(
    SubmitReviewResponse? Response,
    Dictionary<string, string[]>? ValidationErrors,
    bool IsNotFound)
{
    public bool IsValid => ValidationErrors is null || ValidationErrors.Count == 0;

    public static SubmitReviewResult Success(SubmitReviewResponse response) =>
        new(response, null, false);

    public static SubmitReviewResult ValidationFailed(Dictionary<string, string[]> errors) =>
        new(null, errors, false);

    public static SubmitReviewResult NotFound() =>
        new(null, null, true);
}
