using Microsoft.Extensions.Options;

namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed record ResolvedAiSettings(string BaseUrl, string Model, string ApiKey)
{
    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);
}

public sealed class AiRequestContext(
    IHttpContextAccessor httpContextAccessor,
    IOptions<AiProviderOptions> options)
{
    public const string ApiKeyHeader = "X-Ai-Api-Key";
    public const string BaseUrlHeader = "X-Ai-Base-Url";
    public const string ModelHeader = "X-Ai-Model";

    public ResolvedAiSettings Resolve()
    {
        var headers = httpContextAccessor.HttpContext?.Request.Headers;
        var defaults = options.Value;

        var apiKey = ResolveValue(headers?[ApiKeyHeader].ToString(), defaults.ApiKey);
        var baseUrl = ResolveValue(headers?[BaseUrlHeader].ToString(), defaults.BaseUrl, AiProviderOptions.DefaultBaseUrl);
        var model = ResolveValue(headers?[ModelHeader].ToString(), defaults.Model, AiProviderOptions.DefaultModel);

        return new ResolvedAiSettings(baseUrl, model, apiKey);
    }

    private static string ResolveValue(string? headerValue, string? configuredValue, string fallback = "")
    {
        if (!string.IsNullOrWhiteSpace(headerValue))
        {
            return headerValue.Trim();
        }

        if (!string.IsNullOrWhiteSpace(configuredValue))
        {
            return configuredValue.Trim();
        }

        return fallback;
    }
}
