using CadenceStudy.Api.Infrastructure.Auth;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.StudyPlans.DeleteStudyPlan;

public sealed class DeleteStudyPlanHandler(AppDbContext dbContext)
{
    public async Task<bool> HandleAsync(Guid userId, Guid planId, CancellationToken cancellationToken)
    {
        var plan = await dbContext.StudyPlans
            .SingleOrDefaultAsync(p => p.Id == planId && p.UserId == userId, cancellationToken);

        if (plan is null)
        {
            return false;
        }

        dbContext.StudyPlans.Remove(plan);
        await dbContext.SaveChangesAsync(cancellationToken);
        return true;
    }
}

public static class DeleteStudyPlanEndpoint
{
    public static IEndpointRouteBuilder MapDeleteStudyPlan(this IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/study-plans/{planId:guid}", async (
            Guid planId,
            CurrentUserAccessor currentUserAccessor,
            DeleteStudyPlanHandler handler,
            CancellationToken cancellationToken) =>
        {
            var user = currentUserAccessor.GetRequiredUser();
            var deleted = await handler.HandleAsync(user.Id, planId, cancellationToken);
            return deleted ? Results.NoContent() : Results.NotFound();
        })
        .RequireAuthorization()
        .WithName("DeleteStudyPlan")
        .WithTags("StudyPlans")
        .Produces(StatusCodes.Status204NoContent)
        .Produces(StatusCodes.Status404NotFound);

        return app;
    }
}
