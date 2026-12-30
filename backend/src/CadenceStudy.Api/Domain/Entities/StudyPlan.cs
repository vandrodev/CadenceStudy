namespace CadenceStudy.Api.Domain.Entities;

public class StudyPlan
{
    public const int MaxTitleLength = 120;
    public const int MaxSubjectLength = 200;
    public const int MaxGoalLength = 500;
    public const int MinDailyMinutes = 10;
    public const int MaxDailyMinutes = 240;
    public const int DefaultDailyMinutes = 30;
    public const int MaxActivePlansPerUser = 20;

    public Guid Id { get; set; }
    public Guid? UserId { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Subject { get; set; } = string.Empty;
    public string Goal { get; set; } = string.Empty;
    public int DailyMinutes { get; set; } = DefaultDailyMinutes;
    public DateTimeOffset CreatedAt { get; set; }
    public DateTimeOffset UpdatedAt { get; set; }
}
