using System.Net;
using System.Text;
using System.Text.Json;
using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Ai;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class OpenAiCompatibleStudyProviderTests
{
    [Fact]
    public async Task GeneratePlanAsync_SendsExpectedRequestAndStripsCodeFences()
    {
        const string llmContent = """
            ```json
            {
              "concepts": [
                {
                  "title": "CAP Theorem",
                  "description": "Understand consistency, availability, and partition tolerance trade-offs.",
                  "estimatedMinutes": 20,
                  "prerequisiteIndices": []
                },
                {
                  "title": "Consensus Protocols",
                  "description": "Compare Raft and Paxos for replicated state machines.",
                  "estimatedMinutes": 25,
                  "prerequisiteIndices": [0]
                }
              ]
            }
            ```
            """;

        var handler = new FakeHttpMessageHandler(CreateChatCompletionResponse(llmContent));
        var provider = CreateProvider(
            handler,
            apiKey: "test-server-key",
            baseUrl: "https://example.ai/v1/",
            model: "meta/llama-3.1-8b-instruct");

        var result = await provider.GeneratePlanAsync("Distributed Systems", "Master consensus", 30);

        Assert.Equal(2, result.Data.Count);
        Assert.Equal("CAP Theorem", result.Data[0].Title);
        Assert.Empty(result.Data[0].PrerequisiteIndices);
        Assert.Equal("Consensus Protocols", result.Data[1].Title);
        Assert.Equal([0], result.Data[1].PrerequisiteIndices);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Post, handler.LastRequest.Method);
        Assert.Equal("https://example.ai/v1/chat/completions", handler.LastRequest.RequestUri?.ToString());
        Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization?.Scheme);
        Assert.Equal("test-server-key", handler.LastRequest.Headers.Authorization?.Parameter);

        using var payload = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("meta/llama-3.1-8b-instruct", payload.RootElement.GetProperty("model").GetString());
        Assert.Equal("json_object", payload.RootElement.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Equal(1500, payload.RootElement.GetProperty("max_tokens").GetInt32());
        Assert.Equal(2, payload.RootElement.GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task GenerateGroundedQuizAsync_ParsesValidQuizQuestions()
    {
        const string llmContent = """
            {
              "questions": [
                {
                  "questionText": "In SM-2, what happens when quality score is below 3?",
                  "options": [
                    "Repetitions reset to 0 and interval becomes 1 day",
                    "Interval doubles immediately",
                    "Topic is deleted from the plan",
                    "Ease factor resets to 2.5"
                  ],
                  "correctOptionIndex": 0,
                  "explanation": "A score below 3 signals a lapse, resetting repetitions to 0 and interval to 1 day.",
                  "relatedSection": "Explanation",
                  "relatedExcerpt": "score below 3 signals a lapse"
                }
              ]
            }
            """;

        var handler = new FakeHttpMessageHandler(CreateChatCompletionResponse(llmContent));
        var provider = CreateProvider(
            handler,
            apiKey: "config-api-key",
            baseUrl: null,
            model: null);

        var lesson = new ConceptLesson
        {
            Explanation = "A score below 3 signals a lapse in SM-2.",
            Example = "Example here.",
            CommonMistakes = ["Mistake 1", "Mistake 2"],
            Summary = "Summary here."
        };

        var result = await provider.GenerateGroundedQuizAsync("SM-2 Algorithm", lesson, 1, []);

        var question = Assert.Single(result.Data);
        Assert.Equal(4, question.Options.Count);
        Assert.Equal(0, question.CorrectOptionIndex);
        Assert.Equal(LessonSection.Explanation, question.RelatedSection);
        Assert.Contains("lapse", question.Explanation, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(
            "https://integrate.api.nvidia.com/v1/chat/completions",
            handler.LastRequest?.RequestUri?.ToString());

        using var payload = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal(1500, payload.RootElement.GetProperty("max_tokens").GetInt32());
    }

    private static OpenAiCompatibleStudyProvider CreateProvider(
        FakeHttpMessageHandler handler,
        string apiKey,
        string? baseUrl,
        string? model)
    {
        var aiOptions = new AiProviderOptions { ApiKey = apiKey };
        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            aiOptions.BaseUrl = baseUrl;
        }
        if (!string.IsNullOrWhiteSpace(model))
        {
            aiOptions.Model = model;
        }

        var options = Options.Create(aiOptions);
        var requestContext = new AiRequestContext(options);
        var clientFactory = new FakeHttpClientFactory(new HttpClient(handler));

        return new OpenAiCompatibleStudyProvider(clientFactory, requestContext, options);
    }

    private static HttpResponseMessage CreateChatCompletionResponse(string content)
    {
        var envelope = JsonSerializer.Serialize(new
        {
            choices = new[]
            {
                new
                {
                    message = new { content }
                }
            }
        });

        return new HttpResponseMessage(HttpStatusCode.OK)
        {
            Content = new StringContent(envelope, Encoding.UTF8, "application/json")
        };
    }

    private sealed class FakeHttpClientFactory(HttpClient client) : IHttpClientFactory
    {
        public HttpClient CreateClient(string name) => client;
    }

    private sealed class FakeHttpMessageHandler(HttpResponseMessage response) : HttpMessageHandler
    {
        public HttpRequestMessage? LastRequest { get; private set; }
        public string? LastRequestBody { get; private set; }

        protected override async Task<HttpResponseMessage> SendAsync(
            HttpRequestMessage request,
            CancellationToken cancellationToken)
        {
            LastRequest = request;
            if (request.Content is not null)
            {
                LastRequestBody = await request.Content.ReadAsStringAsync(cancellationToken);
            }

            return response;
        }
    }
}
