using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Domain.Providers;

public interface IAiStudyProvider
{
    Task<IReadOnlyList<GeneratedTopic>> GenerateTopicsAsync(
        string subjectPrompt,
        DateOnly targetDeadline,
        int maxTopics,
        CancellationToken ct = default);

    Task<IReadOnlyList<QuizQuestion>> GenerateQuizAsync(
        string topicTitle,
        string topicSummary,
        int questionCount,
        CancellationToken ct = default);
}
