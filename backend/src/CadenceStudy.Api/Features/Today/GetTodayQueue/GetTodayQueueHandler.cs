using CadenceStudy.Api.Domain.Scheduling;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Today.GetTodayQueue;

public sealed class GetTodayQueueHandler(AppDbContext dbContext, TimeProvider timeProvider)
{
    public async Task<TodayQueueResponse?> HandleAsync(
        Guid userId,
        Guid? planId,
        CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var plansQuery = dbContext.StudyPlans
            .AsNoTracking()
            .Where(p => p.UserId == userId);

        if (planId.HasValue)
        {
            plansQuery = plansQuery.Where(p => p.Id == planId.Value);
        }

        var plans = (await plansQuery.ToListAsync(ct))
            .OrderBy(p => p.CreatedAt)
            .ToList();

        if (planId.HasValue && plans.Count == 0)
        {
            return null;
        }

        var planIds = plans.Select(p => p.Id).ToList();
        var concepts = planIds.Count == 0
            ? []
            : await dbContext.StudyConcepts
                .AsNoTracking()
                .Where(c => planIds.Contains(c.StudyPlanId))
                .Include(c => c.Prerequisites)
                .ToListAsync(ct);

        var conceptsByPlan = concepts
            .GroupBy(c => c.StudyPlanId)
            .ToDictionary(g => g.Key, g => (IReadOnlyList<Domain.Entities.StudyConcept>)g.ToList());

        var allConceptIds = concepts.Select(c => c.Id).ToList();

        var conceptsWithLessons = allConceptIds.Count == 0
            ? []
            : (await dbContext.ConceptLessons
                .AsNoTracking()
                .Where(l => allConceptIds.Contains(l.StudyConceptId))
                .Select(l => l.StudyConceptId)
                .ToListAsync(ct))
                .ToHashSet();

        var planTitles = plans.ToDictionary(p => p.Id, p => p.Title);

        TodayQueueResult result;
        if (planId.HasValue)
        {
            var plan = plans[0];
            var planConcepts = conceptsByPlan.GetValueOrDefault(plan.Id, []);
            result = TodayQueueSelector.SelectForPlan(planConcepts, plan.DailyMinutes, today);
        }
        else
        {
            var inputs = plans.Select(p => new TodayQueuePlanInput(
                p.Id,
                p.CreatedAt,
                p.DailyMinutes,
                conceptsByPlan.GetValueOrDefault(p.Id, [])));
            result = TodayQueueSelector.SelectAcrossPlans(inputs, today);
        }

        TodayQueueItemDto MapItem(TodayQueueItem item) => new(
            ConceptId: item.Concept.Id,
            StudyPlanId: item.Concept.StudyPlanId,
            PlanTitle: planTitles.GetValueOrDefault(item.Concept.StudyPlanId, string.Empty),
            Title: item.Concept.Title,
            Description: item.Concept.Description,
            OrderIndex: item.Concept.OrderIndex,
            EstimatedDurationMinutes: item.EstimatedDurationMinutes,
            IsReview: item.IsReview,
            MasteryProbability: item.Concept.MasteryProbability,
            IsMastered: item.Concept.IsMastered,
            NextReviewDate: item.Concept.NextReviewDate,
            EaseFactor: item.Concept.EaseFactor,
            HasLesson: conceptsWithLessons.Contains(item.Concept.Id));

        return new TodayQueueResponse(
            Date: today,
            PlanId: planId,
            DueReviews: result.DueReviews.Select(MapItem).ToList(),
            NewConcepts: result.NewConcepts.Select(MapItem).ToList(),
            TotalDueReviewsCount: result.TotalDueReviewsCount,
            DeferredReviewsCount: result.DeferredReviewsCount,
            EstimatedTotalMinutes: result.EstimatedTotalMinutes,
            RemainingDailyMinutes: result.RemainingDailyMinutes);
    }
}
