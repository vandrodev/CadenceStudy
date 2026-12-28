using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Lessons.GetConceptLesson;

public sealed record ConceptLessonResponse(
    Guid Id,
    Guid StudyConceptId,
    int Version,
    string Explanation,
    string Example,
    IReadOnlyList<string> CommonMistakes,
    string Summary,
    string ModelUsed,
    DateTimeOffset GeneratedAt)
{
    public static ConceptLessonResponse FromEntity(ConceptLesson lesson) => new(
        Id: lesson.Id,
        StudyConceptId: lesson.StudyConceptId,
        Version: lesson.Version,
        Explanation: lesson.Explanation,
        Example: lesson.Example,
        CommonMistakes: lesson.CommonMistakes,
        Summary: lesson.Summary,
        ModelUsed: lesson.ModelUsed,
        GeneratedAt: lesson.GeneratedAt);
}

public sealed class GetConceptLessonHandler(AppDbContext dbContext)
{
    public async Task<ConceptLessonResponse?> HandleAsync(
        Guid userId,
        Guid conceptId,
        CancellationToken ct = default)
    {
        var lesson = await (
            from l in dbContext.ConceptLessons.AsNoTracking()
            join c in dbContext.StudyConcepts.AsNoTracking() on l.StudyConceptId equals c.Id
            join p in dbContext.StudyPlans.AsNoTracking() on c.StudyPlanId equals p.Id
            where c.Id == conceptId && p.UserId == userId
            select l)
            .SingleOrDefaultAsync(ct);

        return lesson is null ? null : ConceptLessonResponse.FromEntity(lesson);
    }
}

public static class GetConceptLessonEndpoint
{
    public static IEndpointRouteBuilder MapGetConceptLesson(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/concepts/{conceptId:guid}/lesson", async (
            Guid conceptId,
            CurrentUserAccessor currentUser,
            GetConceptLessonHandler handler,
            CancellationToken ct) =>
        {
            var userId = currentUser.User?.Id;
            if (!userId.HasValue)
            {
                return Results.Unauthorized();
            }

            var lesson = await handler.HandleAsync(userId.Value, conceptId, ct);
            return lesson is null ? Results.NotFound() : Results.Ok(lesson);
        })
        .RequireAuthorization()
        .WithName("GetConceptLesson")
        .WithTags("Lessons")
        .Produces<ConceptLessonResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }
}
