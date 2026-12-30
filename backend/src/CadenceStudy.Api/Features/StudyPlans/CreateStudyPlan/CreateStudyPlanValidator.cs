using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Security;

namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

public static class CreateStudyPlanValidator
{
    public static Dictionary<string, string[]> Validate(CreateStudyPlanRequest request)
    {
        var errors = new Dictionary<string, string[]>();

        var subject = request.Subject?.Trim() ?? string.Empty;
        if (subject.Length == 0)
        {
            errors[nameof(request.Subject)] = ["Subject is required."];
        }
        else if (subject.Length > StudyPlan.MaxSubjectLength)
        {
            errors[nameof(request.Subject)] = [$"Subject must not exceed {StudyPlan.MaxSubjectLength} characters."];
        }

        var goal = request.Goal?.Trim() ?? string.Empty;
        if (goal.Length == 0)
        {
            errors[nameof(request.Goal)] = ["Goal is required."];
        }
        else if (goal.Length > StudyPlan.MaxGoalLength)
        {
            errors[nameof(request.Goal)] = [$"Goal must not exceed {StudyPlan.MaxGoalLength} characters."];
        }

        if (request.DailyMinutes is < StudyPlan.MinDailyMinutes or > StudyPlan.MaxDailyMinutes)
        {
            errors[nameof(request.DailyMinutes)] =
                [$"DailyMinutes must be between {StudyPlan.MinDailyMinutes} and {StudyPlan.MaxDailyMinutes}."];
        }

        if (!string.IsNullOrWhiteSpace(request.Title) && request.Title.Trim().Length > StudyPlan.MaxTitleLength)
        {
            errors[nameof(request.Title)] = [$"Title must not exceed {StudyPlan.MaxTitleLength} characters."];
        }

        return errors;
    }

    public static string ResolveTitle(string? requestedTitle, string sanitizedSubject)
    {
        var sanitizedTitle = TextSanitizer.SanitizeSingleLine(requestedTitle, StudyPlan.MaxTitleLength);
        if (!string.IsNullOrWhiteSpace(sanitizedTitle))
        {
            return sanitizedTitle;
        }

        return sanitizedSubject.Length <= StudyPlan.MaxTitleLength
            ? sanitizedSubject
            : sanitizedSubject[..StudyPlan.MaxTitleLength].TrimEnd();
    }
}
