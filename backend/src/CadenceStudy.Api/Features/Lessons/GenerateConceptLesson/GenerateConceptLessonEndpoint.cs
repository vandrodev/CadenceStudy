using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Features.Lessons.GetConceptLesson;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Lessons.GenerateConceptLesson;

public sealed record GenerateConceptLessonRequest(bool Regenerate = false);

public enum GenerateLessonStatus
{
    Ok,
    NotFound,
    AiPaused,
    LimitExceeded,
    InvalidAiOutput
}

public sealed record GenerateLessonResult(
    GenerateLessonStatus Status,
    ConceptLessonResponse? Lesson = null,
    AiReservationResult? Reservation = null,
    string? Error = null);

public sealed class GenerateConceptLessonHandler(
    AppDbContext dbContext,
    IAiStudyProvider aiProvider,
    AiQuotaService aiQuotaService,
    TimeProvider timeProvider)
{
    private const int EstimatedInputTokens = 350;
    private const int EstimatedOutputTokens = 1200;

    public async Task<GenerateLessonResult> HandleAsync(
        User user,
        Guid conceptId,
        bool regenerate,
        CancellationToken ct = default)
    {
        var ownedConcept = await (
            from c in dbContext.StudyConcepts.AsNoTracking()
            join p in dbContext.StudyPlans.AsNoTracking() on c.StudyPlanId equals p.Id
            where c.Id == conceptId && p.UserId == user.Id
            select new
            {
                ConceptId = c.Id,
                c.Title,
                c.Description,
                p.Subject,
                p.Goal
            })
            .SingleOrDefaultAsync(ct);

        if (ownedConcept is null)
        {
            return new GenerateLessonResult(GenerateLessonStatus.NotFound);
        }

        var existingLesson = await dbContext.ConceptLessons
            .SingleOrDefaultAsync(l => l.StudyConceptId == conceptId, ct);

        if (existingLesson is not null && !regenerate)
        {
            // Idempotent return with zero AI cost.
            return new GenerateLessonResult(
                GenerateLessonStatus.Ok,
                Lesson: ConceptLessonResponse.FromEntity(existingLesson));
        }

        var reservation = await aiQuotaService.TryReserveAsync(
            user,
            AiOperationType.GenerateLesson,
            EstimatedInputTokens,
            EstimatedOutputTokens,
            ct);

        if (reservation.Status == AiReservationStatus.Paused)
        {
            return new GenerateLessonResult(GenerateLessonStatus.AiPaused, Reservation: reservation);
        }

        if (reservation.Status == AiReservationStatus.LimitExceeded)
        {
            return new GenerateLessonResult(GenerateLessonStatus.LimitExceeded, Reservation: reservation);
        }

        var reservationId = reservation.ReservationId!.Value;
        AiGenerationResult<GeneratedLessonDraft> aiResult;
        try
        {
            aiResult = await aiProvider.GenerateLessonAsync(
                ownedConcept.Subject,
                ownedConcept.Goal,
                ownedConcept.Title,
                ownedConcept.Description,
                ct);
        }
        catch (Exception)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            throw;
        }

        var draft = aiResult.Data;
        var explanation = TextSanitizer.SanitizePlainText(draft.Explanation, ConceptLesson.MaxExplanationLength);
        var example = TextSanitizer.SanitizePlainText(draft.Example, ConceptLesson.MaxExampleLength);
        var summary = TextSanitizer.SanitizePlainText(draft.Summary, ConceptLesson.MaxSummaryLength);
        var commonMistakes = (draft.CommonMistakes ?? [])
            .Select(m => TextSanitizer.SanitizeSingleLine(m, 500))
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Take(ConceptLesson.MaxCommonMistakesCount)
            .ToList();

        // Enforce total length cap for CommonMistakes.
        var totalMistakesLength = 0;
        var boundedMistakes = new List<string>();
        foreach (var mistake in commonMistakes)
        {
            if (totalMistakesLength + mistake.Length > ConceptLesson.MaxCommonMistakesTotalLength)
            {
                break;
            }
            boundedMistakes.Add(mistake);
            totalMistakesLength += mistake.Length;
        }

        if (string.IsNullOrWhiteSpace(explanation) ||
            string.IsNullOrWhiteSpace(example) ||
            string.IsNullOrWhiteSpace(summary) ||
            boundedMistakes.Count < ConceptLesson.MinCommonMistakesCount)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            return new GenerateLessonResult(
                GenerateLessonStatus.InvalidAiOutput,
                Error: "Generated lesson is missing required sections (Explanation, Example, 2-5 CommonMistakes, Summary).");
        }

        var modelUsed = TextSanitizer.SanitizeSingleLine(aiResult.Model, ConceptLesson.MaxModelUsedLength);
        if (string.IsNullOrWhiteSpace(modelUsed))
        {
            modelUsed = "unknown";
        }

        var now = timeProvider.GetUtcNow();
        if (existingLesson is not null)
        {
            // Explicit regeneration updates in place, incrementing Version while preserving Id and historical attempts.
            existingLesson.Version += 1;
            existingLesson.Explanation = explanation;
            existingLesson.Example = example;
            existingLesson.CommonMistakes = boundedMistakes;
            existingLesson.Summary = summary;
            existingLesson.ModelUsed = modelUsed;
            existingLesson.GeneratedAt = now;
        }
        else
        {
            existingLesson = new ConceptLesson
            {
                Id = Guid.NewGuid(),
                StudyConceptId = conceptId,
                Version = 1,
                Explanation = explanation,
                Example = example,
                CommonMistakes = boundedMistakes,
                Summary = summary,
                ModelUsed = modelUsed,
                GeneratedAt = now
            };
            dbContext.ConceptLessons.Add(existingLesson);
        }

        await dbContext.SaveChangesAsync(ct);
        await aiQuotaService.ReconcileSuccessAsync(
            reservationId,
            aiResult.InputTokens,
            aiResult.OutputTokens,
            modelUsed,
            ct);

        return new GenerateLessonResult(
            GenerateLessonStatus.Ok,
            Lesson: ConceptLessonResponse.FromEntity(existingLesson));
    }
}

public static class GenerateConceptLessonEndpoint
{
    public static IEndpointRouteBuilder MapGenerateConceptLesson(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/concepts/{conceptId:guid}/lesson", async (
            Guid conceptId,
            GenerateConceptLessonRequest? request,
            HttpResponse response,
            CurrentUserAccessor currentUser,
            GenerateConceptLessonHandler handler,
            CancellationToken ct) =>
        {
            var user = currentUser.User;
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(user, conceptId, request?.Regenerate ?? false, ct);
            return result.Status switch
            {
                GenerateLessonStatus.Ok => Results.Ok(result.Lesson),
                GenerateLessonStatus.NotFound => Results.NotFound(),
                GenerateLessonStatus.AiPaused => LimitProblemResults.AiPaused(result.Reservation?.Reason),
                GenerateLessonStatus.LimitExceeded => LimitProblemResults.TooManyRequests(response, result.Reservation!),
                GenerateLessonStatus.InvalidAiOutput => Results.Problem(
                    statusCode: StatusCodes.Status502BadGateway,
                    title: "Invalid AI lesson response",
                    detail: result.Error),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            };
        })
        .RequireAuthorization()
        .WithName("GenerateConceptLesson")
        .WithTags("Lessons")
        .Produces<ConceptLessonResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status429TooManyRequests)
        .Produces(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }
}
