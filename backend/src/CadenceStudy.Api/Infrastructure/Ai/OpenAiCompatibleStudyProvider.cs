using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;

namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class OpenAiCompatibleStudyProvider(
    IHttpClientFactory httpClientFactory,
    AiRequestContext requestContext) : IAiStudyProvider
{
    public const string HttpClientName = "OpenAiCompatible";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true
    };

    public async Task<IReadOnlyList<GeneratedTopic>> GenerateTopicsAsync(
        string subjectPrompt,
        DateOnly targetDeadline,
        int maxTopics,
        CancellationToken ct = default)
    {
        var count = Math.Clamp(maxTopics, 1, 20);
        var systemPrompt =
            "You are an expert study curriculum designer. Respond ONLY with a valid JSON object matching this exact schema: " +
            "{\"topics\":[{\"title\":\"string\",\"summary\":\"string\"}]}. Do not include markdown fences or any extra text.";

        var userPrompt =
            $"Create up to {count} ordered study topics to master the following subject by {targetDeadline:yyyy-MM-dd}: {subjectPrompt}. " +
            "Each title must be concise (max 150 characters) and each summary clear and actionable (max 1000 characters).";

        var rawContent = await SendChatCompletionAsync(systemPrompt, userPrompt, ct);
        return ParseTopics(rawContent, count);
    }

    public async Task<IReadOnlyList<QuizQuestion>> GenerateQuizAsync(
        string topicTitle,
        string topicSummary,
        int questionCount,
        CancellationToken ct = default)
    {
        var count = Math.Clamp(questionCount, 1, 10);
        var systemPrompt =
            "You are an expert quiz author. Respond ONLY with a valid JSON object matching this exact schema: " +
            "{\"questions\":[{\"question\":\"string\",\"options\":[\"string\",\"string\",\"string\",\"string\"],\"correctOptionIndex\":0,\"explanation\":\"string\"}]}. " +
            "Every question must have exactly 4 options and correctOptionIndex between 0 and 3. Do not include markdown fences or any extra text.";

        var userPrompt =
            $"Generate {count} multiple-choice quiz question(s) to test active recall of the following topic.\n" +
            $"Title: {topicTitle}\n" +
            $"Summary: {topicSummary}";

        var rawContent = await SendChatCompletionAsync(systemPrompt, userPrompt, ct);
        return ParseQuizQuestions(rawContent, count);
    }

    public static string StripMarkdownCodeFences(string content)
    {
        var trimmed = content.Trim();
        if (!trimmed.StartsWith("```", StringComparison.Ordinal))
        {
            return trimmed;
        }

        var firstNewLine = trimmed.IndexOf('\n');
        if (firstNewLine < 0)
        {
            return trimmed.Trim('`').Trim();
        }

        var withoutOpeningFence = trimmed[(firstNewLine + 1)..];
        var closingFenceIndex = withoutOpeningFence.LastIndexOf("```", StringComparison.Ordinal);
        if (closingFenceIndex >= 0)
        {
            withoutOpeningFence = withoutOpeningFence[..closingFenceIndex];
        }

        return withoutOpeningFence.Trim();
    }

    private async Task<string> SendChatCompletionAsync(
        string systemPrompt,
        string userPrompt,
        CancellationToken ct)
    {
        var settings = requestContext.Resolve();
        if (!settings.HasApiKey)
        {
            throw new InvalidOperationException("Cannot call OpenAI-compatible provider without an API key.");
        }

        var endpoint = $"{settings.BaseUrl.TrimEnd('/')}/chat/completions";

        using var request = new HttpRequestMessage(HttpMethod.Post, endpoint);
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", settings.ApiKey);
        request.Content = JsonContent.Create(new ChatCompletionRequest(
            Model: settings.Model,
            Messages:
            [
                new ChatMessage("system", systemPrompt),
                new ChatMessage("user", userPrompt)
            ],
            Temperature: 0.3,
            ResponseFormat: new ResponseFormat("json_object")));

        var client = httpClientFactory.CreateClient(HttpClientName);
        using var response = await client.SendAsync(request, ct);
        response.EnsureSuccessStatusCode();

        var completion = await response.Content.ReadFromJsonAsync<ChatCompletionResponse>(JsonOptions, ct)
            ?? throw new InvalidOperationException("AI provider returned an empty response body.");

        var content = completion.Choices?.FirstOrDefault()?.Message?.Content;
        if (string.IsNullOrWhiteSpace(content))
        {
            throw new InvalidOperationException("AI provider response did not contain message content.");
        }

        return content;
    }

    private static IReadOnlyList<GeneratedTopic> ParseTopics(string rawContent, int maxTopics)
    {
        var cleaned = StripMarkdownCodeFences(rawContent);

        List<TopicDto>? items = null;
        if (cleaned.StartsWith('['))
        {
            items = JsonSerializer.Deserialize<List<TopicDto>>(cleaned, JsonOptions);
        }
        else
        {
            var envelope = JsonSerializer.Deserialize<TopicsEnvelope>(cleaned, JsonOptions);
            items = envelope?.Topics;
        }

        if (items is null || items.Count == 0)
        {
            throw new InvalidOperationException("AI provider returned no study topics.");
        }

        var topics = items
            .Where(t => !string.IsNullOrWhiteSpace(t.Title) && !string.IsNullOrWhiteSpace(t.Summary))
            .Take(maxTopics)
            .Select(t => new GeneratedTopic(t.Title!.Trim(), t.Summary!.Trim()))
            .ToList();

        if (topics.Count == 0)
        {
            throw new InvalidOperationException("AI provider returned only empty study topics.");
        }

        return topics;
    }

    private static IReadOnlyList<QuizQuestion> ParseQuizQuestions(string rawContent, int questionCount)
    {
        var cleaned = StripMarkdownCodeFences(rawContent);

        List<QuizQuestionDto>? items = null;
        if (cleaned.StartsWith('['))
        {
            items = JsonSerializer.Deserialize<List<QuizQuestionDto>>(cleaned, JsonOptions);
        }
        else
        {
            var envelope = JsonSerializer.Deserialize<QuizEnvelope>(cleaned, JsonOptions);
            items = envelope?.Questions;
        }

        if (items is null || items.Count == 0)
        {
            throw new InvalidOperationException("AI provider returned no quiz questions.");
        }

        var questions = new List<QuizQuestion>();
        foreach (var item in items.Take(questionCount))
        {
            if (string.IsNullOrWhiteSpace(item.Question))
            {
                throw new InvalidOperationException("AI provider returned a quiz question without question text.");
            }

            if (item.Options is null || item.Options.Count != 4 || item.Options.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidOperationException("AI provider returned a quiz question without exactly 4 valid options.");
            }

            if (item.CorrectOptionIndex is < 0 or > 3)
            {
                throw new InvalidOperationException("AI provider returned a quiz question with an invalid correctOptionIndex.");
            }

            questions.Add(new QuizQuestion(
                item.Question.Trim(),
                item.Options.Select(o => o.Trim()).ToList(),
                item.CorrectOptionIndex,
                item.Explanation?.Trim() ?? string.Empty));
        }

        return questions;
    }

    private sealed record ChatCompletionRequest(
        [property: JsonPropertyName("model")] string Model,
        [property: JsonPropertyName("messages")] IReadOnlyList<ChatMessage> Messages,
        [property: JsonPropertyName("temperature")] double Temperature,
        [property: JsonPropertyName("response_format")] ResponseFormat ResponseFormat);

    private sealed record ChatMessage(
        [property: JsonPropertyName("role")] string Role,
        [property: JsonPropertyName("content")] string Content);

    private sealed record ResponseFormat(
        [property: JsonPropertyName("type")] string Type);

    private sealed record ChatCompletionResponse(List<ChoiceDto>? Choices);
    private sealed record ChoiceDto(MessageDto? Message);
    private sealed record MessageDto(string? Content);

    private sealed record TopicsEnvelope(List<TopicDto>? Topics);
    private sealed record TopicDto(string? Title, string? Summary);

    private sealed record QuizEnvelope(List<QuizQuestionDto>? Questions);
    private sealed record QuizQuestionDto(
        string? Question,
        List<string>? Options,
        int CorrectOptionIndex,
        string? Explanation);
}
