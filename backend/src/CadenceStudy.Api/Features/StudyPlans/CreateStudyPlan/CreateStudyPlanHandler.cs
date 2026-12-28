using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Infrastructure.Persistence;

namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

public sealed class CreateStudyPlanHandler(
    AppDbContext dbContext,
    IAiStudyProvider aiStudyProvider,
    TimeProvider timeProvider)
{
    public Task<CreateStudyPlanResult> HandleAsync(
        CreateStudyPlanRequest request,
        CancellationToken ct = default) =>
        HandleAsync(request, userId: null, ct);

    public async Task<CreateStudyPlanResult> HandleAsync(
        CreateStudyPlanRequest request,
        Guid? userId,
        CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var errors = CreateStudyPlanValidator.Validate(request, today);
        if (errors.Count > 0)
        {
            return CreateStudyPlanResult.ValidationFailed(errors);
        }

        var trimmedTitle = CadenceStudy.Api.Infrastructure.Security.TextSanitizer.SanitizeSingleLine(
            request.Title, StudyPlan.MaxTitleLength);
        var trimmedPrompt = CadenceStudy.Api.Infrastructure.Security.TextSanitizer.SanitizePlainText(
            request.SubjectPrompt, StudyPlan.MaxSubjectPromptLength);

        IReadOnlyList<GeneratedTopic> sourceTopics;
        if (request.ManualTopics is { Count: > 0 })
        {
            sourceTopics = request.ManualTopics
                .Select(topic => new GeneratedTopic(topic.Title.Trim(), topic.Summary.Trim()))
                .ToList();
        }
        else
        {
            sourceTopics = await aiStudyProvider.GenerateTopicsAsync(
                trimmedPrompt,
                request.TargetDeadline,
                request.MaxTopics,
                ct);
        }

        var planId = Guid.NewGuid();
        var topics = sourceTopics
            .Select((topic, index) => new StudyTopic
            {
                Id = Guid.NewGuid(),
                StudyPlanId = planId,
                Title = CadenceStudy.Api.Infrastructure.Security.TextSanitizer.SanitizeSingleLine(
                    topic.Title, StudyTopic.MaxTitleLength),
                Summary = CadenceStudy.Api.Infrastructure.Security.TextSanitizer.SanitizePlainText(
                    topic.Summary, StudyTopic.MaxSummaryLength),
                OrderIndex = index + 1,
                Repetitions = 0,
                IntervalDays = 0,
                EaseFactor = StudyTopic.DefaultEaseFactor,
                NextReviewDate = today
            })
            .ToList();

        var concepts = topics
            .Select(t => new StudyConcept
            {
                Id = t.Id,
                StudyPlanId = planId,
                Title = TrimToMaxLength(t.Title, StudyConcept.MaxTitleLength),
                Description = TrimToMaxLength(t.Summary, StudyConcept.MaxDescriptionLength),
                OrderIndex = t.OrderIndex,
                EstimatedMinutes = StudyConcept.DefaultEstimatedMinutes,
                MasteryProbability = StudyConcept.DefaultInitialMastery,
                EaseFactor = StudyConcept.DefaultEaseFactor,
                NextReviewDate = null
            })
            .ToList();

        var plan = new StudyPlan
        {
            Id = planId,
            UserId = userId,
            Title = trimmedTitle,
            Subject = TrimToMaxLength(trimmedPrompt, StudyPlan.MaxSubjectLength),
            Goal = TrimToMaxLength(trimmedPrompt, StudyPlan.MaxGoalLength),
            DailyMinutes = StudyPlan.DefaultDailyMinutes,
            SubjectPrompt = trimmedPrompt,
            TargetDeadline = request.TargetDeadline,
            DailyReviewCap = request.DailyReviewCap,
            CreatedAt = now,
            UpdatedAt = now,
            Topics = topics
        };

        dbContext.StudyPlans.Add(plan);
        dbContext.StudyConcepts.AddRange(concepts);
        await dbContext.SaveChangesAsync(ct);

        var response = new CreateStudyPlanResponse(
            plan.Id,
            plan.Title,
            plan.SubjectPrompt,
            plan.TargetDeadline,
            plan.DailyReviewCap,
            plan.CreatedAt,
            plan.Topics
                .OrderBy(t => t.OrderIndex)
                .Select(t => new CreatedStudyTopicResponse(
                    t.Id,
                    t.Title,
                    t.Summary,
                    t.OrderIndex,
                    t.Repetitions,
                    t.IntervalDays,
                    t.EaseFactor,
                    t.NextReviewDate))
                .ToList());

        return CreateStudyPlanResult.Success(response);
    }

    private static string TrimToMaxLength(string value, int maxLength)
    {
        var trimmed = value.Trim();
        return trimmed.Length <= maxLength ? trimmed : trimmed[..maxLength];
    }
}
