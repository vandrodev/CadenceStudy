using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace CadenceStudy.Api.Infrastructure.Security;

/// <summary>
/// Rejects any client request attempting to override server-managed AI provider credentials,
/// base URL, or model via headers, query parameters, or JSON body fields without logging values.
/// </summary>
public sealed class ForbiddenAiOverrideMiddleware(RequestDelegate next)
{
    private static readonly string[] ForbiddenHeaders =
    [
        "X-Ai-Api-Key",
        "X-Ai-Base-Url",
        "X-Ai-Model"
    ];

    private static readonly HashSet<string> ForbiddenQueryKeys = new(StringComparer.OrdinalIgnoreCase)
    {
        "apiKey",
        "api_key",
        "baseUrl",
        "base_url",
        "model",
        "x-ai-api-key",
        "x-ai-base-url",
        "x-ai-model"
    };

    private static readonly HashSet<string> ForbiddenBodyFields = new(StringComparer.OrdinalIgnoreCase)
    {
        "apiKey",
        "api_key",
        "baseUrl",
        "base_url",
        "model",
        "aiApiKey",
        "aiBaseUrl",
        "aiModel"
    };

    public async Task InvokeAsync(HttpContext context)
    {
        if (HasForbiddenHeader(context.Request.Headers))
        {
            await WriteBadRequestAsync(context, "Client-supplied AI provider headers are forbidden.");
            return;
        }

        if (HasForbiddenQuery(context.Request.Query))
        {
            await WriteBadRequestAsync(context, "Client-supplied AI provider query parameters are forbidden.");
            return;
        }

        if (IsJsonRequest(context.Request) && await HasForbiddenBodyFieldAsync(context.Request))
        {
            await WriteBadRequestAsync(context, "Client-supplied AI provider fields are forbidden.");
            return;
        }

        await next(context);
    }

    private static bool HasForbiddenHeader(IHeaderDictionary headers)
    {
        foreach (var header in ForbiddenHeaders)
        {
            if (headers.ContainsKey(header))
            {
                return true;
            }
        }

        return false;
    }

    private static bool HasForbiddenQuery(IQueryCollection query)
    {
        foreach (var key in query.Keys)
        {
            if (ForbiddenQueryKeys.Contains(key))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsJsonRequest(HttpRequest request) =>
        request.ContentLength is > 0 &&
        !string.IsNullOrWhiteSpace(request.ContentType) &&
        request.ContentType.Contains("application/json", StringComparison.OrdinalIgnoreCase) &&
        (HttpMethods.IsPost(request.Method) ||
         HttpMethods.IsPut(request.Method) ||
         HttpMethods.IsPatch(request.Method) ||
         HttpMethods.IsDelete(request.Method));

    private static async Task<bool> HasForbiddenBodyFieldAsync(HttpRequest request)
    {
        request.EnableBuffering();

        try
        {
            using var document = await JsonDocument.ParseAsync(request.Body, cancellationToken: request.HttpContext.RequestAborted);
            if (document.RootElement.ValueKind == JsonValueKind.Object)
            {
                foreach (var property in document.RootElement.EnumerateObject())
                {
                    if (ForbiddenBodyFields.Contains(property.Name))
                    {
                        return true;
                    }
                }
            }
        }
        catch (JsonException)
        {
            // Invalid JSON will be rejected by endpoint binding/validation.
        }
        finally
        {
            request.Body.Position = 0;
        }

        return false;
    }

    private static Task WriteBadRequestAsync(HttpContext context, string detail) =>
        ProblemDetailsWriter.WriteAsync(
            context,
            StatusCodes.Status400BadRequest,
            "Forbidden AI configuration override",
            detail,
            code: "ai_override_forbidden");
}
