using CadenceStudy.Api.Domain.Providers;
using CadenceStudy.Api.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CadenceStudy.Api.Features.Reviews.GenerateTopicQuiz;

public sealed class GenerateTopicQuizHandler(
    AppDbContext dbContext,
    IAiStudyProvider aiStudyProvider)
{
    public async Task<GenerateTopicQuizResult> HandleAsync(
        Guid topicId,
        GenerateTopicQuizRequest? request,
        CancellationToken ct = default)
    {
        var errors = GenerateTopicQuizValidator.Validate(request);
        if (errors.Count > 0)
        {
            return GenerateTopicQuizResult.ValidationFailed(errors);
        }

        var topic = await dbContext.StudyTopics
            .AsNoTracking()
            .FirstOrDefaultAsync(t => t.Id == topicId, ct);

        if (topic is null)
        {
            return GenerateTopicQuizResult.NotFound();
        }

        var questionCount = request?.QuestionCount ?? GenerateTopicQuizValidator.DefaultQuestionCount;
        var questions = await aiStudyProvider.GenerateQuizAsync(
            topic.Title,
            topic.Summary,
            questionCount,
            ct);

        var response = new GenerateTopicQuizResponse(
            topic.Id,
            topic.Title,
            questions
                .Select(q => new QuizQuestionResponse(
                    q.Question,
                    q.Options,
                    q.CorrectOptionIndex,
                    q.Explanation))
                .ToList());

        return GenerateTopicQuizResult.Success(response);
    }
}
