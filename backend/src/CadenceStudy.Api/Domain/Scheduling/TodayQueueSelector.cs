using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;

namespace CadenceStudy.Api.Domain.Scheduling;

public sealed record TodayQueuePlanInput(
    Guid PlanId,
    DateTimeOffset CreatedAt,
    int DailyMinutes,
    IReadOnlyList<StudyConcept> Concepts);

public sealed record TodayQueueItem(
    StudyConcept Concept,
    int EstimatedDurationMinutes,
    bool IsReview);

public sealed record TodayQueueResult(
    IReadOnlyList<TodayQueueItem> DueReviews,
    IReadOnlyList<TodayQueueItem> NewConcepts,
    int TotalDueReviewsCount,
    int DeferredReviewsCount,
    int EstimatedTotalMinutes,
    int RemainingDailyMinutes);

public static class TodayQueueSelector
{
    public static TodayQueueResult SelectForPlan(
        IEnumerable<StudyConcept> concepts,
        int dailyMinutes,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(concepts);
        ArgumentOutOfRangeException.ThrowIfLessThan(dailyMinutes, 1);

        var conceptList = concepts.ToList();
        var conceptMap = conceptList.ToDictionary(c => c.Id);

        var eligibleReviews = conceptList
            .Where(c => c.NextReviewDate.HasValue && c.NextReviewDate.Value <= today)
            .OrderBy(c => c.MasteryProbability)
            .ThenBy(c => c.NextReviewDate!.Value)
            .ThenBy(c => c.EaseFactor)
            .ThenBy(c => c.OrderIndex)
            .Select(c => new TodayQueueItem(c, EstimateReviewMinutes(c.EstimatedMinutes), IsReview: true))
            .ToList();

        var eligibleNew = conceptList
            .Where(c => !c.NextReviewDate.HasValue && ArePrerequisitesUnlocked(c, conceptMap))
            .OrderBy(c => c.OrderIndex)
            .Select(c => new TodayQueueItem(c, c.EstimatedMinutes, IsReview: false))
            .ToList();

        var selectedReviews = new List<TodayQueueItem>();
        var selectedNew = new List<TodayQueueItem>();
        var remainingMinutes = dailyMinutes;
        var usedMinutes = 0;

        foreach (var review in eligibleReviews)
        {
            if (review.EstimatedDurationMinutes <= remainingMinutes ||
                (selectedReviews.Count == 0 && selectedNew.Count == 0))
            {
                selectedReviews.Add(review);
                usedMinutes += review.EstimatedDurationMinutes;
                remainingMinutes = Math.Max(0, dailyMinutes - usedMinutes);
            }
        }

        foreach (var newConcept in eligibleNew)
        {
            if (newConcept.EstimatedDurationMinutes <= remainingMinutes ||
                (selectedReviews.Count == 0 && selectedNew.Count == 0))
            {
                selectedNew.Add(newConcept);
                usedMinutes += newConcept.EstimatedDurationMinutes;
                remainingMinutes = Math.Max(0, dailyMinutes - usedMinutes);
            }
        }

        var totalDueReviewsCount = eligibleReviews.Count;
        var deferredReviewsCount = Math.Max(0, totalDueReviewsCount - selectedReviews.Count);

        return new TodayQueueResult(
            DueReviews: selectedReviews,
            NewConcepts: selectedNew,
            TotalDueReviewsCount: totalDueReviewsCount,
            DeferredReviewsCount: deferredReviewsCount,
            EstimatedTotalMinutes: usedMinutes,
            RemainingDailyMinutes: Math.Max(0, dailyMinutes - usedMinutes));
    }

    public static TodayQueueResult SelectAcrossPlans(
        IEnumerable<TodayQueuePlanInput> plans,
        DateOnly today)
    {
        ArgumentNullException.ThrowIfNull(plans);

        var planList = plans.ToList();
        var planCreatedAt = planList.ToDictionary(p => p.PlanId, p => p.CreatedAt);

        var dueReviews = new List<TodayQueueItem>();
        var newConcepts = new List<TodayQueueItem>();
        var totalDueReviewsCount = 0;
        var deferredReviewsCount = 0;
        var estimatedTotalMinutes = 0;
        var remainingDailyMinutes = 0;

        foreach (var plan in planList)
        {
            var result = SelectForPlan(plan.Concepts, plan.DailyMinutes, today);
            dueReviews.AddRange(result.DueReviews);
            newConcepts.AddRange(result.NewConcepts);
            totalDueReviewsCount += result.TotalDueReviewsCount;
            deferredReviewsCount += result.DeferredReviewsCount;
            estimatedTotalMinutes += result.EstimatedTotalMinutes;
            remainingDailyMinutes += result.RemainingDailyMinutes;
        }

        var orderedReviews = dueReviews
            .OrderBy(item => item.Concept.MasteryProbability)
            .ThenBy(item => item.Concept.NextReviewDate!.Value)
            .ThenBy(item => item.Concept.EaseFactor)
            .ThenBy(item => item.Concept.OrderIndex)
            .ToList();

        var orderedNew = newConcepts
            .OrderBy(item => planCreatedAt[item.Concept.StudyPlanId])
            .ThenBy(item => item.Concept.OrderIndex)
            .ToList();

        return new TodayQueueResult(
            DueReviews: orderedReviews,
            NewConcepts: orderedNew,
            TotalDueReviewsCount: totalDueReviewsCount,
            DeferredReviewsCount: deferredReviewsCount,
            EstimatedTotalMinutes: estimatedTotalMinutes,
            RemainingDailyMinutes: remainingDailyMinutes);
    }

    public static int EstimateReviewMinutes(int conceptEstimatedMinutes) =>
        Math.Max(5, (int)Math.Ceiling(conceptEstimatedMinutes * 0.5));

    private static bool ArePrerequisitesUnlocked(
        StudyConcept concept,
        Dictionary<Guid, StudyConcept> conceptMap)
    {
        foreach (var edge in concept.Prerequisites)
        {
            if (!conceptMap.TryGetValue(edge.PrerequisiteConceptId, out var prereq))
            {
                return false;
            }

            if (!prereq.LastReviewedAt.HasValue ||
                prereq.MasteryProbability < MasteryEvaluator.PrerequisiteUnlockThreshold)
            {
                return false;
            }
        }

        return true;
    }
}
