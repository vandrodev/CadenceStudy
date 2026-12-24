using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Scheduling;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Reviews.SubmitReview;

public sealed class SubmitReviewHandler(
    AppDbContext dbContext,
    TimeProvider timeProvider)
{
    public async Task<SubmitReviewResult> HandleAsync(
        Guid topicId,
        SubmitReviewRequest request,
        CancellationToken ct = default)
    {
        var errors = SubmitReviewValidator.Validate(request);
        if (errors.Count > 0)
        {
            return SubmitReviewResult.ValidationFailed(errors);
        }

        var topicWithPlan = await (
                from topic in dbContext.StudyTopics
                join plan in dbContext.StudyPlans on topic.StudyPlanId equals plan.Id
                where topic.Id == topicId
                select new
                {
                    Topic = topic,
                    plan.TargetDeadline
                })
            .FirstOrDefaultAsync(ct);

        if (topicWithPlan is null)
        {
            return SubmitReviewResult.NotFound();
        }

        var reviewedAt = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(reviewedAt.UtcDateTime);

        var targetTopic = topicWithPlan.Topic;
        var previousIntervalDays = targetTopic.IntervalDays;
        var previousEaseFactor = targetTopic.EaseFactor;

        var sm2Result = Sm2Scheduler.CalculateNext(
            targetTopic.Repetitions,
            targetTopic.IntervalDays,
            targetTopic.EaseFactor,
            request.QualityScore,
            today,
            topicWithPlan.TargetDeadline);

        targetTopic.Repetitions = sm2Result.Repetitions;
        targetTopic.IntervalDays = sm2Result.IntervalDays;
        targetTopic.EaseFactor = sm2Result.EaseFactor;
        targetTopic.NextReviewDate = sm2Result.NextReviewDate;
        targetTopic.LastReviewedAt = reviewedAt;

        var reviewLog = new ReviewLog
        {
            Id = Guid.NewGuid(),
            StudyTopicId = targetTopic.Id,
            QualityScore = request.QualityScore,
            ReviewedAt = reviewedAt,
            PreviousIntervalDays = previousIntervalDays,
            NewIntervalDays = sm2Result.IntervalDays,
            PreviousEaseFactor = previousEaseFactor,
            NewEaseFactor = sm2Result.EaseFactor
        };

        dbContext.ReviewLogs.Add(reviewLog);
        await dbContext.SaveChangesAsync(ct);

        var response = new SubmitReviewResponse(
            targetTopic.Id,
            targetTopic.StudyPlanId,
            reviewLog.Id,
            reviewLog.QualityScore,
            targetTopic.Repetitions,
            targetTopic.IntervalDays,
            targetTopic.EaseFactor,
            targetTopic.NextReviewDate,
            reviewedAt,
            sm2Result.WasClampedToDeadline);

        return SubmitReviewResult.Success(response);
    }
}
