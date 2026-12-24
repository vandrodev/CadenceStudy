namespace CadenceStudy.Api.Features.Reviews.GenerateTopicQuiz;

public static class GenerateTopicQuizEndpoint
{
    public static IEndpointRouteBuilder MapGenerateTopicQuiz(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapPost("/api/study-topics/{topicId:guid}/quiz", async (
                Guid topicId,
                GenerateTopicQuizRequest? request,
                GenerateTopicQuizHandler handler,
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
            .WithName("GenerateTopicQuiz")
            .WithTags("Reviews")
            .WithSummary("Generate a practice quiz for a study topic")
            .WithDescription("Generates 1 to 5 multiple-choice quiz questions (default 3) for the specified study topic using the configured AI provider.")
            .Produces<GenerateTopicQuizResponse>(StatusCodes.Status200OK)
            .ProducesValidationProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status404NotFound);

        return endpoints;
    }
}
