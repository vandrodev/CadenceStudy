namespace CadenceStudy.Api.Domain.Entities;

public class ReviewLog
{
    public Guid Id { get; init; }
    public Guid StudyTopicId { get; init; }
    public int QualityScore { get; init; }
    public DateTimeOffset ReviewedAt { get; init; }
    public int PreviousIntervalDays { get; init; }
    public int NewIntervalDays { get; init; }
    public double PreviousEaseFactor { get; init; }
    public double NewEaseFactor { get; init; }
}
