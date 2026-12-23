namespace CadenceStudy.Api.Domain.Entities;

public class StudyTopic
{
    public const int MaxTitleLength = 150;
    public const int MaxSummaryLength = 1000;
    public const double DefaultEaseFactor = 2.5;
    public const double MinEaseFactor = 1.3;

    public Guid Id { get; set; }
    public Guid StudyPlanId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Summary { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
    public int Repetitions { get; set; }
    public int IntervalDays { get; set; }
    public double EaseFactor { get; set; } = DefaultEaseFactor;
    public DateOnly NextReviewDate { get; set; }
    public DateTimeOffset? LastReviewedAt { get; set; }
}
