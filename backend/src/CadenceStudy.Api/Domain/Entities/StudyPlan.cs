namespace CadenceStudy.Api.Domain.Entities;

public class StudyPlan
{
    public const int MaxTitleLength = 120;
    public const int MaxSubjectPromptLength = 500;
    public const int MinDailyReviewCap = 1;
    public const int MaxDailyReviewCap = 50;
    public const int DefaultDailyReviewCap = 10;

    public Guid Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string SubjectPrompt { get; set; } = string.Empty;
    public DateOnly TargetDeadline { get; set; }
    public int DailyReviewCap { get; set; } = DefaultDailyReviewCap;
    public DateTimeOffset CreatedAt { get; set; }
    public List<StudyTopic> Topics { get; set; } = [];
}
