using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;
using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Features.StudyPlans.GetStudyPlan;
using CadenceStudy.Api.Infrastructure.Ai;
using CadenceStudy.Api.Infrastructure.Limits;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

public sealed class CreateStudyPlanHandler(
    AppDbContext dbContext,
    IAiStudyProvider aiStudyProvider,
    AiQuotaService aiQuotaService,
    TimeProvider timeProvider)
{
    public const int EstimatedInputTokens = 300;

    public async Task<CreateStudyPlanResult> HandleAsync(
        CreateStudyPlanRequest request,
        User user,
        CancellationToken ct = default)
    {
        var errors = CreateStudyPlanValidator.Validate(request);
        if (errors.Count > 0)
        {
            return CreateStudyPlanResult.ValidationFailed(errors);
        }

        var activePlanCount = await dbContext.StudyPlans
            .CountAsync(p => p.UserId == user.Id, ct);

        if (activePlanCount >= StudyPlan.MaxActivePlansPerUser)
        {
            return CreateStudyPlanResult.PlanLimitExceeded(
                $"You can have at most {StudyPlan.MaxActivePlansPerUser} active study plans.");
        }

        var subject = TextSanitizer.SanitizeSingleLine(request.Subject, StudyPlan.MaxSubjectLength);
        var goal = TextSanitizer.SanitizePlainText(request.Goal, StudyPlan.MaxGoalLength);
        if (string.IsNullOrWhiteSpace(subject) || string.IsNullOrWhiteSpace(goal))
        {
            var sanitizedErrors = new Dictionary<string, string[]>();
            if (string.IsNullOrWhiteSpace(subject))
            {
                sanitizedErrors[nameof(request.Subject)] = ["Subject is required."];
            }
            if (string.IsNullOrWhiteSpace(goal))
            {
                sanitizedErrors[nameof(request.Goal)] = ["Goal is required."];
            }
            return CreateStudyPlanResult.ValidationFailed(sanitizedErrors);
        }

        var title = CreateStudyPlanValidator.ResolveTitle(request.Title, subject);

        var reservation = await aiQuotaService.TryReserveAsync(
            user,
            AiOperationType.GeneratePlan,
            EstimatedInputTokens,
            aiQuotaService.GetEstimatedOutputTokens(AiOperationType.GeneratePlan),
            ct);

        if (reservation.Status == AiReservationStatus.Paused)
        {
            return CreateStudyPlanResult.AiPaused(reservation);
        }

        if (reservation.Status == AiReservationStatus.LimitExceeded)
        {
            return CreateStudyPlanResult.LimitExceeded(reservation);
        }

        var reservationId = reservation.ReservationId!.Value;
        AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>> aiResult;
        try
        {
            aiResult = await aiStudyProvider.GeneratePlanAsync(subject, goal, request.DailyMinutes, ct);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            throw;
        }
        catch (AiProviderNotConfiguredException)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            throw;
        }
        catch (Exception)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            return CreateStudyPlanResult.AiFailed("Failed to generate a study plan from the AI provider.");
        }

        var drafts = aiResult.Data;
        if (drafts is null ||
            drafts.Count < PrerequisiteGraphValidator.MinConceptsPerPlan ||
            drafts.Count > PrerequisiteGraphValidator.MaxConceptsPerPlan)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            return CreateStudyPlanResult.InvalidAiOutput(
                $"Generated study plan must contain between {PrerequisiteGraphValidator.MinConceptsPerPlan} and {PrerequisiteGraphValidator.MaxConceptsPerPlan} concepts.");
        }

        var now = timeProvider.GetUtcNow();
        var planId = Guid.NewGuid();
        var conceptIds = Enumerable.Range(0, drafts.Count).Select(_ => Guid.NewGuid()).ToList();
        var concepts = new List<StudyConcept>(drafts.Count);
        var graphNodes = new List<ConceptGraphNode>(drafts.Count);

        for (var i = 0; i < drafts.Count; i++)
        {
            var draft = drafts[i];
            if (draft is null)
            {
                await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
                return CreateStudyPlanResult.InvalidAiOutput("Generated study plan contains an empty concept entry.");
            }

            var conceptTitle = TextSanitizer.SanitizeSingleLine(draft.Title, StudyConcept.MaxTitleLength);
            var conceptDescription = TextSanitizer.SanitizePlainText(draft.Description, StudyConcept.MaxDescriptionLength);
            if (string.IsNullOrWhiteSpace(conceptTitle) || string.IsNullOrWhiteSpace(conceptDescription))
            {
                await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
                return CreateStudyPlanResult.InvalidAiOutput(
                    "Each generated concept must have a non-empty title and description.");
            }

            if (draft.EstimatedMinutes is < StudyConcept.MinEstimatedMinutes or > StudyConcept.MaxEstimatedMinutes)
            {
                await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
                return CreateStudyPlanResult.InvalidAiOutput(
                    $"Each generated concept's estimated minutes must be between {StudyConcept.MinEstimatedMinutes} and {StudyConcept.MaxEstimatedMinutes}.");
            }

            var prereqIds = new List<Guid>();
            var seenPrereqIndices = new HashSet<int>();
            foreach (var prereqIndex in draft.PrerequisiteIndices ?? [])
            {
                if (prereqIndex < 0 || prereqIndex >= drafts.Count)
                {
                    await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
                    return CreateStudyPlanResult.InvalidAiOutput(
                        $"Concept {i + 1} references an invalid prerequisite index ({prereqIndex}).");
                }

                if (seenPrereqIndices.Add(prereqIndex))
                {
                    prereqIds.Add(conceptIds[prereqIndex]);
                }
            }

            var conceptId = conceptIds[i];
            var orderIndex = i + 1;
            var prerequisites = prereqIds
                .Select(prereqId => new ConceptPrerequisite
                {
                    ConceptId = conceptId,
                    PrerequisiteConceptId = prereqId
                })
                .ToList();

            concepts.Add(new StudyConcept
            {
                Id = conceptId,
                StudyPlanId = planId,
                Title = conceptTitle,
                Description = conceptDescription,
                OrderIndex = orderIndex,
                EstimatedMinutes = draft.EstimatedMinutes,
                Prerequisites = prerequisites,
                MasteryProbability = StudyConcept.DefaultInitialMastery,
                EaseFactor = StudyConcept.DefaultEaseFactor,
                NextReviewDate = null
            });

            graphNodes.Add(new ConceptGraphNode(conceptId, orderIndex, prereqIds));
        }

        var graphErrors = PrerequisiteGraphValidator.Validate(graphNodes);
        if (graphErrors.Count > 0)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            var firstError = graphErrors.Values.SelectMany(v => v).FirstOrDefault()
                ?? "Generated prerequisite graph is invalid.";
            return CreateStudyPlanResult.InvalidAiOutput(firstError);
        }

        var plan = new StudyPlan
        {
            Id = planId,
            UserId = user.Id,
            Title = title,
            Subject = subject,
            Goal = goal,
            DailyMinutes = request.DailyMinutes,
            CreatedAt = now,
            UpdatedAt = now
        };

        try
        {
            await using var transaction = await dbContext.Database.BeginTransactionAsync(ct);
            dbContext.StudyPlans.Add(plan);
            dbContext.StudyConcepts.AddRange(concepts);
            await dbContext.SaveChangesAsync(ct);
            await transaction.CommitAsync(ct);
        }
        catch (Exception)
        {
            await aiQuotaService.ReconcileFailureAsync(reservationId, CancellationToken.None);
            throw;
        }

        var modelUsed = TextSanitizer.SanitizeSingleLine(aiResult.Model, ConceptLesson.MaxModelUsedLength);
        if (string.IsNullOrWhiteSpace(modelUsed))
        {
            modelUsed = "unknown";
        }

        await aiQuotaService.ReconcileSuccessAsync(
            reservationId,
            aiResult.InputTokens,
            aiResult.OutputTokens,
            modelUsed,
            ct);

        var response = new StudyPlanDetailResponse(
            plan.Id,
            plan.Title,
            plan.Subject,
            plan.Goal,
            plan.DailyMinutes,
            plan.CreatedAt,
            plan.UpdatedAt,
            concepts
                .OrderBy(c => c.OrderIndex)
                .Select(c => new StudyConceptDetailResponse(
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
                    HasLesson: false,
                    LessonVersion: null))
                .ToList());

        return CreateStudyPlanResult.Created(response);
    }
}
