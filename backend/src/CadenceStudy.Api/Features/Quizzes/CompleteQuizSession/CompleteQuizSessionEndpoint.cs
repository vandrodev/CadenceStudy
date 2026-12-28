using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;
using CadenceStudy.Api.Domain.Scheduling;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Quizzes.CompleteQuizSession;

public sealed record CompleteQuizSessionResponse(
    Guid QuizSessionId,
    string Status,
    bool SchedulingUpdated,
    double MasteryProbability,
    int? DerivedQualityScore,
    bool IsMastered,
    int Repetitions,
    int IntervalDays,
    double EaseFactor,
    DateOnly? NextReviewDate,
    int TotalQuestions,
    int CorrectCount,
    int IncorrectCount,
    int DontKnowCount,
    int ContestedCount,
    DateTimeOffset CompletedAt);

public enum CompleteQuizSessionStatus
{
    Ok,
    NotFound,
    Conflict,
    ValidationError
}

public sealed record CompleteQuizSessionResult(
    CompleteQuizSessionStatus Status,
    CompleteQuizSessionResponse? Response = null,
    string? Error = null);

public sealed class CompleteQuizSessionHandler(
    AppDbContext dbContext,
    TimeProvider timeProvider)
{
    public async Task<CompleteQuizSessionResult> HandleAsync(
        Guid userId,
        Guid conceptId,
        Guid quizSessionId,
        CancellationToken ct = default)
    {
        var now = timeProvider.GetUtcNow();
        var today = DateOnly.FromDateTime(now.UtcDateTime);

        var session = await dbContext.QuizSessions
            .Include(s => s.Questions)
            .SingleOrDefaultAsync(s =>
                s.Id == quizSessionId &&
                s.UserId == userId &&
                s.StudyConceptId == conceptId,
                ct);

        if (session is null)
        {
            return new CompleteQuizSessionResult(CompleteQuizSessionStatus.NotFound);
        }

        if (session.Status == QuizSessionStatus.Completed)
        {
            return new CompleteQuizSessionResult(
                CompleteQuizSessionStatus.Conflict,
                Error: "This quiz session has already been completed.");
        }

        var sessionAttempts = await dbContext.QuizAttempts
            .AsNoTracking()
            .Where(a => a.QuizSessionId == session.Id)
            .ToListAsync(ct);

        var totalQuestions = session.Questions.Count;
        var answeredQuestionIds = sessionAttempts.Select(a => a.QuizQuestionId).ToHashSet();
        var allAnswered = session.Questions.All(q => answeredQuestionIds.Contains(q.QuizQuestionId));

        if (!allAnswered)
        {
            return new CompleteQuizSessionResult(
                CompleteQuizSessionStatus.ValidationError,
                Error: $"All {totalQuestions} question(s) in the session must be answered or contested before completing.");
        }

        var concept = await dbContext.StudyConcepts
            .SingleAsync(c => c.Id == conceptId, ct);

        var correctCount = sessionAttempts.Count(a => a.Outcome == QuizAttemptOutcome.Correct);
        var incorrectCount = sessionAttempts.Count(a => a.Outcome == QuizAttemptOutcome.Incorrect);
        var dontKnowCount = sessionAttempts.Count(a => a.Outcome == QuizAttemptOutcome.DontKnow);
        var contestedCount = sessionAttempts.Count(a => a.Outcome == QuizAttemptOutcome.Contested);
        var nonContestedCount = correctCount + incorrectCount + dontKnowCount;

        await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);

        session.Status = QuizSessionStatus.Completed;
        session.CompletedAt = now;

        int? derivedQualityScore = null;
        var schedulingUpdated = false;

        if (nonContestedCount > 0)
        {
            var previousInterval = concept.IntervalDays;
            var previousEaseFactor = concept.EaseFactor;

            var schedule = MasterySm2Mapper.CalculateNext(
                concept.Repetitions,
                concept.IntervalDays,
                concept.EaseFactor,
                concept.MasteryProbability,
                today);

            var allConceptAttempts = await dbContext.QuizAttempts
                .AsNoTracking()
                .Where(a => a.UserId == userId && a.StudyConceptId == conceptId)
                .ToListAsync(ct);

            var isMastered = MasteryEvaluator.IsMastered(concept.MasteryProbability, allConceptAttempts);
            if (isMastered && !concept.IsMastered)
            {
                concept.MasteredAt = now;
            }
            else if (!isMastered)
            {
                concept.MasteredAt = null;
            }

            concept.IsMastered = isMastered;
            concept.Repetitions = schedule.Repetitions;
            concept.IntervalDays = schedule.IntervalDays;
            concept.EaseFactor = schedule.EaseFactor;
            concept.NextReviewDate = schedule.NextReviewDate;
            concept.LastReviewedAt = now;

            derivedQualityScore = schedule.DerivedQualityScore;
            schedulingUpdated = true;

            dbContext.ConceptReviewLogs.Add(new ConceptReviewLog
            {
                Id = Guid.NewGuid(),
                UserId = userId,
                StudyConceptId = conceptId,
                QuizSessionId = session.Id,
                MasteryProbability = concept.MasteryProbability,
                DerivedQualityScore = schedule.DerivedQualityScore,
                IsMasteredAfter = isMastered,
                PreviousIntervalDays = previousInterval,
                NewIntervalDays = schedule.IntervalDays,
                PreviousEaseFactor = previousEaseFactor,
                NewEaseFactor = schedule.EaseFactor,
                NextReviewDate = schedule.NextReviewDate,
                ReviewedAt = now
            });
        }

        await dbContext.SaveChangesAsync(ct);
        await transaction.CommitAsync(ct);

        return new CompleteQuizSessionResult(
            CompleteQuizSessionStatus.Ok,
            Response: new CompleteQuizSessionResponse(
                QuizSessionId: session.Id,
                Status: session.Status.ToString(),
                SchedulingUpdated: schedulingUpdated,
                MasteryProbability: concept.MasteryProbability,
                DerivedQualityScore: derivedQualityScore,
                IsMastered: concept.IsMastered,
                Repetitions: concept.Repetitions,
                IntervalDays: concept.IntervalDays,
                EaseFactor: concept.EaseFactor,
                NextReviewDate: concept.NextReviewDate,
                TotalQuestions: totalQuestions,
                CorrectCount: correctCount,
                IncorrectCount: incorrectCount,
                DontKnowCount: dontKnowCount,
                ContestedCount: contestedCount,
                CompletedAt: now));
    }
}

