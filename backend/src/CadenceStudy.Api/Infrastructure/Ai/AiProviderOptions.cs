namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class AiProviderOptions
{
    public const string SectionName = "AiProvider";
    public const string DefaultBaseUrl = "https://integrate.api.nvidia.com/v1";
    public const string DefaultModel = "meta/llama-3.1-8b-instruct";

    public string BaseUrl { get; set; } = DefaultBaseUrl;
    public string Model { get; set; } = DefaultModel;
    public string ApiKey { get; set; } = string.Empty;
    public bool UseMockInDevelopment { get; set; }

    public int MaxOutputTokensPlan { get; set; } = 1500;
    public int MaxOutputTokensLesson { get; set; } = 2500;
    public int MaxOutputTokensQuiz { get; set; } = 1500;

    public decimal InputCostPerMillionTokensUsd { get; set; }
    public decimal OutputCostPerMillionTokensUsd { get; set; }

    public bool IsPricingConfigured =>
        InputCostPerMillionTokensUsd > 0m || OutputCostPerMillionTokensUsd > 0m;

    public decimal EstimateCostUsd(int inputTokens, int outputTokens)
    {
        var inputCost = (Math.Max(0, inputTokens) / 1_000_000m) * Math.Max(0m, InputCostPerMillionTokensUsd);
        var outputCost = (Math.Max(0, outputTokens) / 1_000_000m) * Math.Max(0m, OutputCostPerMillionTokensUsd);
        return Math.Round(inputCost + outputCost, 6, MidpointRounding.AwayFromZero);
    }

    public static int EstimateTokensFromChars(int charCount) =>
        charCount <= 0 ? 0 : (int)Math.Ceiling(charCount / 4.0);
}
