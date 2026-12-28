namespace CadenceStudy.Api.Domain.Entities;

public class ConceptReviewLog
{
    public Guid Id { get; init; }
    public Guid UserId { get; init; }
    public Guid StudyConceptId { get; init; }
    public Guid QuizSessionId { get; init; }
    public double MasteryProbability { get; init; }
    public int DerivedQualityScore { get; init; }
    public bool IsMasteredAfter { get; init; }
    public int PreviousIntervalDays { get; init; }
    public int NewIntervalDays { get; init; }
    public double PreviousEaseFactor { get; init; }
    public double NewEaseFactor { get; init; }
    public DateOnly NextReviewDate { get; init; }
    public DateTimeOffset ReviewedAt { get; init; }
}
