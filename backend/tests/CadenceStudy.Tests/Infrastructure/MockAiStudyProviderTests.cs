using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Ai;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class MockAiStudyProviderTests
{
    private readonly MockAiStudyProvider _provider = new();

    [Fact]
    public async Task GeneratePlanAsync_ReturnsPrerequisiteOrderedConceptsWithinLimits()
    {
        var result = await _provider.GeneratePlanAsync("Distributed Systems", "Understand consensus", 30);

        Assert.Equal("mock-study-v1", result.Model);
        Assert.True(result.InputTokens > 0);
        Assert.True(result.OutputTokens > 0);
        Assert.InRange(result.Data.Count, 1, 20);
        Assert.Empty(result.Data[0].PrerequisiteIndices);
        Assert.All(result.Data, concept =>
        {
            Assert.False(string.IsNullOrWhiteSpace(concept.Title));
            Assert.False(string.IsNullOrWhiteSpace(concept.Description));
            Assert.True(concept.Title.Length <= StudyConcept.MaxTitleLength);
            Assert.True(concept.Description.Length <= StudyConcept.MaxDescriptionLength);
            Assert.InRange(concept.EstimatedMinutes, StudyConcept.MinEstimatedMinutes, StudyConcept.MaxEstimatedMinutes);
        });
    }

    [Fact]
    public async Task GenerateLessonAndGroundedQuiz_ReturnValidStructuredDrafts()
    {
        var lessonResult = await _provider.GenerateLessonAsync(
            "Spaced Repetition",
            "Retain key concepts",
            "SM-2 Scheduling",
            "SM-2 schedules reviews using ease factor and repetitions.");

        Assert.False(string.IsNullOrWhiteSpace(lessonResult.Data.Explanation));
        Assert.False(string.IsNullOrWhiteSpace(lessonResult.Data.Example));
        Assert.False(string.IsNullOrWhiteSpace(lessonResult.Data.Summary));
        Assert.InRange(lessonResult.Data.CommonMistakes.Count, ConceptLesson.MinCommonMistakesCount, ConceptLesson.MaxCommonMistakesCount);

        var lessonEntity = new ConceptLesson
        {
            Explanation = lessonResult.Data.Explanation,
            Example = lessonResult.Data.Example,
            CommonMistakes = lessonResult.Data.CommonMistakes.ToList(),
            Summary = lessonResult.Data.Summary
        };

        var quizResult = await _provider.GenerateGroundedQuizAsync("SM-2 Scheduling", lessonEntity, 3, []);
        Assert.Equal(3, quizResult.Data.Count);
        Assert.All(quizResult.Data, question =>
        {
            Assert.False(string.IsNullOrWhiteSpace(question.QuestionText));
            Assert.Equal(4, question.Options.Count);
            Assert.All(question.Options, option => Assert.False(string.IsNullOrWhiteSpace(option)));
            Assert.InRange(question.CorrectOptionIndex, 0, 3);
            Assert.False(string.IsNullOrWhiteSpace(question.Explanation));
        });
    }
}
