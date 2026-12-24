namespace CadenceStudy.Api.Features.Reviews.GetDailyQueue;

public static class GetDailyQueueEndpoint
{
    public static IEndpointRouteBuilder MapGetDailyQueue(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/study-plans/{planId:guid}/daily-queue", async (
                Guid planId,
                GetDailyQueueHandler handler,
                CancellationToken ct) =>
            {
                var response = await handler.HandleAsync(planId, ct);
                if (response is null)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Study plan not found",
                        detail: $"Study plan '{planId}' does not exist.");
                }

                return Results.Ok(response);
            })
            .WithName("GetDailyQueue")
            .WithTags("Reviews")
            .WithSummary("Get the daily review queue for a study plan")
            .WithDescription("Returns prioritized due topics up to the plan's daily review cap without mutating topic state.")
            .Produces<GetDailyQueueResponse>(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }
}
