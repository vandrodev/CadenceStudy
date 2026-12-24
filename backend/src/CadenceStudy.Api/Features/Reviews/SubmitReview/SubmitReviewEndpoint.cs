namespace CadenceStudy.Api.Features.Reviews.SubmitReview;

public static class SubmitReviewEndpoint
{
    public static IEndpointRouteBuilder MapSubmitReview(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/study-topics/{topicId:guid}/reviews", async (
                Guid topicId,
                SubmitReviewRequest request,
                SubmitReviewHandler handler,
                CancellationToken ct) =>
            {
                var result = await handler.HandleAsync(topicId, request, ct);
                if (!result.IsValid)
                {
                    return Results.ValidationProblem(result.ValidationErrors!);
                }

                if (result.IsNotFound)
                {
                    return Results.Problem(
                        statusCode: StatusCodes.Status404NotFound,
                        title: "Study topic not found",
                        detail: $"Study topic '{topicId}' does not exist.");
                }

                return Results.Ok(result.Response);
            })
            .WithName("SubmitReview")
            .WithTags("Reviews")
            .WithSummary("Submit a review score for a study topic")
            .WithDescription("Calculates the next SM-2 review interval with deadline clamping, updates the topic, and appends an immutable review log atomically.")
            .Produces<SubmitReviewResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }
}
