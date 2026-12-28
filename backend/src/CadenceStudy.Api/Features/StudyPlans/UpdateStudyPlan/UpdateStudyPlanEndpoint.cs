using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;
using CadenceStudy.Api.Features.StudyPlans.GetStudyPlan;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.StudyPlans.UpdateStudyPlan;

public sealed record UpdateStudyConceptRequest(
    Guid? Id,
    string Title,
    string Description,
    int OrderIndex,
    int EstimatedMinutes,
    IReadOnlyList<Guid>? PrerequisiteIds);

public sealed record UpdateStudyPlanRequest(
    string Title,
    string Goal,
    int DailyMinutes,
    IReadOnlyList<UpdateStudyConceptRequest> Concepts);

public enum UpdateStudyPlanStatus { Updated, NotFound, ValidationFailed }

public sealed record UpdateStudyPlanResult(
    UpdateStudyPlanStatus Status,
    StudyPlanDetailResponse? Plan,
    Dictionary<string, string[]>? Errors);

public sealed class UpdateStudyPlanHandler(
    AppDbContext dbContext,
    GetStudyPlanHandler getStudyPlanHandler,
    TimeProvider timeProvider)
{
    public async Task<UpdateStudyPlanResult> HandleAsync(
        Guid userId,
        Guid planId,
        UpdateStudyPlanRequest request,
        CancellationToken cancellationToken)
    {
        var plan = await dbContext.StudyPlans
            .SingleOrDefaultAsync(p => p.Id == planId && p.UserId == userId, cancellationToken);

        if (plan is null)
        {
            return new UpdateStudyPlanResult(UpdateStudyPlanStatus.NotFound, null, null);
        }

        var errors = new Dictionary<string, string[]>();
        var title = TextSanitizer.SanitizeSingleLine(request.Title, StudyPlan.MaxTitleLength);
        var goal = TextSanitizer.SanitizePlainText(request.Goal, StudyPlan.MaxGoalLength);

        if (string.IsNullOrEmpty(title))
        {
            errors["Title"] = ["Title is required."];
        }

        if (string.IsNullOrEmpty(goal))
        {
            errors["Goal"] = ["Goal is required."];
        }

        if (request.DailyMinutes is < StudyPlan.MinDailyMinutes or > StudyPlan.MaxDailyMinutes)
        {
            errors["DailyMinutes"] = [$"DailyMinutes must be between {StudyPlan.MinDailyMinutes} and {StudyPlan.MaxDailyMinutes}."];
        }

        if (request.Concepts is null || request.Concepts.Count is < PrerequisiteGraphValidator.MinConceptsPerPlan or > PrerequisiteGraphValidator.MaxConceptsPerPlan)
        {
            errors["Concepts"] = [$"A study plan must contain between {PrerequisiteGraphValidator.MinConceptsPerPlan} and {PrerequisiteGraphValidator.MaxConceptsPerPlan} concepts."];
            return new UpdateStudyPlanResult(UpdateStudyPlanStatus.ValidationFailed, null, errors);
        }

        var existingConcepts = await dbContext.StudyConcepts
            .Include(c => c.Prerequisites)
            .Where(c => c.StudyPlanId == plan.Id)
            .ToListAsync(cancellationToken);

        var existingMap = existingConcepts.ToDictionary(c => c.Id);

        // Assign stable IDs to new concepts (Id == null or empty) and reject unknown non-empty IDs.
        var resolvedNodes = new List<(Guid Id, UpdateStudyConceptRequest Input, string Title, string Description)>(request.Concepts.Count);
        for (var i = 0; i < request.Concepts.Count; i++)
        {
            var item = request.Concepts[i];
            var conceptId = item.Id.HasValue && item.Id.Value != Guid.Empty
                ? item.Id.Value
                : Guid.NewGuid();

            if (item.Id.HasValue && item.Id.Value != Guid.Empty && !existingMap.ContainsKey(item.Id.Value))
            {
                errors[$"Concepts[{i}].Id"] = [$"Concept '{item.Id.Value}' does not belong to this study plan."];
            }

            var cTitle = TextSanitizer.SanitizeSingleLine(item.Title, StudyConcept.MaxTitleLength);
            var cDesc = TextSanitizer.SanitizePlainText(item.Description, StudyConcept.MaxDescriptionLength);

            if (string.IsNullOrEmpty(cTitle))
            {
                errors[$"Concepts[{i}].Title"] = ["Concept title is required."];
            }

            if (item.EstimatedMinutes is < StudyConcept.MinEstimatedMinutes or > StudyConcept.MaxEstimatedMinutes)
            {
                errors[$"Concepts[{i}].EstimatedMinutes"] = [$"EstimatedMinutes must be between {StudyConcept.MinEstimatedMinutes} and {StudyConcept.MaxEstimatedMinutes}."];
            }

            resolvedNodes.Add((conceptId, item, cTitle, cDesc));
        }

        var retainedIds = resolvedNodes.Select(n => n.Id).ToHashSet();
        var removedIds = existingMap.Keys.Where(id => !retainedIds.Contains(id)).ToHashSet();

        // Reject removing a concept still referenced as a prerequisite by a retained concept.
        foreach (var node in resolvedNodes)
        {
            if (node.Input.PrerequisiteIds is null)
            {
                continue;
            }

            foreach (var prereqId in node.Input.PrerequisiteIds)
            {
                if (removedIds.Contains(prereqId))
                {
                    errors["Concepts"] = [$"Cannot remove concept '{prereqId}' while it is still referenced as a prerequisite."];
                    break;
                }
            }
        }

        var graphNodes = resolvedNodes
            .Select(n => new ConceptGraphNode(
                n.Id,
                n.Input.OrderIndex,
                n.Input.PrerequisiteIds ?? []))
            .ToList();

        foreach (var (key, messages) in PrerequisiteGraphValidator.Validate(graphNodes))
        {
            errors.TryAdd(key, messages);
        }

        if (errors.Count > 0)
        {
            return new UpdateStudyPlanResult(UpdateStudyPlanStatus.ValidationFailed, null, errors);
        }

        var now = timeProvider.GetUtcNow();
        plan.Title = title;
        plan.Goal = goal;
        plan.DailyMinutes = request.DailyMinutes;
        plan.UpdatedAt = now;

        // Remove deleted concepts (cascades their edges/lessons/questions/sessions/attempts).
        foreach (var removedId in removedIds)
        {
            dbContext.StudyConcepts.Remove(existingMap[removedId]);
        }

        // Update retained concepts in place to preserve BKT/SM-2 state, lessons, and history.
        foreach (var node in resolvedNodes)
        {
            var distinctPrereqs = (node.Input.PrerequisiteIds ?? [])
                .Distinct()
                .ToList();

            if (existingMap.TryGetValue(node.Id, out var existing))
            {
                existing.Title = node.Title;
                existing.Description = node.Description;
                existing.OrderIndex = node.Input.OrderIndex;
                existing.EstimatedMinutes = node.Input.EstimatedMinutes;

                dbContext.ConceptPrerequisites.RemoveRange(existing.Prerequisites);
                existing.Prerequisites = distinctPrereqs
                    .Select(prereqId => new ConceptPrerequisite
                    {
                        ConceptId = existing.Id,
                        PrerequisiteConceptId = prereqId
                    })
                    .ToList();
            }
            else
            {
                var created = new StudyConcept
                {
                    Id = node.Id,
                    StudyPlanId = plan.Id,
                    Title = node.Title,
                    Description = node.Description,
                    OrderIndex = node.Input.OrderIndex,
                    EstimatedMinutes = node.Input.EstimatedMinutes,
                    MasteryProbability = StudyConcept.DefaultInitialMastery,
                    EaseFactor = StudyConcept.DefaultEaseFactor,
                    NextReviewDate = null,
                    Prerequisites = distinctPrereqs
                        .Select(prereqId => new ConceptPrerequisite
                        {
                            ConceptId = node.Id,
                            PrerequisiteConceptId = prereqId
                        })
                        .ToList()
                };
                dbContext.StudyConcepts.Add(created);
            }
        }

        await dbContext.SaveChangesAsync(cancellationToken);

        var updated = await getStudyPlanHandler.HandleAsync(userId, planId, cancellationToken);
        return new UpdateStudyPlanResult(UpdateStudyPlanStatus.Updated, updated, null);
    }
}

public static class UpdateStudyPlanEndpoint
{
    public static IEndpointRouteBuilder MapUpdateStudyPlan(this IEndpointRouteBuilder app)
    {
        app.MapPut("/api/study-plans/{planId:guid}", async (
            Guid planId,
            [FromBody] UpdateStudyPlanRequest request,
            CurrentUserAccessor currentUserAccessor,
            UpdateStudyPlanHandler handler,
            CancellationToken cancellationToken) =>
        {
            var user = currentUserAccessor.GetRequiredUser();
            var result = await handler.HandleAsync(user.Id, planId, request, cancellationToken);
            return result.Status switch
            {
                UpdateStudyPlanStatus.NotFound => Results.NotFound(),
                UpdateStudyPlanStatus.ValidationFailed => Results.ValidationProblem(result.Errors!),
                _ => Results.Ok(result.Plan)
            };
        })
        .RequireAuthorization()
        .WithName("UpdateStudyPlan")
        .WithTags("StudyPlans")
        .Produces<StudyPlanDetailResponse>(StatusCodes.Status200OK)
        .ProducesValidationProblem()
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
