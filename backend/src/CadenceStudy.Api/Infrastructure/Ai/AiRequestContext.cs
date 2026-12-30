using Microsoft.Extensions.Options;

namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed record ResolvedAiSettings(string BaseUrl, string Model, string ApiKey)
{
    public bool HasApiKey => !string.IsNullOrWhiteSpace(ApiKey);
}

public sealed class AiRequestContext(IOptions<AiProviderOptions> options)
{
    public ResolvedAiSettings Resolve()
    {
        var defaults = options.Value;

        var apiKey = ResolveValue(defaults.ApiKey);
        var baseUrl = ResolveValue(defaults.BaseUrl, AiProviderOptions.DefaultBaseUrl);
        var model = ResolveValue(defaults.Model, AiProviderOptions.DefaultModel);

        return new ResolvedAiSettings(baseUrl, model, apiKey);
    }

    private static string ResolveValue(string? configuredValue, string fallback = "") =>
        !string.IsNullOrWhiteSpace(configuredValue)
            ? configuredValue.Trim()
            : fallback;
}
