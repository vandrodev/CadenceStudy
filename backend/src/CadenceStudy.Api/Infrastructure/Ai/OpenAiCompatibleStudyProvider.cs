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

    public async Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(
        string subject,
        string goal,
        int dailyMinutes,
        CancellationToken ct = default)
    {
        var systemPrompt =
            "You are an expert study curriculum designer. Write all concept titles and descriptions in the SAME language as the learner's subject and goal. " +
            "Respond ONLY with a valid JSON object matching this exact schema: " +
            "{\"concepts\":[{\"title\":\"string\",\"description\":\"string\",\"estimatedMinutes\":15,\"prerequisiteIndices\":[0]}]}. " +
            "Include between 1 and 20 ordered concepts forming an acyclic DAG where every prerequisiteIndex is a 0-based index strictly less than the current concept's index. " +
            "Each estimatedMinutes must be an integer between 5 and 60. Do not include markdown fences or extra text.";

        var userPrompt =
            $"Subject: {subject}\nGoal: {goal}\nDaily study minutes: {dailyMinutes}\n" +
            "Create a prerequisite-ordered study plan with concise titles (max 150 chars) and actionable descriptions (max 500 chars).";

        var completion = await SendChatCompletionWithUsageAsync(systemPrompt, userPrompt, ct);
        var concepts = ParsePlanConcepts(completion.Content);
        return new AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>(
            concepts,
            completion.InputTokens,
            completion.OutputTokens,
            completion.Model);
    }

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

    public async Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(
        string subject,
        string goal,
        string conceptTitle,
        string conceptDescription,
        CancellationToken ct = default)
    {
        var systemPrompt =
            "You are an expert tutor. Write the lesson in the SAME language as the learner's subject and goal. " +
            "Respond ONLY with a valid JSON object matching this exact schema: " +
            "{\"explanation\":\"string\",\"example\":\"string\",\"commonMistakes\":[\"string\",\"string\"],\"summary\":\"string\"}. " +
            "Include 2 to 5 concise commonMistakes items. Do not use HTML or markdown code fences.";

        var userPrompt =
            $"Subject: {subject}\nGoal: {goal}\nConcept: {conceptTitle}\nDescription: {conceptDescription}\n" +
            "Generate a structured plain-text lesson covering Explanation, Example, CommonMistakes, and Summary.";

        var completion = await SendChatCompletionWithUsageAsync(systemPrompt, userPrompt, ct);
        var draft = ParseLesson(completion.Content);
        return new AiGenerationResult<GeneratedLessonDraft>(
            draft,
            completion.InputTokens,
            completion.OutputTokens,
            completion.Model);
    }

    public async Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(
        string conceptTitle,
        ConceptLesson lesson,
        int questionCount,
        IReadOnlyCollection<string> excludedQuestionHashes,
        CancellationToken ct = default)
    {
        var count = Math.Clamp(questionCount, 1, 5);
        var systemPrompt =
            "You are an expert quiz author. Write the quiz in the SAME language as the provided lesson. " +
            "Respond ONLY with a valid JSON object matching this exact schema: " +
            "{\"questions\":[{\"questionText\":\"string\",\"options\":[\"string\",\"string\",\"string\",\"string\"],\"correctOptionIndex\":0,\"explanation\":\"string\",\"relatedSection\":\"Explanation|Example|CommonMistakes|Summary\",\"relatedExcerpt\":\"string\"}]}. " +
            "Every question must have exactly 4 distinct options, correctOptionIndex between 0 and 3, and relatedExcerpt must be a literal verbatim excerpt from the specified relatedSection of the lesson. Do not include markdown fences.";

        var commonMistakesBlock = string.Join("\n- ", lesson.CommonMistakes);
        var userPrompt =
            $"Generate {count} distinct multiple-choice question(s) grounded strictly in this lesson for \"{conceptTitle}\".\n" +
            $"Explanation:\n{lesson.Explanation}\n\n" +
            $"Example:\n{lesson.Example}\n\n" +
            $"CommonMistakes:\n- {commonMistakesBlock}\n\n" +
            $"Summary:\n{lesson.Summary}\n\n" +
            $"Avoid repeating questions whose normalized text matches these hashes count={excludedQuestionHashes.Count}.";

        var completion = await SendChatCompletionWithUsageAsync(systemPrompt, userPrompt, ct);
        var drafts = ParseGroundedQuizQuestions(completion.Content, count);
        return new AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>(
            drafts,
            completion.InputTokens,
            completion.OutputTokens,
            completion.Model);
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
        var result = await SendChatCompletionWithUsageAsync(systemPrompt, userPrompt, ct);
        return result.Content;
    }

    private async Task<ChatCompletionResult> SendChatCompletionWithUsageAsync(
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

        var inputTokens = completion.Usage?.PromptTokens is > 0
            ? completion.Usage.PromptTokens.Value
            : Math.Max(1, (int)Math.Ceiling((systemPrompt.Length + userPrompt.Length) / 4.0));

        var outputTokens = completion.Usage?.CompletionTokens is > 0
            ? completion.Usage.CompletionTokens.Value
            : Math.Max(1, (int)Math.Ceiling(content.Length / 4.0));

        var model = string.IsNullOrWhiteSpace(completion.Model) ? settings.Model : completion.Model.Trim();
        return new ChatCompletionResult(content, inputTokens, outputTokens, model);
    }

    private static IReadOnlyList<GeneratedConceptDraft> ParsePlanConcepts(string rawContent)
    {
        var cleaned = StripMarkdownCodeFences(rawContent);

        List<PlanConceptDto>? items;
        if (cleaned.StartsWith('['))
        {
            items = JsonSerializer.Deserialize<List<PlanConceptDto>>(cleaned, JsonOptions);
        }
        else
        {
            var envelope = JsonSerializer.Deserialize<PlanConceptsEnvelope>(cleaned, JsonOptions);
            items = envelope?.Concepts;
        }

        if (items is null || items.Count == 0)
        {
            throw new InvalidOperationException("AI provider returned no study concepts.");
        }

        if (items.Count > Domain.Learning.PrerequisiteGraphValidator.MaxConceptsPerPlan)
        {
            throw new InvalidOperationException(
                $"AI provider returned more than {Domain.Learning.PrerequisiteGraphValidator.MaxConceptsPerPlan} study concepts.");
        }

        var concepts = new List<GeneratedConceptDraft>(items.Count);
        foreach (var item in items)
        {
            if (string.IsNullOrWhiteSpace(item.Title) || string.IsNullOrWhiteSpace(item.Description))
            {
                throw new InvalidOperationException("AI provider returned a concept with empty title or description.");
            }

            var estimatedMinutes = item.EstimatedMinutes.HasValue
                ? Math.Clamp(item.EstimatedMinutes.Value, StudyConcept.MinEstimatedMinutes, StudyConcept.MaxEstimatedMinutes)
                : StudyConcept.DefaultEstimatedMinutes;

            concepts.Add(new GeneratedConceptDraft(
                Title: item.Title.Trim(),
                Description: item.Description.Trim(),
                EstimatedMinutes: estimatedMinutes,
                PrerequisiteIndices: item.PrerequisiteIndices ?? []));
        }

        return concepts;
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

    private static GeneratedLessonDraft ParseLesson(string rawContent)
    {
        var cleaned = StripMarkdownCodeFences(rawContent);
        var dto = JsonSerializer.Deserialize<LessonDto>(cleaned, JsonOptions)
            ?? throw new InvalidOperationException("AI provider returned an invalid lesson payload.");

        if (string.IsNullOrWhiteSpace(dto.Explanation) ||
            string.IsNullOrWhiteSpace(dto.Example) ||
            string.IsNullOrWhiteSpace(dto.Summary) ||
            dto.CommonMistakes is null ||
            dto.CommonMistakes.Count(m => !string.IsNullOrWhiteSpace(m)) < ConceptLesson.MinCommonMistakesCount)
        {
            throw new InvalidOperationException("AI provider returned a lesson missing required sections.");
        }

        var mistakes = dto.CommonMistakes
            .Where(m => !string.IsNullOrWhiteSpace(m))
            .Select(m => m.Trim())
            .Take(ConceptLesson.MaxCommonMistakesCount)
            .ToList();

        return new GeneratedLessonDraft(
            Explanation: dto.Explanation.Trim(),
            Example: dto.Example.Trim(),
            CommonMistakes: mistakes,
            Summary: dto.Summary.Trim());
    }

    private static IReadOnlyList<GeneratedQuizQuestionDraft> ParseGroundedQuizQuestions(string rawContent, int questionCount)
    {
        var cleaned = StripMarkdownCodeFences(rawContent);
        List<GroundedQuizQuestionDto>? items = null;
        if (cleaned.StartsWith('['))
        {
            items = JsonSerializer.Deserialize<List<GroundedQuizQuestionDto>>(cleaned, JsonOptions);
        }
        else
        {
            var envelope = JsonSerializer.Deserialize<GroundedQuizEnvelope>(cleaned, JsonOptions);
            items = envelope?.Questions;
        }

        if (items is null || items.Count == 0)
        {
            throw new InvalidOperationException("AI provider returned no grounded quiz questions.");
        }

        var questions = new List<GeneratedQuizQuestionDraft>();
        foreach (var item in items.Take(questionCount))
        {
            var text = item.QuestionText ?? item.Question;
            if (string.IsNullOrWhiteSpace(text))
            {
                throw new InvalidOperationException("AI provider returned a quiz question without text.");
            }

            if (item.Options is null || item.Options.Count != ConceptQuizQuestion.RequiredOptionsCount || item.Options.Any(string.IsNullOrWhiteSpace))
            {
                throw new InvalidOperationException("AI provider returned a quiz question without exactly 4 valid options.");
            }

            if (item.CorrectOptionIndex is < 0 or > 3)
            {
                throw new InvalidOperationException("AI provider returned a quiz question with an invalid correctOptionIndex.");
            }

            var section = Enum.TryParse<LessonSection>(item.RelatedSection, ignoreCase: true, out var parsed)
                ? parsed
                : LessonSection.Explanation;

            questions.Add(new GeneratedQuizQuestionDraft(
                QuestionText: text.Trim(),
                Options: item.Options.Select(o => o.Trim()).ToList(),
                CorrectOptionIndex: item.CorrectOptionIndex,
                Explanation: item.Explanation?.Trim() ?? string.Empty,
                RelatedSection: section,
                RelatedExcerpt: item.RelatedExcerpt?.Trim() ?? string.Empty));
        }

        return questions;
    }

    private sealed record ChatCompletionResult(string Content, int InputTokens, int OutputTokens, string Model);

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

    private sealed record ChatCompletionResponse(List<ChoiceDto>? Choices, string? Model = null, UsageDto? Usage = null);
    private sealed record UsageDto(
        [property: JsonPropertyName("prompt_tokens")] int? PromptTokens,
        [property: JsonPropertyName("completion_tokens")] int? CompletionTokens);
    private sealed record ChoiceDto(MessageDto? Message);
    private sealed record MessageDto(string? Content);

    private sealed record PlanConceptsEnvelope(List<PlanConceptDto>? Concepts);
    private sealed record PlanConceptDto(
        string? Title,
        string? Description,
        int? EstimatedMinutes,
        List<int>? PrerequisiteIndices);

    private sealed record TopicsEnvelope(List<TopicDto>? Topics);
    private sealed record TopicDto(string? Title, string? Summary);

    private sealed record QuizEnvelope(List<QuizQuestionDto>? Questions);
    private sealed record QuizQuestionDto(
        string? Question,
        List<string>? Options,
        int CorrectOptionIndex,
        string? Explanation);

    private sealed record LessonDto(
        string? Explanation,
        string? Example,
        List<string>? CommonMistakes,
        string? Summary);

    private sealed record GroundedQuizEnvelope(List<GroundedQuizQuestionDto>? Questions);
    private sealed record GroundedQuizQuestionDto(
        string? QuestionText,
        string? Question,
        List<string>? Options,
        int CorrectOptionIndex,
        string? Explanation,
        string? RelatedSection,
        string? RelatedExcerpt);
}
