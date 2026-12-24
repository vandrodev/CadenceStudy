using CadenceStudy.Api.Domain.Scheduling;

namespace CadenceStudy.Api.Features.Reviews.SubmitReview;

public static class SubmitReviewValidator
{
    public static Dictionary<string, string[]> Validate(SubmitReviewRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request.QualityScore is < Sm2Scheduler.MinQualityScore or > Sm2Scheduler.MaxQualityScore)
        {
            errors[nameof(request.QualityScore)] =
                [$"QualityScore must be between {Sm2Scheduler.MinQualityScore} and {Sm2Scheduler.MaxQualityScore}."];
        }

        return errors;
    }
}
