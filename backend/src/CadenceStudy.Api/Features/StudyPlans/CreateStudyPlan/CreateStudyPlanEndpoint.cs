using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

public static class CreateStudyPlanEndpoint
{
    public static IEndpointRouteBuilder MapCreateStudyPlan(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/study-plans", async (
                CreateStudyPlanRequest request,
                CurrentUserAccessor currentUserAccessor,
                AppDbContext dbContext,
                CreateStudyPlanHandler handler,
                CancellationToken ct) =>
            {
                var user = currentUserAccessor.GetRequiredUser();

                var activePlanCount = await dbContext.StudyPlans
                    .CountAsync(p => p.UserId == user.Id, ct);

                if (activePlanCount >= StudyPlan.MaxActivePlansPerUser)
                {
                    return Results.ValidationProblem(new Dictionary<string, string[]>
                    {
                        ["StudyPlans"] = [$"You can have at most {StudyPlan.MaxActivePlansPerUser} active study plans."]
                    });
                }

                var result = await handler.HandleAsync(request, user.Id, ct);
                if (!result.IsValid)
                {
                    return Results.ValidationProblem(result.ValidationErrors!);
                }

                return Results.Created($"/api/study-plans/{result.Response!.Id}", result.Response);
            })
            .RequireAuthorization()
            .WithName("CreateStudyPlan")
            .WithTags("StudyPlans")
            .WithSummary("Create a new study plan")
            .WithDescription("Creates an owner-scoped study plan (max 20 active plans per user) with prerequisite-ordered concepts initialized with BKT mastery and null NextReviewDate.")
            .Produces<CreateStudyPlanResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized);

        return endpoints;
    }
}
