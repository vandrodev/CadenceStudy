using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;

public sealed class ListStudyPlansHandler(
    AppDbContext dbContext,
    TimeProvider timeProvider)
{
    public async Task<ListStudyPlansResponse> HandleAsync(Guid userId, CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var plans = await dbContext.StudyPlans
            .AsNoTracking()
            .Where(plan => plan.UserId == userId)
            .Select(plan => new
            {
                plan.Id,
                plan.Title,
                plan.Subject,
                plan.Goal,
                plan.DailyMinutes,
                plan.CreatedAt,
                plan.UpdatedAt
            })
            .ToListAsync(ct);

        var planIds = plans.Select(p => p.Id).ToList();
        var concepts = await dbContext.StudyConcepts
            .AsNoTracking()
            .Where(c => planIds.Contains(c.StudyPlanId))
            .Select(c => new
            {
                c.StudyPlanId,
                c.IsMastered,
                c.NextReviewDate
            })
            .ToListAsync(ct);

        var statsByPlan = concepts
            .GroupBy(c => c.StudyPlanId)
            .ToDictionary(
                g => g.Key,
                g => (
                    ConceptCount: g.Count(),
                    MasteredCount: g.Count(c => c.IsMastered),
                    DueReviewCount: g.Count(c => c.NextReviewDate != null && c.NextReviewDate <= today)));

        // Order in memory because EF Core SQLite does not support ORDER BY on DateTimeOffset without a converter.
        var orderedPlans = plans
            .OrderByDescending(plan => plan.CreatedAt)
            .Select(plan =>
            {
                statsByPlan.TryGetValue(plan.Id, out var stats);
                return new StudyPlanSummaryResponse(
                    plan.Id,
                    plan.Title,
                    plan.Subject,
                    plan.Goal,
                    plan.DailyMinutes,
                    plan.CreatedAt,
                    plan.UpdatedAt,
                    stats.ConceptCount,
                    stats.MasteredCount,
                    stats.DueReviewCount);
            })
            .ToList();

        return new ListStudyPlansResponse(orderedPlans);
    }
}
