using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Domain.Learning;

public static class BktMasteryCalculator
{
    public static double UpdateMastery(
        double currentMastery,
        QuizAttemptOutcome outcome,
        BktOptions? options = null)
    {
        var opts = options ?? BktOptions.Default;
        opts.Validate();

        if (currentMastery is < 0.0 or > 1.0 || double.IsNaN(currentMastery))
        {
            throw new ArgumentOutOfRangeException(
                nameof(currentMastery),
                currentMastery,
                "Current mastery must be between 0.0 and 1.0.");
        }

        if (outcome == QuizAttemptOutcome.Contested)
        {
            return RoundMastery(currentMastery);
        }

        var l = currentMastery;
        var g = opts.GuessProbability;
        var s = opts.SlipProbability;
        var t = opts.TransitProbability;

        double posterior;
        if (outcome == QuizAttemptOutcome.Correct)
        {
            var numerator = l * (1.0 - s);
            var denominator = numerator + (1.0 - l) * g;
            posterior = denominator == 0.0 ? l : numerator / denominator;
        }
        else
        {
            // Incorrect and DontKnow are both treated as incorrect observations.
            var numerator = l * s;
            var denominator = numerator + (1.0 - l) * (1.0 - g);
            posterior = denominator == 0.0 ? l : numerator / denominator;
        }

        var updated = posterior + (1.0 - posterior) * t;
        return RoundMastery(Math.Clamp(updated, 0.0, 1.0));
    }

    private static double RoundMastery(double value) =>
        Math.Round(value, 4, MidpointRounding.AwayFromZero);
}
