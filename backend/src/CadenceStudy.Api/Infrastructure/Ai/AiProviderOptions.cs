namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class AiProviderOptions
{
    public const string SectionName = "AiProvider";
    public const string DefaultBaseUrl = "https://integrate.api.nvidia.com/v1";
    public const string DefaultModel = "meta/llama-3.1-8b-instruct";

    public string BaseUrl { get; set; } = DefaultBaseUrl;
    public string Model { get; set; } = DefaultModel;
    public string ApiKey { get; set; } = string.Empty;
}
