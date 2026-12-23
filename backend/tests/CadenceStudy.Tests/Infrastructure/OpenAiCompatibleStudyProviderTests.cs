using System.Net;
using System.Text;
using System.Text.Json;
using CadenceStudy.Api.Infrastructure.Ai;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Options;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class OpenAiCompatibleStudyProviderTests
{
    [Fact]
    public async Task GenerateTopicsAsync_SendsExpectedRequestAndStripsCodeFences()
    {
        const string llmContent = """
            ```json
            {
              "topics": [
                {
                  "title": "CAP Theorem",
                  "summary": "Understand consistency, availability, and partition tolerance trade-offs."
                },
                {
                  "title": "Consensus Protocols",
                  "summary": "Compare Raft and Paxos for replicated state machines."
                }
              ]
            }
            ```
            """;

        var handler = new FakeHttpMessageHandler(CreateChatCompletionResponse(llmContent));
        var provider = CreateProvider(
            handler,
            apiKey: "test-byok-key",
            baseUrl: "https://example.ai/v1/",
            model: "meta/llama-3.1-8b-instruct");

        var topics = await provider.GenerateTopicsAsync("Distributed Systems", new DateOnly(2027, 4, 1), 2);

        Assert.Equal(2, topics.Count);
        Assert.Equal("CAP Theorem", topics[0].Title);
        Assert.Equal("Consensus Protocols", topics[1].Title);

        Assert.NotNull(handler.LastRequest);
        Assert.Equal(HttpMethod.Post, handler.LastRequest.Method);
        Assert.Equal("https://example.ai/v1/chat/completions", handler.LastRequest.RequestUri?.ToString());
        Assert.Equal("Bearer", handler.LastRequest.Headers.Authorization?.Scheme);
        Assert.Equal("test-byok-key", handler.LastRequest.Headers.Authorization?.Parameter);

        using var payload = JsonDocument.Parse(handler.LastRequestBody!);
        Assert.Equal("meta/llama-3.1-8b-instruct", payload.RootElement.GetProperty("model").GetString());
        Assert.Equal("json_object", payload.RootElement.GetProperty("response_format").GetProperty("type").GetString());
        Assert.Equal(2, payload.RootElement.GetProperty("messages").GetArrayLength());
    }

    [Fact]
    public async Task GenerateQuizAsync_ParsesValidQuizQuestions()
    {
        const string llmContent = """
            {
              "questions": [
                {
                  "question": "In SM-2, what happens when quality score is below 3?",
                  "options": [
                    "Repetitions reset to 0 and interval becomes 1 day",
                    "Interval doubles immediately",
                    "Topic is deleted from the plan",
                    "Ease factor resets to 2.5"
                  ],
                  "correctOptionIndex": 0,
                  "explanation": "A score below 3 signals a lapse, resetting repetitions to 0 and interval to 1 day."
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

        var questions = await provider.GenerateQuizAsync("SM-2 Algorithm", "Spaced repetition scheduling rules.", 1);

        var question = Assert.Single(questions);
        Assert.Equal(4, question.Options.Count);
        Assert.Equal(0, question.CorrectOptionIndex);
        Assert.Contains("lapse", question.Explanation, StringComparison.OrdinalIgnoreCase);

        Assert.Equal(
            "https://integrate.api.nvidia.com/v1/chat/completions",
            handler.LastRequest?.RequestUri?.ToString());
    }

    private static OpenAiCompatibleStudyProvider CreateProvider(
        FakeHttpMessageHandler handler,
        string apiKey,
        string? baseUrl,
        string? model)
    {
        var httpContext = new DefaultHttpContext();
        if (!string.IsNullOrWhiteSpace(apiKey))
        {
            httpContext.Request.Headers[AiRequestContext.ApiKeyHeader] = apiKey;
        }

        if (!string.IsNullOrWhiteSpace(baseUrl))
        {
            httpContext.Request.Headers[AiRequestContext.BaseUrlHeader] = baseUrl;
        }

        if (!string.IsNullOrWhiteSpace(model))
        {
            httpContext.Request.Headers[AiRequestContext.ModelHeader] = model;
        }

        var accessor = new HttpContextAccessor { HttpContext = httpContext };
        var options = Options.Create(new AiProviderOptions());
        var requestContext = new AiRequestContext(accessor, options);
        var clientFactory = new FakeHttpClientFactory(new HttpClient(handler));

        return new OpenAiCompatibleStudyProvider(clientFactory, requestContext);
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
