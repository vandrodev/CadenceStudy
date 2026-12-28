namespace CadenceStudy.Api.Domain.Entities;

public class ConceptPrerequisite
{
    public Guid ConceptId { get; set; }
    public Guid PrerequisiteConceptId { get; set; }
}

public class StudyConcept
{
    public const int MaxTitleLength = 150;
    public const int MaxDescriptionLength = 500;
    public const int MinEstimatedMinutes = 5;
    public const int MaxEstimatedMinutes = 60;
    public const int DefaultEstimatedMinutes = 15;
    public const double DefaultEaseFactor = 2.5;
    public const double MinEaseFactor = 1.3;
    public const double DefaultInitialMastery = 0.50;

    public Guid Id { get; set; }
    public Guid StudyPlanId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Description { get; set; } = string.Empty;
    public int OrderIndex { get; set; }
    public int EstimatedMinutes { get; set; } = DefaultEstimatedMinutes;
    public List<ConceptPrerequisite> Prerequisites { get; set; } = [];

    // BKT state
    public double MasteryProbability { get; set; } = DefaultInitialMastery;
    public bool IsMastered { get; set; }
    public DateTimeOffset? MasteredAt { get; set; }

    // SM-2 state
    public int Repetitions { get; set; }
    public int IntervalDays { get; set; }
    public double EaseFactor { get; set; } = DefaultEaseFactor;
    public DateOnly? NextReviewDate { get; set; }
    public DateTimeOffset? LastReviewedAt { get; set; }
}
