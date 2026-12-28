using CadenceStudy.Api.Domain.Entities;
using CadenceStudy.Api.Domain.Learning;

namespace CadenceStudy.Tests.Domain;

public class BktMasteryCalculatorTests
{
    [Fact]
    public void UpdateMastery_CorrectAnswerWithDefaults_IncreasesMastery()
    {
        // L=0.50, G=0.25, S=0.10, T=0.10
        // posterior = (0.5 * 0.9) / (0.5 * 0.9 + 0.5 * 0.25) = 0.45 / 0.575 = 0.7826087
        // updated = 0.7826087 + (1 - 0.7826087) * 0.10 = 0.8043478 -> 0.8043
        var result = BktMasteryCalculator.UpdateMastery(0.50, QuizAttemptOutcome.Correct);

        Assert.Equal(0.8043, result);
    }

    [Theory]
    [InlineData(QuizAttemptOutcome.Incorrect)]
    [InlineData(QuizAttemptOutcome.DontKnow)]
    public void UpdateMastery_IncorrectOrDontKnowWithDefaults_DecreasesMasteryEqually(QuizAttemptOutcome outcome)
    {
        // L=0.50, G=0.25, S=0.10, T=0.10
        // posterior = (0.5 * 0.1) / (0.5 * 0.1 + 0.5 * 0.75) = 0.05 / 0.425 = 0.117647
        // updated = 0.117647 + (1 - 0.117647) * 0.10 = 0.205882 -> 0.2059
        var result = BktMasteryCalculator.UpdateMastery(0.50, outcome);

        Assert.Equal(0.2059, result);
    }

    [Fact]
    public void UpdateMastery_ContestedQuestion_IsNoOp()
    {
        var result = BktMasteryCalculator.UpdateMastery(0.7345, QuizAttemptOutcome.Contested);

        Assert.Equal(0.7345, result);
    }

    [Fact]
    public void UpdateMastery_CustomBktOptions_AreRespected()
    {
        var options = new BktOptions
        {
            InitialMastery = 0.40,
            GuessProbability = 0.20,
            SlipProbability = 0.05,
            TransitProbability = 0.15
        };

        // posterior = (0.4 * 0.95) / (0.4 * 0.95 + 0.6 * 0.20) = 0.38 / 0.50 = 0.76
        // updated = 0.76 + 0.24 * 0.15 = 0.796
        var result = BktMasteryCalculator.UpdateMastery(0.40, QuizAttemptOutcome.Correct, options);

        Assert.Equal(0.796, result);
    }

    [Fact]
    public void BktOptions_InvalidGuessPlusSlip_ThrowsArgumentException()
    {
        var options = new BktOptions
        {
            InitialMastery = 0.50,
            GuessProbability = 0.49,
            SlipProbability = 0.51,
            TransitProbability = 0.10
        };

        Assert.Throws<ArgumentOutOfRangeException>(options.Validate);
    }

    [Theory]
    [InlineData(-0.01)]
    [InlineData(1.01)]
    [InlineData(double.NaN)]
    public void UpdateMastery_OutOfRangeMastery_ThrowsArgumentOutOfRangeException(double invalidMastery)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() =>
            BktMasteryCalculator.UpdateMastery(invalidMastery, QuizAttemptOutcome.Correct));
    }
}
