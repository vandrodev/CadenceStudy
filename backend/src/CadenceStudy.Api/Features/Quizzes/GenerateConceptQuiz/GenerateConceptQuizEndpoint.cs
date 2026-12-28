using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;
using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Quizzes.GenerateConceptQuiz;

public sealed record GenerateConceptQuizRequest(int QuestionCount = 3);

public sealed record QuizQuestionItemDto(
    Guid Id,
    int OrderIndex,
    string QuestionText,
    IReadOnlyList<string> Options,
    string RelatedSection);

public sealed record GenerateConceptQuizResponse(
    Guid QuizSessionId,
    Guid StudyConceptId,
    Guid ConceptLessonId,
    int LessonVersion,
    string Status,
    DateTimeOffset CreatedAt,
    IReadOnlyList<QuizQuestionItemDto> Questions);

public enum GenerateQuizStatus
{
    Ok,
    NotFound,
    ValidationError,
    AiPaused,
    LimitExceeded,
    InvalidAiOutput
}

public sealed record GenerateQuizResult(
    GenerateQuizStatus Status,
    GenerateConceptQuizResponse? Quiz = null,
    AiReservationResult? Reservation = null,
    string? Error = null);

public sealed class GenerateConceptQuizHandler(
    AppDbContext dbContext,
    IAiStudyProvider aiProvider,
    AiQuotaService aiQuotaService,
    TimeProvider timeProvider)
{
    public const int MinQuestionCount = 1;
    public const int MaxQuestionCount = 5;
    public const int DefaultQuestionCount = 3;
    private const int EstimatedInputTokens = 550;
    private const int EstimatedOutputTokensPerQuestion = 260;

    public async Task<GenerateQuizResult> HandleAsync(
        User user,
        Guid conceptId,
        int questionCount,
        CancellationToken ct = default)
    {
        if (questionCount < MinQuestionCount || questionCount > MaxQuestionCount)
        {
            return new GenerateQuizResult(
                GenerateQuizStatus.ValidationError,
                Error: $"questionCount must be between {MinQuestionCount} and {MaxQuestionCount}.");
        }

        var ownedConcept = await (
            from c in dbContext.StudyConcepts.AsNoTracking()
            join p in dbContext.StudyPlans.AsNoTracking() on c.StudyPlanId equals p.Id
            where c.Id == conceptId && p.UserId == user.Id
            select new { c.Id, c.Title })
            .SingleOrDefaultAsync(ct);

        if (ownedConcept is null)
        {
            return new GenerateQuizResult(GenerateQuizStatus.NotFound);
        }

        var lesson = await dbContext.ConceptLessons
            .AsNoTracking()
            .SingleOrDefaultAsync(l => l.StudyConceptId == conceptId, ct);

        if (lesson is null)
        {
            return new GenerateQuizResult(
                GenerateQuizStatus.ValidationError,
                Error: "Generate a lesson for this concept before starting a quiz.");
        }

        // Exclude previously answered, contested, or outdated-LessonVersion question hashes where possible.
        var attemptedHashes = await dbContext.QuizAttempts
            .AsNoTracking()
            .Where(a => a.UserId == user.Id && a.StudyConceptId == conceptId)
            .Select(a => a.QuestionHash)
            .ToListAsync(ct);

        var contestedOrOutdatedHashes = await dbContext.QuizQuestions
            .AsNoTracking()
            .Where(q => q.StudyConceptId == conceptId && (q.IsContested || q.LessonVersion != lesson.Version))
            .Select(q => q.QuestionHash)
            .ToListAsync(ct);

        var excludedHashes = new HashSet<string>(
            attemptedHashes.Concat(contestedOrOutdatedHashes),
            StringComparer.OrdinalIgnoreCase);

        var reservation = await aiQuotaService.TryReserveAsync(
            user,
            AiOperationType.GenerateQuiz,
            EstimatedInputTokens,
            EstimatedOutputTokensPerQuestion * questionCount,
            ct);

        if (reservation.Status == AiReservationStatus.Paused)
        {
            return new GenerateQuizResult(GenerateQuizStatus.AiPaused, Reservation: reservation);
        }

        if (reservation.Status == AiReservationStatus.LimitExceeded)
        {
            return new GenerateQuizResult(GenerateQuizStatus.LimitExceeded, Reservation: reservation);
        }

        var reservationId = reservation.ReservationId!.Value;
        AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>> aiResult;
        try
        {
            aiResult = await aiProvider.GenerateGroundedQuizAsync(
                ownedConcept.Title,
                lesson,
                questionCount,
                excludedHashes,
                ct);
        }
        catch (Exception)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            throw;
        }

        var now = timeProvider.GetUtcNow();
        var persistedQuestions = new List<ConceptQuizQuestion>();

        foreach (var draft in (aiResult.Data ?? []).Take(questionCount))
        {
            var questionText = TextSanitizer.SanitizeSingleLine(draft.QuestionText, ConceptQuizQuestion.MaxQuestionTextLength);
            var explanation = TextSanitizer.SanitizePlainText(draft.Explanation, ConceptQuizQuestion.MaxExplanationLength);
            var options = (draft.Options ?? [])
                .Select(o => TextSanitizer.SanitizeSingleLine(o, ConceptQuizQuestion.MaxOptionLength))
                .ToList();

            if (string.IsNullOrWhiteSpace(questionText) ||
                string.IsNullOrWhiteSpace(explanation) ||
                options.Count != ConceptQuizQuestion.RequiredOptionsCount ||
                options.Any(string.IsNullOrWhiteSpace) ||
                options.Distinct(StringComparer.OrdinalIgnoreCase).Count() != ConceptQuizQuestion.RequiredOptionsCount ||
                draft.CorrectOptionIndex is < 0 or > 3)
            {
                continue;
            }

            var section = Enum.IsDefined(draft.RelatedSection)
                ? draft.RelatedSection
                : LessonSection.Explanation;

            var sanitizedCandidateExcerpt = TextSanitizer.SanitizePlainText(
                draft.RelatedExcerpt,
                ConceptQuizQuestion.MaxRelatedExcerptLength);

            var groundedExcerpt = LessonExcerptGrounder.GroundExcerpt(
                lesson,
                section,
                sanitizedCandidateExcerpt);

            persistedQuestions.Add(new ConceptQuizQuestion
            {
                Id = Guid.NewGuid(),
                StudyConceptId = conceptId,
                ConceptLessonId = lesson.Id,
                LessonVersion = lesson.Version,
                QuestionText = questionText,
                QuestionHash = MasteryEvaluator.ComputeQuestionHash(questionText),
                Options = options,
                CorrectOptionIndex = draft.CorrectOptionIndex,
                Explanation = explanation,
                RelatedSection = section,
                RelatedExcerpt = TextSanitizer.SanitizePlainText(groundedExcerpt, ConceptQuizQuestion.MaxRelatedExcerptLength),
                IsContested = false,
                CreatedAt = now
            });
        }

        if (persistedQuestions.Count == 0)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            return new GenerateQuizResult(
                GenerateQuizStatus.InvalidAiOutput,
                Error: "AI provider did not return any valid grounded quiz questions.");
        }

        var sessionId = Guid.NewGuid();
        var session = new QuizSession
        {
            Id = sessionId,
            UserId = user.Id,
            StudyConceptId = conceptId,
            ConceptLessonId = lesson.Id,
            LessonVersion = lesson.Version,
            Status = QuizSessionStatus.InProgress,
            CreatedAt = now,
            Questions = persistedQuestions
                .Select((q, index) => new QuizSessionQuestion
                {
                    QuizSessionId = sessionId,
                    QuizQuestionId = q.Id,
                    OrderIndex = index + 1
                })
                .ToList()
        };

        dbContext.QuizQuestions.AddRange(persistedQuestions);
        dbContext.QuizSessions.Add(session);
        await dbContext.SaveChangesAsync(ct);

        await aiQuotaService.ReconcileSuccessAsync(
            reservationId,
            aiResult.InputTokens,
            aiResult.OutputTokens,
            aiResult.Model,
            ct);

        var response = new GenerateConceptQuizResponse(
            QuizSessionId: session.Id,
            StudyConceptId: session.StudyConceptId,
            ConceptLessonId: session.ConceptLessonId,
            LessonVersion: session.LessonVersion,
            Status: session.Status.ToString(),
            CreatedAt: session.CreatedAt,
            Questions: persistedQuestions
                .Select((q, index) => new QuizQuestionItemDto(
                    Id: q.Id,
                    OrderIndex: index + 1,
                    QuestionText: q.QuestionText,
                    Options: q.Options,
                    RelatedSection: q.RelatedSection.ToString()))
                .ToList());

        return new GenerateQuizResult(GenerateQuizStatus.Ok, Quiz: response);
    }
}

