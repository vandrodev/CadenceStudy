namespace CadenceStudy.Api.Features.Reviews.GenerateTopicQuiz;

public sealed record GenerateTopicQuizRequest(
    int? QuestionCount = null);

public sealed record QuizQuestionResponse(
    string Question,
    IReadOnlyList<string> Options,
    int CorrectOptionIndex,
    string Explanation);

public sealed record GenerateTopicQuizResponse(
    Guid TopicId,
    string TopicTitle,
    IReadOnlyList<QuizQuestionResponse> Questions);

public sealed record GenerateTopicQuizResult(
    GenerateTopicQuizResponse? Response,
    Dictionary<string, string[]>? ValidationErrors,
    bool IsNotFound)
{
    public bool IsValid => ValidationErrors is null || ValidationErrors.Count == 0;

    public static GenerateTopicQuizResult Success(GenerateTopicQuizResponse response) =>
        new(response, null, false);

    public static GenerateTopicQuizResult ValidationFailed(Dictionary<string, string[]> errors) =>
        new(null, errors, false);

    public static GenerateTopicQuizResult NotFound() =>
        new(null, null, true);
}
