using CadenceStudy.Api.Domain.Scheduling;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Reviews.GetDailyQueue;

public sealed class GetDailyQueueHandler(
    AppDbContext dbContext,
    TimeProvider timeProvider)
{
    public async Task<GetDailyQueueResponse?> HandleAsync(
        Guid planId,
        CancellationToken ct = default)
    {
        var plan = await dbContext.StudyPlans
            .AsNoTracking()
            .Include(p => p.Topics)
            .FirstOrDefaultAsync(p => p.Id == planId, ct);

        if (plan is null)
        {
            return null;
        }

        var today = DateOnly.FromDateTime(timeProvider.GetUtcNow().UtcDateTime);
        var queue = DailyQueueSelector.Select(plan.Topics, plan.DailyReviewCap, today);

        var items = queue.Items
            .Select(topic => new DailyQueueItemResponse(
                topic.Id,
                topic.StudyPlanId,
                topic.Title,
                topic.Summary,
                topic.OrderIndex,
                topic.Repetitions,
                topic.IntervalDays,
                topic.EaseFactor,
                topic.NextReviewDate,
                topic.LastReviewedAt))
            .ToList();

        return new GetDailyQueueResponse(
            plan.Id,
            plan.Title,
            plan.TargetDeadline,
            plan.DailyReviewCap,
            queue.TotalDueCount,
            queue.DeferredCount,
            items);
    }
}
