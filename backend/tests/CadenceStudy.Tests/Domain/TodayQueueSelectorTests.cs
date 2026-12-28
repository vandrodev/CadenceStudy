using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Scheduling;

namespace CadenceStudy.Tests.Domain;

public class TodayQueueSelectorTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Fact]
    public void SelectForPlan_ReturnsDueReviewsBeforeUnlockedNewConcepts()
    {
        var planId = Guid.NewGuid();
        var prereq = CreateConcept(planId, "Prereq", 1, 10, mastery: 0.65, nextReviewDate: Today.AddDays(3), lastReviewedAt: TodayOffset(-1));
        var dueMastered = CreateConcept(planId, "Due Mastered", 2, 10, mastery: 0.96, isMastered: true, nextReviewDate: Today, lastReviewedAt: TodayOffset(-10));
        var dueWeak = CreateConcept(planId, "Due Weak", 3, 10, mastery: 0.30, nextReviewDate: Today, lastReviewedAt: TodayOffset(-2));
        var unlockedNew = CreateConcept(planId, "Unlocked New", 4, 10, prereqIds: [prereq.Id]);
        var lockedNew = CreateConcept(planId, "Locked New", 5, 10, prereqIds: [dueWeak.Id]);

        var result = TodayQueueSelector.SelectForPlan(
            [prereq, dueMastered, dueWeak, unlockedNew, lockedNew],
            dailyMinutes: 30,
            today: Today);

        Assert.Equal(2, result.TotalDueReviewsCount);
        Assert.Equal(0, result.DeferredReviewsCount);
        Assert.Equal(["Due Weak", "Due Mastered"], result.DueReviews.Select(x => x.Concept.Title));
        Assert.Equal(["Unlocked New"], result.NewConcepts.Select(x => x.Concept.Title));
        Assert.Equal(20, result.EstimatedTotalMinutes);
        Assert.Equal(10, result.RemainingDailyMinutes);
    }

    [Fact]
    public void SelectForPlan_AlwaysIncludesAtLeastOneItemWhenEligibleItemExceedsBudget()
    {
        var planId = Guid.NewGuid();
        var longReview = CreateConcept(planId, "Long Review", 1, 60, mastery: 0.40, nextReviewDate: Today, lastReviewedAt: TodayOffset(-1));
        var secondReview = CreateConcept(planId, "Second Review", 2, 10, mastery: 0.50, nextReviewDate: Today, lastReviewedAt: TodayOffset(-1));

        var result = TodayQueueSelector.SelectForPlan([longReview, secondReview], dailyMinutes: 15, today: Today);

        Assert.Single(result.DueReviews);
        Assert.Equal("Long Review", result.DueReviews[0].Concept.Title);
        Assert.Equal(1, result.DeferredReviewsCount);
        Assert.Equal(0, result.RemainingDailyMinutes);
    }

    [Fact]
    public void SelectForPlan_DoesNotUnlockNewConceptWhenPrereqMasteryBelowThreshold()
    {
        var planId = Guid.NewGuid();
        var prereq = CreateConcept(planId, "Prereq", 1, 10, mastery: 0.59, nextReviewDate: Today.AddDays(1), lastReviewedAt: TodayOffset(-1));
        var nextConcept = CreateConcept(planId, "Locked", 2, 10, prereqIds: [prereq.Id]);

        var result = TodayQueueSelector.SelectForPlan([prereq, nextConcept], dailyMinutes: 30, today: Today);

        Assert.Empty(result.DueReviews);
        Assert.Empty(result.NewConcepts);
    }

    [Fact]
    public void SelectAcrossPlans_AppliesBudgetsPerPlanAndConsolidatesReviewsBeforeNew()
    {
        var plan1Id = Guid.NewGuid();
        var plan2Id = Guid.NewGuid();

        var p1Review = CreateConcept(plan1Id, "P1 Review", 1, 20, mastery: 0.70, nextReviewDate: Today, lastReviewedAt: TodayOffset(-1));
        var p1New = CreateConcept(plan1Id, "P1 New", 2, 10);

        var p2Review = CreateConcept(plan2Id, "P2 Weak Review", 1, 20, mastery: 0.25, nextReviewDate: Today, lastReviewedAt: TodayOffset(-1));
        var p2New = CreateConcept(plan2Id, "P2 New", 2, 10);

        var result = TodayQueueSelector.SelectAcrossPlans(
        [
            new TodayQueuePlanInput(plan1Id, TodayOffset(-5), 25, [p1Review, p1New]),
            new TodayQueuePlanInput(plan2Id, TodayOffset(-2), 25, [p2Review, p2New])
        ], today: Today);

        Assert.Equal(["P2 Weak Review", "P1 Review"], result.DueReviews.Select(x => x.Concept.Title));
        Assert.Equal(["P1 New", "P2 New"], result.NewConcepts.Select(x => x.Concept.Title));
        Assert.Equal(40, result.EstimatedTotalMinutes);
        Assert.Equal(10, result.RemainingDailyMinutes);
    }

    private static DateTimeOffset TodayOffset(int days) =>
        new(Today.AddDays(days).ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero);

    private static StudyConcept CreateConcept(
        Guid planId,
        string title,
        int orderIndex,
        int estimatedMinutes,
        double mastery = 0.50,
        bool isMastered = false,
        DateOnly? nextReviewDate = null,
        DateTimeOffset? lastReviewedAt = null,
        Guid[]? prereqIds = null)
    {
        var id = Guid.NewGuid();
        return new StudyConcept
        {
            Id = id,
            StudyPlanId = planId,
            Title = title,
            Description = $"Description for {title}",
            OrderIndex = orderIndex,
            EstimatedMinutes = estimatedMinutes,
            MasteryProbability = mastery,
            IsMastered = isMastered,
            NextReviewDate = nextReviewDate,
            LastReviewedAt = lastReviewedAt,
            Prerequisites = prereqIds?
                .Select(pid => new ConceptPrerequisite { ConceptId = id, PrerequisiteConceptId = pid })
                .ToList() ?? []
        };
    }
}
