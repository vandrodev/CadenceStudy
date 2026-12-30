using CadenceStudy.Api.Infrastructure.Security;
using Microsoft.AspNetCore.Diagnostics;

namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class AiProviderExceptionHandler : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken cancellationToken)
    {
        if (exception is OperationCanceledException)
        {
            return false;
        }

        if (exception is AiProviderNotConfiguredException)
        {
            await ProblemDetailsWriter.WriteAsync(
                httpContext,
                StatusCodes.Status503ServiceUnavailable,
                "AI provider not configured",
                "AI generation is unavailable because no server AI provider API key is configured.",
                code: "ai_provider_not_configured");
            return true;
        }

        return false;
    }
}
