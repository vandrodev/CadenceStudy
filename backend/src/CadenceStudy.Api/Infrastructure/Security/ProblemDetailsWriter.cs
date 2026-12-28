using Microsoft.AspNetCore.Mvc;

namespace CadenceStudy.Api.Infrastructure.Security;

internal static class ProblemDetailsWriter
{
    public static Task WriteAsync(
        HttpContext context,
        int statusCode,
        string title,
        string detail,
        string? code = null)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail
        };

        if (!string.IsNullOrEmpty(code))
        {
            problem.Extensions["code"] = code;
        }

        context.Response.StatusCode = statusCode;
        return context.Response.WriteAsJsonAsync(
            problem,
            options: null,
            contentType: "application/problem+json",
            cancellationToken: context.RequestAborted);
    }
}
