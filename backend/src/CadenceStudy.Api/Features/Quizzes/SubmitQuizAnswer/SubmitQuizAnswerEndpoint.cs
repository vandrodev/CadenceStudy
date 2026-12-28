using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Quizzes.SubmitQuizAnswer;

public sealed record SubmitQuizAnswerRequest(
    Guid QuizQuestionId,
    int? SelectedOptionIndex = null,
    bool DontKnow = false,
    bool Contested = false,
    string? ContestedReason = null);

public sealed record SubmitQuizAnswerResponse(
    Guid QuizSessionId,
    Guid QuizQuestionId,
    string Outcome,
    bool IsCorrect,
    double PreviousMastery,
    double NewMastery,
    bool IsMastered,
    int? CorrectOptionIndex,
    string? Explanation,
    string? RelatedSection,
    string? RelatedExcerpt);

public enum SubmitQuizAnswerStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationError,
    RateLimited
}

public sealed record SubmitQuizAnswerResult(
    SubmitQuizAnswerStatus Status,
    SubmitQuizAnswerResponse? Response = null,
    AiReservationResult? RateLimit = null,
    string? Error = null);

public sealed class SubmitQuizAnswerHandler(
    AppDbContext dbContext,
    TimeProvider timeProvider)
{
    public async Task<SubmitQuizAnswerResult> HandleAsync(
        User user,
        Guid conceptId,
        Guid quizSessionId,
        SubmitQuizAnswerRequest request,
        CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        // Enforce UserQuizAttemptsPerMinuteLimit using a sliding 1-minute window.
        var settings = await dbContext.SystemSettings
            .AsNoTracking()
            .SingleAsync(s => s.Id == SystemSettings.SingletonId, ct);

        var windowStart = now.AddMinutes(-1);
        var recentAttemptTimes = await dbContext.QuizAttempts
            .AsNoTracking()
            .Where(a => a.UserId == user.Id)
            .Select(a => a.AttemptedAt)
            .ToListAsync(ct);

        var attemptsInWindow = recentAttemptTimes.Where(t => t >= windowStart).OrderBy(t => t).ToList();
        if (attemptsInWindow.Count >= settings.UserQuizAttemptsPerMinuteLimit)
        {
            var retryAt = attemptsInWindow[0].AddMinutes(1);
            var retryAfter = Math.Max(1, (int)Math.Ceiling((retryAt - now).TotalSeconds));
            return new SubmitQuizAnswerResult(
                SubmitQuizAnswerStatus.RateLimited,
                RateLimit: AiReservationResult.Exceeded(
                    LimitTypes.QuizAttemptRateLimit,
                    retryAfter,
                    retryAt,
                    "Too many quiz attempts per minute. Please slow down and retry shortly."));
        }

        // Validate mutually exclusive answer modes.
        var modeCount = (request.Contested ? 1 : 0) + (request.DontKnow ? 1 : 0) + (request.SelectedOptionIndex.HasValue ? 1 : 0);
        if (modeCount != 1)
        {
            return new SubmitQuizAnswerResult(
                SubmitQuizAnswerStatus.ValidationError,
                Error: "Specify exactly one of selectedOptionIndex, dontKnow=true, or contested=true.");
        }

        if (request.SelectedOptionIndex is < 0 or > 3)
        {
            return new SubmitQuizAnswerResult(
                SubmitQuizAnswerStatus.ValidationError,
                Error: "selectedOptionIndex must be between 0 and 3.");
        }

        var session = await dbContext.QuizSessions
            .Include(s => s.Questions)
            .SingleOrDefaultAsync(s =>
                s.Id == quizSessionId &&
                s.UserId == user.Id &&
                s.StudyConceptId == conceptId,
                ct);

        if (session is null)
        {
            return new SubmitQuizAnswerResult(SubmitQuizAnswerStatus.NotFound);
        }

        if (session.Status != QuizSessionStatus.InProgress)
        {
            return new SubmitQuizAnswerResult(
                SubmitQuizAnswerStatus.Conflict,
                Error: "This quiz session is already completed.");
        }

        if (!session.Questions.Any(q => q.QuizQuestionId == request.QuizQuestionId))
        {
            return new SubmitQuizAnswerResult(
                SubmitQuizAnswerStatus.ValidationError,
                Error: "The specified question does not belong to this quiz session.");
        }

        var alreadyAnswered = await dbContext.QuizAttempts
            .AsNoTracking()
            .AnyAsync(a =>
                a.QuizSessionId == quizSessionId &&
                a.QuizQuestionId == request.QuizQuestionId,
                ct);

        if (alreadyAnswered)
        {
            return new SubmitQuizAnswerResult(
                SubmitQuizAnswerStatus.Conflict,
                Error: "This question has already been answered or contested in this session.");
        }

        var question = await dbContext.QuizQuestions
            .SingleAsync(q => q.Id == request.QuizQuestionId, ct);

        var concept = await dbContext.StudyConcepts
            .SingleAsync(c => c.Id == conceptId, ct);

        var previousMastery = concept.MasteryProbability;
        QuizAttemptOutcome outcome;
        string? contestedReason = null;

        if (request.Contested)
        {
            outcome = QuizAttemptOutcome.Contested;
            contestedReason = TextSanitizer.SanitizeSingleLine(
                request.ContestedReason,
                QuizAttempt.MaxContestedReasonLength);
            if (contestedReason.Length == 0)
            {
                contestedReason = null;
            }
            question.IsContested = true;
        }
        else if (request.DontKnow)
        {
            outcome = QuizAttemptOutcome.DontKnow;
        }
        else
        {
            outcome = request.SelectedOptionIndex == question.CorrectOptionIndex
                ? QuizAttemptOutcome.Correct
                : QuizAttemptOutcome.Incorrect;
        }

        var newMastery = BktMasteryCalculator.UpdateMastery(previousMastery, outcome);

        var attempt = new QuizAttempt
        {
            Id = Guid.NewGuid(),
            UserId = user.Id,
            StudyConceptId = conceptId,
            QuizQuestionId = question.Id,
            QuizSessionId = session.Id,
            QuestionHash = question.QuestionHash,
            SelectedOptionIndex = request.SelectedOptionIndex,
            Outcome = outcome,
            ContestedReason = contestedReason,
            PreviousMastery = previousMastery,
            NewMastery = newMastery,
            AttemptDate = today,
            AttemptedAt = now
        };

        dbContext.QuizAttempts.Add(attempt);

        if (outcome != QuizAttemptOutcome.Contested)
        {
            concept.MasteryProbability = newMastery;

            var allAttempts = await dbContext.QuizAttempts
                .AsNoTracking()
                .Where(a => a.UserId == user.Id && a.StudyConceptId == conceptId)
                .ToListAsync(ct);
            allAttempts.Add(attempt);

            var isMasteredNow = MasteryEvaluator.IsMastered(newMastery, allAttempts);
            if (isMasteredNow && !concept.IsMastered)
            {
                concept.MasteredAt = now;
            }
            else if (!isMasteredNow)
            {
                concept.MasteredAt = null;
            }
            concept.IsMastered = isMasteredNow;
        }

        await dbContext.SaveChangesAsync(ct);

        SubmitQuizAnswerResponse responseDto = outcome switch
        {
            QuizAttemptOutcome.Correct => new SubmitQuizAnswerResponse(
                QuizSessionId: session.Id,
                QuizQuestionId: question.Id,
                Outcome: outcome.ToString(),
                IsCorrect: true,
                PreviousMastery: previousMastery,
                NewMastery: newMastery,
                IsMastered: concept.IsMastered,
                CorrectOptionIndex: null,
                Explanation: question.Explanation,
                RelatedSection: null,
                RelatedExcerpt: null),
            QuizAttemptOutcome.Contested => new SubmitQuizAnswerResponse(
                QuizSessionId: session.Id,
                QuizQuestionId: question.Id,
                Outcome: outcome.ToString(),
                IsCorrect: false,
                PreviousMastery: previousMastery,
                NewMastery: previousMastery,
                IsMastered: concept.IsMastered,
                CorrectOptionIndex: null,
                Explanation: null,
                RelatedSection: null,
                RelatedExcerpt: null),
            _ => new SubmitQuizAnswerResponse(
                QuizSessionId: session.Id,
                QuizQuestionId: question.Id,
                Outcome: outcome.ToString(),
                IsCorrect: false,
                PreviousMastery: previousMastery,
                NewMastery: newMastery,
                IsMastered: concept.IsMastered,
                CorrectOptionIndex: question.CorrectOptionIndex,
                Explanation: question.Explanation,
                RelatedSection: question.RelatedSection.ToString(),
                RelatedExcerpt: question.RelatedExcerpt)
        };

        return new SubmitQuizAnswerResult(SubmitQuizAnswerStatus.Ok, Response: responseDto);
    }
}

