using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Providers;

namespace CadenceStudy.Api.Infrastructure.Ai;

public sealed class RoutingAiStudyProvider(
    AiRequestContext requestContext,
    OpenAiCompatibleStudyProvider openAiProvider,
    MockAiStudyProvider mockProvider) : IAiStudyProvider
{
    public Task<AiGenerationResult<IReadOnlyList<GeneratedConceptDraft>>> GeneratePlanAsync(
        string subject,
        string goal,
        int dailyMinutes,
        CancellationToken ct = default)
    {
        return ResolveProvider().GeneratePlanAsync(subject, goal, dailyMinutes, ct);
    }

    public Task<AiGenerationResult<GeneratedLessonDraft>> GenerateLessonAsync(
        string subject,
        string goal,
        string conceptTitle,
        string conceptDescription,
        CancellationToken ct = default)
    {
        return ResolveProvider().GenerateLessonAsync(subject, goal, conceptTitle, conceptDescription, ct);
    }

    public Task<AiGenerationResult<IReadOnlyList<GeneratedQuizQuestionDraft>>> GenerateGroundedQuizAsync(
        string conceptTitle,
        ConceptLesson lesson,
        int questionCount,
        IReadOnlyCollection<string> excludedQuestionHashes,
        CancellationToken ct = default)
    {
        return ResolveProvider().GenerateGroundedQuizAsync(conceptTitle, lesson, questionCount, excludedQuestionHashes, ct);
    }

    private IAiStudyProvider ResolveProvider()
    {
        return requestContext.Resolve().HasApiKey
            ? openAiProvider
            : mockProvider;
    }
}
