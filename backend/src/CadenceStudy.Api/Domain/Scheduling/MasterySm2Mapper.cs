using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Domain.Scheduling;

public sealed record Sm2MasteryScheduleResult(
    int DerivedQualityScore,
    int Repetitions,
    int IntervalDays,
    double EaseFactor,
    DateOnly NextReviewDate);

public static class MasterySm2Mapper
{
    public static int ToQualityScore(double masteryProbability)
    {
        if (double.IsNaN(masteryProbability) || masteryProbability is < 0.0 or > 1.0)
        {
            throw new ArgumentOutOfRangeException(
                nameof(masteryProbability),
                masteryProbability,
                "Mastery probability must be between 0.0 and 1.0.");
        }

        return masteryProbability switch
        {
            >= 0.95 => 5,
            >= 0.80 => 4,
            >= 0.60 => 3,
            >= 0.40 => 2,
            >= 0.20 => 1,
            _ => 0
        };
    }

    public static Sm2MasteryScheduleResult CalculateNext(
        int currentRepetitions,
        int currentIntervalDays,
        double currentEaseFactor,
        double masteryProbability,
        DateOnly today)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(currentRepetitions);
        ArgumentOutOfRangeException.ThrowIfNegative(currentIntervalDays);

        var qualityScore = ToQualityScore(masteryProbability);
        var qualityDelta = 5 - qualityScore;
        var rawEaseFactor = currentEaseFactor + (0.1 - qualityDelta * (0.08 + qualityDelta * 0.02));
        var flooredEaseFactor = Math.Max(StudyConcept.MinEaseFactor, rawEaseFactor);
        var newEaseFactor = Math.Round(flooredEaseFactor, 2, MidpointRounding.AwayFromZero);

        int newRepetitions;
        int newIntervalDays;

        if (qualityScore < 3)
        {
            newRepetitions = 0;
            newIntervalDays = 1;
        }
        else
        {
            newIntervalDays = currentRepetitions switch
            {
                0 => 1,
                1 => 6,
                _ => (int)Math.Round(currentIntervalDays * newEaseFactor, MidpointRounding.AwayFromZero)
            };
            newRepetitions = currentRepetitions + 1;
        }

        return new Sm2MasteryScheduleResult(
            DerivedQualityScore: qualityScore,
            Repetitions: newRepetitions,
            IntervalDays: newIntervalDays,
            EaseFactor: newEaseFactor,
            NextReviewDate: today.AddDays(newIntervalDays));
    }
}
