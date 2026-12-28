using Microsoft.AspNetCore.Mvc;

namespace CadenceStudy.Api.Infrastructure.Limits;

public static class LimitProblemResults
{
    public static IResult TooManyRequests(HttpResponse response, AiReservationResult result)
    {
        var retryAfter = Math.Max(1, result.RetryAfterSeconds);
        response.Headers.RetryAfter = retryAfter.ToString();

        var problem = new ProblemDetails
        {
            Status = StatusCodes.Status429TooManyRequests,
            Title = "Rate or quota limit exceeded",
            Detail = result.Reason ?? "Please retry later."
        };
        problem.Extensions["retryAfterSeconds"] = retryAfter;
        if (result.RetryAt.HasValue)
        {
            problem.Extensions["retryAt"] = result.RetryAt.Value.ToUniversalTime().ToString("O");
        }
        if (!string.IsNullOrEmpty(result.LimitType))
        {
            problem.Extensions["limitType"] = result.LimitType;
        }

        return Results.Json(
            problem,
            statusCode: StatusCodes.Status429TooManyRequests,
            contentType: "application/problem+json");
    }

    public static IResult AiPaused(string? reason) =>
        Results.Problem(
            statusCode: StatusCodes.Status503ServiceUnavailable,
            title: "AI generation paused",
            detail: reason ?? "AI generation is temporarily paused.");
}
