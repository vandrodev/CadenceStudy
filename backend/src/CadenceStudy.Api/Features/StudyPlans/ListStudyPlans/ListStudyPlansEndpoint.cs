namespace CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;

public static class ListStudyPlansEndpoint
{
    public static IEndpointRouteBuilder MapListStudyPlans(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/study-plans", async (
                ListStudyPlansHandler handler,
                CancellationToken ct) =>
            {
                var response = await handler.HandleAsync(ct);
                return Results.Ok(response);
            })
            .WithName("ListStudyPlans")
            .WithTags("Study Plans")
            .WithSummary("List all study plans")
            .WithDescription("Returns study plan summaries ordered by creation date descending, including total topic counts and topics due today.")
            .Produces<ListStudyPlansResponse>(StatusCodes.Status200OK);

        return endpoints;
    }
}