public static class CompleteQuizSessionEndpoint
{
    public static IEndpointRouteBuilder MapCompleteQuizSession(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/concepts/{conceptId:guid}/quiz/{quizSessionId:guid}/complete", async (
            Guid conceptId,
            Guid quizSessionId,
            CurrentUserAccessor currentUser,
            CompleteQuizSessionHandler handler,
            CancellationToken ct) =>
        {
            var userId = currentUser.User?.Id;
            if (!userId.HasValue)
            {
                return Results.Unauthorized();
            }

            var result = await handler.HandleAsync(userId.Value, conceptId, quizSessionId, ct);
            return result.Status switch
            {
                CompleteQuizSessionStatus.Ok => Results.Ok(result.Response),
                CompleteQuizSessionStatus.NotFound => Results.NotFound(),
                CompleteQuizSessionStatus.Conflict => Results.Conflict(new { detail = result.Error }),
                CompleteQuizSessionStatus.ValidationError => Results.ValidationProblem(new Dictionary<string, string[]>
                {
                    ["quiz"] = [result.Error ?? "Cannot complete quiz session."]
                }),
                _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
            };
        })
        .RequireAuthorization()
        .WithName("CompleteQuizSession")
        .WithTags("Quizzes")
        .Produces<CompleteQuizSessionResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound)
        .Produces(StatusCodes.Status409Conflict);

        return endpoints;
    }
}
