using CadenceStudy.Api.Domain.Scheduling;

namespace CadenceStudy.Tests.Domain;

public class Sm2SchedulerTests
{
    private static readonly DateOnly Today = new(2026, 12, 23);
    private static readonly DateOnly FarDeadline = new(2027, 6, 1);

    [Theory]
    [InlineData(0, 1.70)]
    [InlineData(1, 1.96)]
    [InlineData(2, 2.18)]
    public void CalculateNext_FailedRecall_ResetsRepetitionsAndSetsIntervalToOne(
        int qualityScore,
        double expectedEaseFactor)
    {
        var result = Sm2Scheduler.CalculateNext(
            currentRepetitions: 4,
            currentIntervalDays: 25,
            currentEaseFactor: 2.5,
            qualityScore: qualityScore,
            today: Today,
            targetDeadline: FarDeadline);

        Assert.Equal(0, result.Repetitions);
        Assert.Equal(1, result.IntervalDays);
        Assert.Equal(expectedEaseFactor, result.EaseFactor);
        Assert.Equal(Today.AddDays(1), result.NextReviewDate);
        Assert.False(result.WasClampedToDeadline);
    }

    [Theory]
    [InlineData(3, 2.36)]
    [InlineData(4, 2.50)]
    [InlineData(5, 2.60)]
    public void CalculateNext_FirstSuccessfulReview_SetsIntervalToOneAndUpdatesEaseFactor(
        int qualityScore,
        double expectedEaseFactor)
    {
        var result = Sm2Scheduler.CalculateNext(
            currentRepetitions: 0,
            currentIntervalDays: 0,
            currentEaseFactor: 2.5,
            qualityScore: qualityScore,
            today: Today,
            targetDeadline: FarDeadline);

        Assert.Equal(1, result.Repetitions);
        Assert.Equal(1, result.IntervalDays);
        Assert.Equal(expectedEaseFactor, result.EaseFactor);
        Assert.Equal(Today.AddDays(1), result.NextReviewDate);
        Assert.False(result.WasClampedToDeadline);
    }

    [Fact]
    public void CalculateNext_SecondSuccessfulReview_SetsIntervalToSix()
    {
        var result = Sm2Scheduler.CalculateNext(
            currentRepetitions: 1,
            currentIntervalDays: 1,
            currentEaseFactor: 2.5,
            qualityScore: 4,
            today: Today,
            targetDeadline: FarDeadline);

        Assert.Equal(2, result.Repetitions);
        Assert.Equal(6, result.IntervalDays);
        Assert.Equal(2.50, result.EaseFactor);
        Assert.Equal(Today.AddDays(6), result.NextReviewDate);
        Assert.False(result.WasClampedToDeadline);
    }

    [Fact]
    public void CalculateNext_SubsequentSuccessfulReviews_MultipliesPreviousIntervalByNewEaseFactor()
    {
        // q = 5: EF' = 2.5 + 0.1 = 2.60; round(6 * 2.60) = 16 (15.6 -> 16)
        var third = Sm2Scheduler.CalculateNext(
            currentRepetitions: 2,
            currentIntervalDays: 6,
            currentEaseFactor: 2.5,
            qualityScore: 5,
            today: Today,
            targetDeadline: FarDeadline);

        Assert.Equal(3, third.Repetitions);
        Assert.Equal(16, third.IntervalDays);
        Assert.Equal(2.60, third.EaseFactor);
        Assert.Equal(Today.AddDays(16), third.NextReviewDate);
        Assert.False(third.WasClampedToDeadline);

        // q = 3: EF' = 2.60 + (0.1 - 2 * 0.12) = 2.46; round(16 * 2.46) = 39 (39.36 -> 39)
        var fourth = Sm2Scheduler.CalculateNext(
            currentRepetitions: third.Repetitions,
            currentIntervalDays: third.IntervalDays,
            currentEaseFactor: third.EaseFactor,
            qualityScore: 3,
            today: Today,
            targetDeadline: FarDeadline);

        Assert.Equal(4, fourth.Repetitions);
        Assert.Equal(39, fourth.IntervalDays);
        Assert.Equal(2.46, fourth.EaseFactor);
        Assert.Equal(Today.AddDays(39), fourth.NextReviewDate);
        Assert.False(fourth.WasClampedToDeadline);
    }

    [Fact]
    public void CalculateNext_EaseFactorBelowFloor_ClampsToMinimumOnePointThree()
    {
        var result = Sm2Scheduler.CalculateNext(
            currentRepetitions: 1,
            currentIntervalDays: 1,
            currentEaseFactor: 1.4,
            qualityScore: 0,
            today: Today,
            targetDeadline: FarDeadline);

        Assert.Equal(1.30, result.EaseFactor);
        Assert.Equal(0, result.Repetitions);
        Assert.Equal(1, result.IntervalDays);
    }

    [Fact]
    public void CalculateNext_WhenRawDateExceedsFutureDeadline_ClampsToTargetDeadline()
    {
        var tightDeadline = Today.AddDays(10);

        // q = 4, EF' = 2.50, interval = round(6 * 2.50) = 15 > 10 days until deadline
        var result = Sm2Scheduler.CalculateNext(
            currentRepetitions: 2,
            currentIntervalDays: 6,
            currentEaseFactor: 2.5,
            qualityScore: 4,
            today: Today,
            targetDeadline: tightDeadline);

        Assert.Equal(15, result.IntervalDays);
        Assert.Equal(tightDeadline, result.NextReviewDate);
        Assert.True(result.WasClampedToDeadline);
    }

    [Fact]
    public void CalculateNext_WhenRawDateEqualsTargetDeadline_DoesNotFlagAsClamped()
    {
        var exactDeadline = Today.AddDays(6);

        var result = Sm2Scheduler.CalculateNext(
            currentRepetitions: 1,
            currentIntervalDays: 1,
            currentEaseFactor: 2.5,
            qualityScore: 4,
            today: Today,
            targetDeadline: exactDeadline);

        Assert.Equal(6, result.IntervalDays);
        Assert.Equal(exactDeadline, result.NextReviewDate);
        Assert.False(result.WasClampedToDeadline);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(-5)]
    public void CalculateNext_WhenTodayIsOnOrAfterDeadline_EntersMaintenanceModeWithoutClamping(int deadlineOffsetDays)
    {
        var deadline = Today.AddDays(deadlineOffsetDays);

        var result = Sm2Scheduler.CalculateNext(
            currentRepetitions: 2,
            currentIntervalDays: 6,
            currentEaseFactor: 2.5,
            qualityScore: 4,
            today: Today,
            targetDeadline: deadline);

        Assert.Equal(15, result.IntervalDays);
        Assert.Equal(Today.AddDays(15), result.NextReviewDate);
        Assert.False(result.WasClampedToDeadline);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(6)]
    [InlineData(100)]
    public void CalculateNext_InvalidQualityScore_ThrowsArgumentOutOfRangeException(int invalidScore)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Sm2Scheduler.CalculateNext(
                currentRepetitions: 0,
                currentIntervalDays: 0,
                currentEaseFactor: 2.5,
                qualityScore: invalidScore,
                today: Today,
                targetDeadline: FarDeadline));
    }

    [Fact]
    public void CalculateNext_NegativeRepetitionsOrInterval_ThrowsArgumentOutOfRangeException()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Sm2Scheduler.CalculateNext(-1, 0, 2.5, 4, Today, FarDeadline));

        Assert.Throws<ArgumentOutOfRangeException>(() =>
            Sm2Scheduler.CalculateNext(0, -1, 2.5, 4, Today, FarDeadline));
    }
}
