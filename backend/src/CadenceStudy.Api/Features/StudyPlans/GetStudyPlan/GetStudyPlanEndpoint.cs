using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.StudyPlans.GetStudyPlan;

public sealed record StudyConceptDetailResponse(
    Guid Id,
    string Title,
    string Description,
    int OrderIndex,
    int EstimatedMinutes,
    IReadOnlyList<Guid> PrerequisiteIds,
    double MasteryProbability,
    bool IsMastered,
    DateTimeOffset? MasteredAt,
    int Repetitions,
    int IntervalDays,
    double EaseFactor,
    DateOnly? NextReviewDate,
    DateTimeOffset? LastReviewedAt,
    bool HasLesson,
    int? LessonVersion);

public sealed record StudyPlanDetailResponse(
    Guid Id,
    string Title,
    string Subject,
    string Goal,
    int DailyMinutes,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt,
    IReadOnlyList<StudyConceptDetailResponse> Concepts);

public sealed class GetStudyPlanHandler(AppDbContext dbContext)
{
    public async Task<StudyPlanDetailResponse?> HandleAsync(
        Guid userId,
        Guid planId,
        CancellationToken cancellationToken)
    {
        var plan = await dbContext.StudyPlans
            .AsNoTracking()
            .SingleOrDefaultAsync(p => p.Id == planId && p.UserId == userId, cancellationToken);

        if (plan is null)
        {
            return null;
        }

        var concepts = await dbContext.StudyConcepts
            .AsNoTracking()
            .Include(c => c.Prerequisites)
            .Where(c => c.StudyPlanId == plan.Id)
            .OrderBy(c => c.OrderIndex)
            .ToListAsync(cancellationToken);

        var conceptIds = concepts.Select(c => c.Id).ToList();
        var lessonsByConcept = await dbContext.ConceptLessons
            .AsNoTracking()
            .Where(l => conceptIds.Contains(l.StudyConceptId))
            .Select(l => new { l.StudyConceptId, l.Version })
            .ToDictionaryAsync(l => l.StudyConceptId, l => l.Version, cancellationToken);

        var conceptResponses = concepts.Select(c =>
        {
            var hasLesson = lessonsByConcept.TryGetValue(c.Id, out var lessonVersion);
            return new StudyConceptDetailResponse(
                c.Id,
                c.Title,
                c.Description,
                c.OrderIndex,
                c.EstimatedMinutes,
                c.Prerequisites.Select(p => p.PrerequisiteConceptId).ToList(),
                c.MasteryProbability,
                c.IsMastered,
                c.MasteredAt,
                c.Repetitions,
                c.IntervalDays,
                c.EaseFactor,
                c.NextReviewDate,
                c.LastReviewedAt,
                hasLesson,
                hasLesson ? lessonVersion : null);
        }).ToList();

        return new StudyPlanDetailResponse(
            plan.Id,
            plan.Title,
            plan.Subject,
            plan.Goal,
            plan.DailyMinutes,
            plan.CreatedAt,
            plan.UpdatedAt,
            conceptResponses);
    }
}

public static class GetStudyPlanEndpoint
{
    public static IEndpointRouteBuilder MapGetStudyPlan(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/study-plans/{planId:guid}", async (
            Guid planId,
            CurrentUserAccessor currentUserAccessor,
            GetStudyPlanHandler handler,
            CancellationToken cancellationToken) =>
        {
            var user = currentUserAccessor.GetRequiredUser();
            var plan = await handler.HandleAsync(user.Id, planId, cancellationToken);
            return plan is null ? Results.NotFound() : Results.Ok(plan);
        })
        .RequireAuthorization()
        .WithName("GetStudyPlan")
        .WithTags("StudyPlans")
        .Produces<StudyPlanDetailResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
