using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;

namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class RoutingAiStudyProvider(
    AiRequestContext requestContext,
    OpenAiCompatibleStudyProvider openAiProvider,
    MockAiStudyProvider mockProvider) : IAiStudyProvider
{
    public Task<IReadOnlyList<GeneratedTopic>> GenerateTopicsAsync(
        string subjectPrompt,
        DateOnly targetDeadline,
        int maxTopics,
        CancellationToken ct = default)
    {
        return ResolveProvider().GenerateTopicsAsync(subjectPrompt, targetDeadline, maxTopics, ct);
    }

    public Task<IReadOnlyList<QuizQuestion>> GenerateQuizAsync(
        string topicTitle,
        string topicSummary,
        int questionCount,
        CancellationToken ct = default)
    {
        return ResolveProvider().GenerateQuizAsync(topicTitle, topicSummary, questionCount, ct);
    }

    private IAiStudyProvider ResolveProvider()
    {
        return requestContext.Resolve().HasApiKey
            ? openAiProvider
            : mockProvider;
    }
}