public static class GenerateConceptQuizEndpoint
{
    public static IEndpointRouteBuilder MapGenerateConceptQuiz(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/concepts/{conceptId:guid}/quiz", async (
            Guid conceptId,
            GenerateConceptQuizRequest? request,
            HttpResponse response,
            CurrentUserAccessor currentUser,
            GenerateConceptQuizHandler handler,
            CancellationToken ct) =>
        {
            var user = currentUser.User;
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var questionCount = request?.QuestionCount ?? GenerateConceptQuizHandler.DefaultQuestionCount;
            var result = await handler.HandleAsync(user, conceptId, questionCount, ct);

            return result.Status switch
            {
                GenerateQuizStatus.Ok => Results.Ok(result.Quiz),
                GenerateQuizStatus.NotFound => Results.NotFound(),
                GenerateQuizStatus.ValidationError => Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["quiz"] = [result.Error ?? "Invalid quiz generation request."]
                }),
                GenerateQuizStatus.AiPaused => LimitProblemResults.AiPaused(result.Reservation?.Reason),
                GenerateQuizStatus.LimitExceeded => LimitProblemResults.TooManyRequests(response, result.Reservation!),
                GenerateQuizStatus.InvalidAiOutput => Results.Problem(
                    statusCode: StatusCodes.Status502BadGateway,
                    title: "Invalid AI quiz response",
                    detail: result.Error),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            };
        })
        .RequireAuthorization()
        .WithName("GenerateConceptQuiz")
        .WithTags("Quizzes")
        .Produces<GenerateConceptQuizResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status429TooManyRequests)
        .Produces(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }
}
