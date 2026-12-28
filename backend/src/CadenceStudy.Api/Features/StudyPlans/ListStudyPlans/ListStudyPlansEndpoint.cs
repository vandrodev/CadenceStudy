using CadenceStudy.Api.Infrastructure.Auth;

namespace CadenceStudy.Api.Features.StudyPlans.ListStudyPlans;

public static class ListStudyPlansEndpoint
{
    public static IEndpointRouteBuilder MapListStudyPlans(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/study-plans", async (
                CurrentUserAccessor currentUserAccessor,
                ListStudyPlansHandler handler,
                CancellationToken ct) =>
            {
                var user = currentUserAccessor.GetRequiredUser();
                var response = await handler.HandleAsync(user.Id, ct);
                return Results.Ok(response);
            })
            .RequireAuthorization()
            .WithName("ListStudyPlans")
            .WithTags("StudyPlans")
            .WithSummary("List current user's study plans")
            .WithDescription("Returns owner-scoped study plan summaries ordered by creation date descending, including concept progress, mastered count, and due review count.")
            .Produces<ListStudyPlansResponse>(StatusCodes.Status200OK)
            .Produces(StatusCodes.Status401Unauthorized);

        return endpoints;
    }
}
