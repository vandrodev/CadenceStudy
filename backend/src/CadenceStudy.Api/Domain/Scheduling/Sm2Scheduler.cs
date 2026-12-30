using CadenceStudy.Api.Domain.Entities;

namespace CadenceStudy.Api.Domain.Scheduling;

public sealed record Sm2ReviewResult(
    int Repetitions,
    int IntervalDays,
    double EaseFactor,
    DateOnly NextReviewDate,
    bool WasClampedToDeadline);

public static class Sm2Scheduler
{
    public const int MinQualityScore = 0;
    public const int MaxQualityScore = 5;

    public static Sm2ReviewResult CalculateNext(
        int currentRepetitions,
        int currentIntervalDays,
        double currentEaseFactor,
        int qualityScore,
        DateOnly today,
        DateOnly targetDeadline)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(qualityScore, MinQualityScore);
        ArgumentOutOfRangeException.ThrowIfGreaterThan(qualityScore, MaxQualityScore);
        ArgumentOutOfRangeException.ThrowIfNegative(currentRepetitions);
        ArgumentOutOfRangeException.ThrowIfNegative(currentIntervalDays);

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

        var rawNextDate = today.AddDays(newIntervalDays);
        var wasClampedToDeadline = today < targetDeadline && rawNextDate > targetDeadline;
        var nextReviewDate = wasClampedToDeadline ? targetDeadline : rawNextDate;

        return new Sm2ReviewResult(
            Repetitions: newRepetitions,
            IntervalDays: newIntervalDays,
            EaseFactor: newEaseFactor,
            NextReviewDate: nextReviewDate,
            WasClampedToDeadline: wasClampedToDeadline);
    }
}
