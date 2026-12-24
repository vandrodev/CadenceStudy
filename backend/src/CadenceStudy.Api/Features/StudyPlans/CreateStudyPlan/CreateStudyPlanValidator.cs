using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

public static class CreateStudyPlanValidator
{
    public const int MinMaxTopics = 1;
    public const int MaxMaxTopics = 30;
    public const int DefaultMaxTopics = 8;

    public static Dictionary<string, string[]> Validate(CreateStudyPlanRequest request, DateOnly today)
    {
        var errors = new Dictionary<string, string[]>();

        var title = request.Title?.Trim() ?? string.Empty;
        if (title.Length == 0)
        {
            errors[nameof(request.Title)] = ["Title is required."];
        }
        else if (title.Length > StudyPlan.MaxTitleLength)
        {
            errors[nameof(request.Title)] = [$"Title must not exceed {StudyPlan.MaxTitleLength} characters."];
        }

        var subjectPrompt = request.SubjectPrompt?.Trim() ?? string.Empty;
        if (subjectPrompt.Length == 0)
        {
            errors[nameof(request.SubjectPrompt)] = ["SubjectPrompt is required."];
        }
        else if (subjectPrompt.Length > StudyPlan.MaxSubjectPromptLength)
        {
            errors[nameof(request.SubjectPrompt)] = [$"SubjectPrompt must not exceed {StudyPlan.MaxSubjectPromptLength} characters."];
        }

        if (request.TargetDeadline <= today)
        {
            errors[nameof(request.TargetDeadline)] = ["TargetDeadline must be a future date."];
        }

        if (request.DailyReviewCap is < StudyPlan.MinDailyReviewCap or > StudyPlan.MaxDailyReviewCap)
        {
            errors[nameof(request.DailyReviewCap)] = [$"DailyReviewCap must be between {StudyPlan.MinDailyReviewCap} and {StudyPlan.MaxDailyReviewCap}."];
        }

        if (request.MaxTopics is < MinMaxTopics or > MaxMaxTopics)
        {
            errors[nameof(request.MaxTopics)] = [$"MaxTopics must be between {MinMaxTopics} and {MaxMaxTopics}."];
        }

        if (request.ManualTopics is { Count: > 0 })
        {
            for (var i = 0; i < request.ManualTopics.Count; i++)
            {
                var topic = request.ManualTopics[i];
                var topicTitle = topic?.Title?.Trim() ?? string.Empty;
                var topicSummary = topic?.Summary?.Trim() ?? string.Empty;

                if (topicTitle.Length == 0)
                {
                    errors[$"{nameof(request.ManualTopics)}[{i}].{nameof(ManualTopicRequest.Title)}"] =
                        ["Manual topic title is required."];
                }
                else if (topicTitle.Length > StudyTopic.MaxTitleLength)
                {
                    errors[$"{nameof(request.ManualTopics)}[{i}].{nameof(ManualTopicRequest.Title)}"] =
                        [$"Manual topic title must not exceed {StudyTopic.MaxTitleLength} characters."];
                }

                if (topicSummary.Length == 0)
                {
                    errors[$"{nameof(request.ManualTopics)}[{i}].{nameof(ManualTopicRequest.Summary)}"] =
                        ["Manual topic summary is required."];
                }
                else if (topicSummary.Length > StudyTopic.MaxSummaryLength)
                {
                    errors[$"{nameof(request.ManualTopics)}[{i}].{nameof(ManualTopicRequest.Summary)}"] =
                        [$"Manual topic summary must not exceed {StudyTopic.MaxSummaryLength} characters."];
                }
            }
        }

        return errors;
    }
}
