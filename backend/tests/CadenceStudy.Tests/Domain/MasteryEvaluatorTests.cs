using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;

namespace CadenceStudy.Tests.Domain;

public class MasteryEvaluatorTests
{
    private static readonly DateOnly Day1 = new(2026, 12, 20);
    private static readonly DateOnly Day2 = new(2026, 12, 21);

    [Fact]
    public void IsMastered_RequiresThresholdAndTwoDistinctDaysWithTwoDistinctQuestions()
    {
        var attempts = new[]
        {
            CreateAttempt(Day1, "hash-q1", QuizAttemptOutcome.Correct),
            CreateAttempt(Day2, "hash-q2", QuizAttemptOutcome.Correct)
        };

        Assert.True(MasteryEvaluator.IsMastered(0.95, attempts));
        Assert.False(MasteryEvaluator.IsMastered(0.9499, attempts));
    }

    [Fact]
    public void IsMastered_SameDayDifferentQuestions_ReturnsFalse()
    {
        var attempts = new[]
        {
            CreateAttempt(Day1, "hash-q1", QuizAttemptOutcome.Correct),
            CreateAttempt(Day1, "hash-q2", QuizAttemptOutcome.Correct)
        };

        Assert.False(MasteryEvaluator.IsMastered(0.98, attempts));
    }

    [Fact]
    public void IsMastered_DifferentDaysSameQuestion_ReturnsFalse()
    {
        var attempts = new[]
        {
            CreateAttempt(Day1, "hash-q1", QuizAttemptOutcome.Correct),
            CreateAttempt(Day2, "hash-q1", QuizAttemptOutcome.Correct)
        };

        Assert.False(MasteryEvaluator.IsMastered(0.98, attempts));
    }

    [Fact]
    public void IsMastered_ContestedAttemptsAreIgnored()
    {
        var attempts = new[]
        {
            CreateAttempt(Day1, "hash-q1", QuizAttemptOutcome.Correct),
            CreateAttempt(Day2, "hash-q2", QuizAttemptOutcome.Contested)
        };

        Assert.False(MasteryEvaluator.IsMastered(0.99, attempts));
    }

    [Fact]
    public void IsMastered_WhenValidCrossPairExists_ReturnsTrue()
    {
        var attempts = new[]
        {
            CreateAttempt(Day1, "hash-q1", QuizAttemptOutcome.Correct),
            CreateAttempt(Day1, "hash-q2", QuizAttemptOutcome.Correct),
            CreateAttempt(Day2, "hash-q1", QuizAttemptOutcome.Correct)
        };

        // (Day1, hash-q2) and (Day2, hash-q1) have different dates AND different hashes.
        Assert.True(MasteryEvaluator.IsMastered(0.95, attempts));
    }

    [Fact]
    public void ComputeQuestionHash_NormalizesCaseAndWhitespace()
    {
        var hash1 = MasteryEvaluator.ComputeQuestionHash("  What is   BKT? ");
        var hash2 = MasteryEvaluator.ComputeQuestionHash("what is bkt?");

        Assert.Equal(hash1, hash2);
        Assert.Equal(64, hash1.Length);
    }

    private static QuizAttempt CreateAttempt(DateOnly date, string hash, QuizAttemptOutcome outcome) =>
        new()
        {
            Id = Guid.NewGuid(),
            UserId = Guid.NewGuid(),
            StudyConceptId = Guid.NewGuid(),
            QuizQuestionId = Guid.NewGuid(),
            QuizSessionId = Guid.NewGuid(),
            QuestionHash = hash,
            Outcome = outcome,
            AttemptDate = date,
            AttemptedAt = new DateTimeOffset(date.ToDateTime(new TimeOnly(12, 0)), TimeSpan.Zero)
        };
}
