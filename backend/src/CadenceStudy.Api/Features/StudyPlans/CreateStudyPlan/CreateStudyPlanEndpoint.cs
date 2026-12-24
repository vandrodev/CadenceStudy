namespace CadenceStudy.Api.Features.StudyPlans.CreateStudyPlan;

public static class CreateStudyPlanEndpoint
{
    public static IEndpointRouteBuilder MapCreateStudyPlan(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/study-plans", async (
                CreateStudyPlanRequest request,
                CreateStudyPlanHandler handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(request, ct);
                if (!result.IsValid)
                {
                    return Results.ValidationProblem(result.ValidationErrors!);
                }

                return Results.Created($"/api/study-plans/{result.Response!.Id}/daily-queue", result.Response);
            })
            .WithName("CreateStudyPlan")
            .WithTags("Study Plans")
            .WithSummary("Create a new study plan")
            .WithDescription("Creates a study plan using manually provided topics or AI-generated topics, initializing SM-2 scheduling state for each topic.")
            .Produces<CreateStudyPlanResponse>(StatusCodes.Status201Created)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest);

        return endpoints;
    }
}
