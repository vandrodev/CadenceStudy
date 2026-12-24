using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;

public sealed class ListStudyPlansHandler(
    AppDbContext dbContext,
    TimeProvider timeProvider)
{
    public async Task<ListStudyPlansResponse> HandleAsync(CancellationToken ct = default)
    {
        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);

        var plans = await dbContext.StudyPlans
            .AsNoTracking()
            .Select(plan => new StudyPlanSummaryResponse(
                plan.Id,
                plan.Title,
                plan.SubjectPrompt,
                plan.TargetDeadline,
                plan.DailyReviewCap,
                plan.CreatedAt,
                plan.Topics.Count,
                plan.Topics.Count(topic => topic.NextReviewDate <= today)))
            .ToListAsync(ct);

        // Order in memory because EF Core SQLite does not support ORDER BY on DateTimeOffset without a converter.
        var orderedPlans = plans
            .OrderByDescending(plan => plan.CreatedAt)
            .ToList();

        return new ListStudyPlansResponse(orderedPlans);
    }
}
