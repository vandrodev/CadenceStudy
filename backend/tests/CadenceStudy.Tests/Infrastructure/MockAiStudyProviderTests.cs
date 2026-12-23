using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Infrastructure.Ai;

namespace CadenceStudy.Tests.Infrastructure;

public sealed class MockAiStudyProviderTests
{
    private readonly MockAiStudyProvider _provider = new();

    [Fact]
    public async Task GenerateTopicsAsync_ReturnsDeterministicRequestedCountWithinLimits()
    {
        var deadline = new DateOnly(2027, 3, 1);

        var firstRun = await _provider.GenerateTopicsAsync("Distributed Systems", deadline, 5);
        var secondRun = await _provider.GenerateTopicsAsync("Distributed Systems", deadline, 5);

        Assert.Equal(5, firstRun.Count);
        Assert.Equal(firstRun, secondRun);
        Assert.All(firstRun, topic =>
        {
            Assert.False(string.IsNullOrWhiteSpace(topic.Title));
            Assert.False(string.IsNullOrWhiteSpace(topic.Summary));
            Assert.True(topic.Title.Length <= StudyTopic.MaxTitleLength);
            Assert.True(topic.Summary.Length <= StudyTopic.MaxSummaryLength);
        });
    }

    [Fact]
    public async Task GenerateQuizAsync_ReturnsValidFourOptionQuestions()
    {
        var questions = await _provider.GenerateQuizAsync(
            "Spaced Repetition",
            "SM-2 schedules reviews using ease factor and repetitions.",
            3);

        Assert.Equal(3, questions.Count);
        Assert.All(questions, question =>
        {
            Assert.False(string.IsNullOrWhiteSpace(question.Question));
            Assert.Equal(4, question.Options.Count);
            Assert.All(question.Options, option => Assert.False(string.IsNullOrWhiteSpace(option)));
            Assert.InRange(question.CorrectOptionIndex, 0, 3);
            Assert.False(string.IsNullOrWhiteSpace(question.Explanation));
        });
    }
}
