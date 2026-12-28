namespace CadenceStudy.Api.Domain.Entities;

public class StudyPlan
{
    public const int MaxTitleLength = 120;
    public const int MaxSubjectLength = 200;
    public const int MaxGoalLength = 500;
    public const int MaxSubjectPromptLength = 500;
    public const int MinDailyMinutes = 10;
    public const int MaxDailyMinutes = 240;
    public const int DefaultDailyMinutes = 30;
    public const int MaxActivePlansPerUser = 20;
    public const int MinDailyReviewCap = 1;
    public const int MaxDailyReviewCap = 50;
    public const int DefaultDailyReviewCap = 10;

    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Goal { get; set; } = string.Empty;
    public int DailyMinutes { get; set; } = DefaultDailyMinutes;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }

    // Legacy fields retained temporarily until Today/Lessons/Quizzes slices replace legacy Reviews endpoints.
    public string SubjectPrompt { get; set; } = string.Empty;
    public DateOnly TargetDeadline { get; set; }
    public int DailyReviewCap { get; set; } = DefaultDailyReviewCap;
    public List<StudyTopic> Topics { get; set; } = [];
}
