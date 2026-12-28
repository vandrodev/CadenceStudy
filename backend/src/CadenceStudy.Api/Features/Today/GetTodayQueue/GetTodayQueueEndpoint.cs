using CadenceStudy.Api.Infrastructure.Auth;

namespace CadenceStudy.Api.Features.Today.GetTodayQueue;

public static class GetTodayQueueEndpoint
{
    public static IEndpointRouteBuilder MapGetTodayQueue(this IEndpointRouteBuilder endpoints)
    {
        endpoints.MapGet("/api/today", async (
            Guid? planId,
            CurrentUserAccessor currentUser,
            GetTodayQueueHandler handler,
            CancellationToken ct) =>
        {
            var userId = currentUser.User?.Id;
            if (!userId.HasValue)
            {
                return Results.Unauthorized();
            }

            var response = await handler.HandleAsync(userId.Value, planId, ct);
            return response is null ? Results.NotFound() : Results.Ok(response);
        })
        .RequireAuthorization()
        .WithName("GetTodayQueue")
        .WithTags("Today")
        .Produces<TodayQueueResponse>(StatusCodes.Status200OK)
        .Produces(StatusCodes.Status401Unauthorized)
        .Produces(StatusCodes.Status404NotFound);

        return endpoints;
    }
}
