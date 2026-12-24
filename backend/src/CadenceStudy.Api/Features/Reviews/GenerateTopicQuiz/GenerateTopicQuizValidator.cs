namespace CadenceStudy.Api.Features.Reviews.GenerateTopicQuiz;

public static class GenerateTopicQuizValidator
{
    public const int MinQuestionCount = 1;
    public const int MaxQuestionCount = 5;
    public const int DefaultQuestionCount = 3;

    public static Dictionary<string, string[]> Validate(GenerateTopicQuizRequest? request)
    {
        var errors = new Dictionary<string, string[]>();

        if (request?.QuestionCount is < MinQuestionCount or > MaxQuestionCount)
        {
            errors[nameof(GenerateTopicQuizRequest.QuestionCount)] =
                [$"QuestionCount must be between {MinQuestionCount} and {MaxQuestionCount}."];
        }

        return errors;
    }
}