public static class SubmitQuizAnswerEndpoint
{
    public static IEndpointRouteBuilder MapSubmitQuizAnswer(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/concepts/{conceptId:guid}/quiz/{quizSessionId:guid}/answers", async (
            Guid conceptId,
            Guid quizSessionId,
            SubmitQuizAnswerRequest request,
            HttpResponse response,
            CurrentUserAccessor currentUser,
            SubmitQuizAnswerHandler handler,
            CancellationToken ct) =>
        {
            var user = currentUser.User;
            if (user is null)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(user, conceptId, quizSessionId, request, ct);
            return result.Status switch
            {
                SubmitQuizAnswerStatus.Ok => Results.Ok(result.Response),
                SubmitQuizAnswerStatus.NotFound => Results.NotFound(),
                SubmitQuizAnswerStatus.Conflict => Results.Conflict(new { detail = result.Error }),
                SubmitQuizAnswerStatus.ValidationError => Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["answer"] = [result.Error ?? "Invalid quiz answer."]
                }),
                SubmitQuizAnswerStatus.RateLimited => LimitProblemResults.TooManyRequests(response, result.RateLimit!),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            };
        })
        .RequireAuthorization()
        .WithName("SubmitQuizAnswer")
        .WithTags("Quizzes")
        .Produces<SubmitQuizAnswerResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict)
        .Produces(StatusCodes.Status429TooManyRequests);

        return endpoints;
    }
}
