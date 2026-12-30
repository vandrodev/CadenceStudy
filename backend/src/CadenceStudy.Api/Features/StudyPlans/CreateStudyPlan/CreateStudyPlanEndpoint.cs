using CadenceStudy.Api.Features.StudyPlans.GetStudyPlan;
using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Limits;

namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

public static class CreateStudyPlanEndpoint
{
    public static IEndpointRouteBuilder MapCreateStudyPlan(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/study-plans", async (
                CreateStudyPlanRequest request,
                HttpResponse response,
                CurrentUserAccessor currentUserAccessor,
                CreateStudyPlanHandler handler,
                CancellationToken ct) =>
            {
                var user = currentUserAccessor.GetRequiredUser();
                var result = await handler.HandleAsync(request, user, ct);

                return result.Status switch
                {
                    CreateStudyPlanStatus.Created =>
                        Results.Created($"/api/study-plans/{result.Response!.Id}", result.Response),
                    CreateStudyPlanStatus.ValidationFailed or CreateStudyPlanStatus.PlanLimitExceeded =>
                        Results.ValidationProblem(result.ValidationErrors!),
                    CreateStudyPlanStatus.AiPaused =>
                        LimitProblemResults.AiPaused(result.Reservation?.Reason),
                    CreateStudyPlanStatus.LimitExceeded =>
                        LimitProblemResults.TooManyRequests(response, result.Reservation!),
                    CreateStudyPlanStatus.InvalidAiOutput =>
                        Results.Problem(
                            statusCode: StatusCodes.Status502BadGateway,
                            title: "Invalid AI plan response",
                            detail: result.Error),
                    CreateStudyPlanStatus.AiFailed =>
                        Results.Problem(
                            statusCode: StatusCodes.Status502BadGateway,
                            title: "AI plan generation failed",
                            detail: result.Error),
                    _ => Results.StatusCode(StatusCodes.Status500InternalServerError)
                };
            })
            .RequireAuthorization()
            .WithName("CreateStudyPlan")
            .WithTags("StudyPlans")
            .WithSummary("Create a new study plan")
            .WithDescription("Creates an owner-scoped study plan (max 20 active plans per user) from subject, goal, dailyMinutes, and optional title with AI-generated prerequisite-ordered concepts.")
            .Produces<StudyPlanDetailResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .Produces(StatusCodes.Status401Unauthorized)
            .Produces(StatusCodes.Status429TooManyRequests)
            .Produces(StatusCodes.Status502BadGateway)
            .Produces(StatusCodes.Status503ServiceUnavailable);

        return endpoints;
    }
}
