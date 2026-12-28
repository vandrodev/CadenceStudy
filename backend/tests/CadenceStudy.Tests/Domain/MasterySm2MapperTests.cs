using CadenceStudy.Api.Domain.Scheduling;

namespace CadenceStudy.Tests.Domain;

public class MasterySm2MapperTests
{
    private static readonly DateOnly Today = new(2026, 12, 28);

    [Theory]
    [InlineData(1.00, 5)]
    [InlineData(0.95, 5)]
    [InlineData(0.9499, 4)]
    [InlineData(0.80, 4)]
    [InlineData(0.7999, 3)]
    [InlineData(0.60, 3)]
    [InlineData(0.5999, 2)]
    [InlineData(0.40, 2)]
    [InlineData(0.3999, 1)]
    [InlineData(0.20, 1)]
    [InlineData(0.1999, 0)]
    [InlineData(0.00, 0)]
    public void ToQualityScore_MapsMasteryBoundariesCorrectly(double mastery, int expectedScore)
    {
        Assert.Equal(expectedScore, MasterySm2Mapper.ToQualityScore(mastery));
    }

    [Fact]
    public void CalculateNext_HighMastery_SchedulesWithoutDeadlineClamping()
    {
        var result = MasterySm2Mapper.CalculateNext(
            currentRepetitions: 2,
            currentIntervalDays: 6,
            currentEaseFactor: 2.5,
            masteryProbability: 0.96,
            today: Today);

        Assert.Equal(5, result.DerivedQualityScore);
        Assert.Equal(3, result.Repetitions);
        Assert.Equal(2.60, result.EaseFactor);
        Assert.Equal(16, result.IntervalDays);
        Assert.Equal(Today.AddDays(16), result.NextReviewDate);
    }

    [Fact]
    public void CalculateNext_LowMastery_ResetsRepetitionsAndSetsOneDayInterval()
    {
        var result = MasterySm2Mapper.CalculateNext(
            currentRepetitions: 5,
            currentIntervalDays: 30,
            currentEaseFactor: 1.4,
            masteryProbability: 0.15,
            today: Today);

        Assert.Equal(0, result.DerivedQualityScore);
        Assert.Equal(0, result.Repetitions);
        Assert.Equal(1, result.IntervalDays);
        Assert.Equal(1.30, result.EaseFactor);
        Assert.Equal(Today.AddDays(1), result.NextReviewDate);
    }
}
